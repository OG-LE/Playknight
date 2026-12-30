// Playknight: the name and face (Brand.cs) and the free game claimer (Offers.cs finds, Claimer.cs claims, Look.cs shows).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Events;
using Playnite.SDK.Plugins;

namespace Playknight
{
    public class State { public bool Auto { get; set; } public DateTime? Checked { get; set; } public List<Offer> Offers { get; set; } public State() { Auto = true; Offers = new List<Offer>(); } }

    public class Plugin : GenericPlugin
    {
        public static readonly ILogger Log = LogManager.GetLogger(); public static Plugin Me;
        public override Guid Id { get { return new Guid("6e1d9b34-2f58-4c07-a3d6-90b7c4e8f215"); } }
        readonly string file, pics; readonly object gate = new object(); State s = new State(); DispatcherTimer clock; volatile bool busy, closing; volatile int playing; public string Doing;
        public static double FirstCheck = 45;                                                  // seconds after the start
        public static void Quietly(string what, Action a) { try { a(); } catch (Exception e) { Log.Error(e, what); } }

        public Plugin(IPlayniteAPI api) : base(api)
        {
            Me = this; Properties = new GenericPluginProperties { HasSettings = false }; var folder = GetPluginUserDataPath(); file = Path.Combine(folder, "free games.json"); pics = Path.Combine(folder, "pictures");
            if (api.ApplicationInfo.Mode != ApplicationMode.Desktop) return;
            Quietly("launch film", () => Film(true)); Quietly("name and icon", () => { var here = Path.GetDirectoryName(typeof(Plugin).Assembly.Location); if (Application.Current.Dispatcher.CheckAccess()) Brand.Start(here); else Application.Current.Dispatcher.Invoke(new Action(() => Brand.Start(here))); });
            Quietly("free games list", () => { if (File.Exists(file)) s = Serialization.FromJsonFile<State>(file) ?? s; foreach (var o in s.Offers) if (o.Store == "Epic" && o.Status == Status.Failed) { o.Status = Status.NeedsYou; o.Note = "Free to keep. Press Get on Epic's page"; } });
        }
        public override void OnApplicationStarted(OnApplicationStartedEventArgs a)
        {
            if (PlayniteApi.ApplicationInfo.Mode != ApplicationMode.Desktop) return;
            Intro.Ready(); Quietly("launch film", () => Film(false)); Quietly("texts", Brand.Texts); Quietly("tray", Brand.Tray); foreach (Window w in Application.Current.Windows) { var x = w; Quietly("window", () => Brand.Dress(x)); }
            clock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(FirstCheck) }; clock.Tick += (q, e) => { clock.Interval = TimeSpan.FromMinutes(5); if (s.Checked == null || (DateTime.Now - s.Checked.Value).TotalHours >= 6 || Again) Check(false); }; clock.Start();
        }
        // On the very first start Playnite's welcome is on screen while add-ons load, so the film waits until that is done.
        void Film(bool early)
        {
            if (Intro.Quiet(Environment.GetCommandLineArgs(), PlayniteApi.ApplicationSettings.StartMinimized)) return;
            bool welcome = false; Action look = () => welcome = Application.Current.Windows.Cast<Window>().Any(w => w.GetType().Name == "FirstTimeStartupWindow"); if (Application.Current.Dispatcher.CheckAccess()) look(); else Application.Current.Dispatcher.Invoke(look);
            if (!early || !welcome) Intro.Play(Path.GetDirectoryName(typeof(Plugin).Assembly.Location));
        }
        // Something that didn't work is tried again soon, a few times, not only at the next round.
        bool Again { get { return s.Auto && List.Any(o => o.Live && o.Status == Status.Failed && o.Tries < 6 && (o.Tried == null || (DateTime.Now - o.Tried.Value).TotalMinutes > 10 * o.Tries)); } }
        public override void OnApplicationStopped(OnApplicationStoppedEventArgs a) { closing = true; if (clock != null) clock.Stop(); }
        public override void OnGameStarting(OnGameStartingEventArgs a) { playing++; }
        public override void OnGameStartupCancelled(OnGameStartupCancelledEventArgs a) { if (playing > 0) playing--; }
        public override void OnGameStopped(OnGameStoppedEventArgs a) { if (playing > 0) playing--; }
        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs a) { yield return new MainMenuItem { MenuSection = "@Playknight", Description = "Free games", Action = x => Quietly("free games window", () => FreeGames.Open(this)) }; }

        // ---- Free games
        public IPlayniteAPI Api { get { return PlayniteApi; } }
        public bool Auto { get { return s.Auto; } set { s.Auto = value; Save(); if (value) Check(false); Tell(); } }
        public bool Busy { get { return busy; } } public DateTime? Checked { get { return s.Checked; } }
        public List<Offer> List { get { lock (gate) return s.Offers.ToList(); } }
        public event Action Changed;
        void Tell() { if (closing) return; Application.Current.Dispatcher.BeginInvoke(new Action(() => { var c = Changed; if (c != null) foreach (Action h in c.GetInvocationList()) { var x = h; Quietly("free games view", x); } })); }
        readonly object disk = new object();
        void Save() { Quietly("save free games", () => { lock (disk) { string j; lock (gate) j = Serialization.ToJson(s, true); Directory.CreateDirectory(Path.GetDirectoryName(file)); var t = file + ".new"; File.WriteAllText(t, j); if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); } }); }

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int p);
        static readonly int self = System.Diagnostics.Process.GetCurrentProcess().Id;
        // A game started here, or anything filling the screen that was started elsewhere.
        bool Playing { get { if (playing > 0) return true; int q; bool full = SHQueryUserNotificationState(out q) == 0 && (q == 2 || q == 3 || q == 4); screen = q; if (!full) return false; int p = 0; var w = GetForegroundWindow(); if (w != IntPtr.Zero) GetWindowThreadProcessId(w, out p); return p != 0 && p != self; } }
        int screen;

        public void Check(bool byHand) { Check(byHand, null); }
        public void Check(bool byHand, Func<Offer, bool> only)
        {
            if (busy || closing) return; if (!byHand && Playing) { Log.Info("free games: waiting, something is on screen (" + playing + " playing, screen state " + screen + ")"); return; } busy = true; Doing = "Looking for free games"; Tell();
            var t = new Thread(() => { try { Work(byHand, only); } catch (Exception e) { Log.Error(e, "free games"); } finally { busy = false; Doing = null; Save(); Tell(); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start();
        }
        void Work(bool byHand, Func<Offer, bool> only)
        {
            if (only == null)
            {
                bool any = false; var found = Offers.All((w, e) => { any = true; Log.Warn("free games: " + w + " couldn't be read: " + e.GetBaseException().Message); }); if (found.Count == 0 && any) return;
                var mine = new HashSet<string>(PlayniteApi.Database.Games.ToList().Select(g => Offers.Norm(g.Name))); lock (gate) { Merge(s.Offers, found, mine); s.Checked = DateTime.Now; }
                foreach (var o in found) Picture(o, true); Tell();
            }
            List<Offer> todo; lock (gate) todo = s.Offers.Where(o => o.Live && (o.Store == "Epic" || o.Store == "Steam") && (only == null ? Due(o, byHand) : only(o))).ToList(); bool amazon = only == null || only(new Offer { Store = "Amazon", Title = Claimer.AmazonRow, Status = Status.SignIn }); if (todo.Count == 0 && !amazon || !byHand && !s.Auto || closing || !byHand && Playing) return;
            var claimed = new List<Offer>(); var out_ = new HashSet<string>();
            using (var v = PlayniteApi.WebViews.CreateOffscreenView(new WebViewSettings { JavaScriptEnabled = true, WindowWidth = 1280, WindowHeight = 1000 }))
            {
                var c = new Claimer(v, () => closing || !byHand && Playing);
                foreach (var o in todo)
                {
                    if (closing || !byHand && Playing) break; if (out_.Contains(o.Store)) { o.Status = Status.SignIn; o.Note = "Sign in to " + o.Store + " once"; continue; }
                    Doing = "Checking " + o.Title; Tell(); c.Try(o); if (o.Status == Status.Claimed) claimed.Add(o); if (o.Status == Status.SignIn) out_.Add(o.Store); Save();
                }
                if (amazon && !closing && (byHand || !Playing)) Quietly("Amazon", () =>
                {
                    Doing = "Checking Amazon"; Tell(); var mine = new HashSet<string>(PlayniteApi.Database.Games.ToList().Select(g => Offers.Norm(g.Name))); List<Offer> old; lock (gate) old = s.Offers.Where(o => o.Store == "Amazon").ToList();
                    var l = c.Amazon(n => mine.Contains(Offers.Norm(n)), s.Auto || only != null); if (l.Count == 0) return;
                    foreach (var o in l) { var was = old.FirstOrDefault(x => x.Key == o.Key); if (was != null) { o.Dismissed = was.Dismissed && o.Status == was.Status; if (was.Status == Status.Claimed) { o.Status = Status.Claimed; o.Done = was.Done; o.Note = null; } } else if (o.Status == Status.Claimed) claimed.Add(o); if (o.Status == Status.Claimed && was != null && was.Status != Status.Claimed) claimed.Add(o); Picture(o, true); }
                    lock (gate) s.Offers.RemoveAll(o => o.Store == "Amazon" && (o.Status != Status.Claimed || l.Any(n => n.Key == o.Key))); lock (gate) s.Offers.AddRange(l);
                });
                Quietly("close page", () => v.Navigate("about:blank"));
            }
            if (claimed.Count > 0) Note("claimed", claimed.Count == 1 ? claimed[0].Title + " is yours. It was free on " + claimed[0].Store + ", and it's in your account now." : claimed.Count + " free games are yours: " + string.Join(", ", claimed.Select(o => o.Title)) + ".");
            var need = todo.Where(o => (o.Status == Status.SignIn || o.Status == Status.NeedsYou) && !o.Dismissed).ToList(); if (need.Count > 0 && !byHand) Note("help", need.Count == 1 ? need[0].Title + " is free on " + need[0].Store + ". " + need[0].Note + " to get it." : need.Count + " free games need you: " + string.Join(", ", need.Select(o => o.Title)) + ".");
        }
        void Note(string id, string text) { Application.Current.Dispatcher.BeginInvoke(new Action(() => Quietly("notification", () => { PlayniteApi.Notifications.Remove("playknight-" + id); PlayniteApi.Notifications.Add(new NotificationMessage("playknight-" + id, text, NotificationType.Info, () => FreeGames.Open(this))); }))); }
        // Which ones are worth opening a page for.
        public static bool Due(Offer o, bool byHand)
        {
            if (o.Store != "Epic" && o.Store != "Steam") return false; double hours = o.Tried == null ? 999 : (DateTime.Now - o.Tried.Value).TotalHours;
            switch (o.Status) { case Status.Found: case Status.SignIn: return true; case Status.Failed: return byHand || o.Tries < 6; case Status.NotFree: return byHand || hours > 24 && o.Tries < 6; case Status.NeedsYou: return byHand || o.Store == "Epic" && hours > 5; default: return false; }
        }
        public static void Merge(List<Offer> have, List<Offer> found, HashSet<string> mine)
        {
            foreach (var n in found)
            {
                var o = have.FirstOrDefault(x => x.Key == n.Key); if (o == null) { have.Add(o = n); if (n.Store == "Xbox") { n.Status = Status.NeedsYou; n.Note = "Open the page and press Get"; } }
                else { if (n.Ends != null && o.Ends != null && n.Ends > o.Ends.Value.AddDays(14) && o.Status != Status.Claimed && o.Status != Status.Owned) { o.Status = Status.Found; o.Tries = 0; o.Dismissed = false; } o.Url = n.Url; o.Image = n.Image ?? o.Image; o.Worth = n.Worth ?? o.Worth; o.Ends = n.Ends; o.Seen = n.Seen; }
            }
            foreach (var o in have) if (o.Status != Status.Claimed && o.Status != Status.Owned && mine.Contains(Offers.Norm(o.Title))) { o.Status = Status.Owned; o.Note = null; }
            have.RemoveAll(o => !o.Live && (o.Done == null || (DateTime.Now - o.Done.Value).TotalDays > 90));
        }

        // Pictures are fetched once and kept in this add-on's own folder.
        static readonly HttpClient web = new HttpClient { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 8000000 };
        public string Picture(Offer o, bool fetch)
        {
            if (string.IsNullOrEmpty(o.Image) || !o.Image.StartsWith("http")) return null; string name; using (var h = SHA1.Create()) name = BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(o.Image))).Replace("-", "").Substring(0, 20); var f = Path.Combine(pics, name + ".img"); if (File.Exists(f)) return f; if (!fetch) return null;
            try { var url = o.Image.Contains("epicgames.com") && !o.Image.Contains("?") ? o.Image + "?w=640&resize=1" : o.Image; var b = web.GetByteArrayAsync(url).Result; Directory.CreateDirectory(pics); File.WriteAllBytes(f, b); return f; } catch { return null; }
        }

        // ---- The store's own window, for everything only the player may do.
        public void Visit(string url, Func<Offer, bool> again)
        {
            using (var v = PlayniteApi.WebViews.CreateView(new WebViewSettings { JavaScriptEnabled = true, WindowWidth = 1180, WindowHeight = 860 })) { v.Navigate(url); v.OpenDialog(); } Check(true, again);
        }
        public void SignIn(string store) { if (store == "Amazon") { Visit(Offers.AmazonPage, o => o.Store == "Amazon"); return; } Visit(store == "Epic" ? "https://www.epicgames.com/id/login?redirectUrl=https%3A%2F%2Fstore.epicgames.com%2F" : "https://store.steampowered.com/login/", o => o.Store == store && (o.Status == Status.SignIn || o.Status == Status.Failed || o.Status == Status.Found)); }
        // Epic's page opens in the player's own browser. When they come back, one look tells whether the game is theirs now.
        void Browser(Offer o)
        {
            Uri u; if (!Uri.TryCreate(o.Url, UriKind.Absolute, out u) || u.Scheme != "https" || u.Host != "store.epicgames.com") return; System.Diagnostics.Process.Start(u.AbsoluteUri); opened.Add(o.Key); if (hear) return; hear = true; bool left = false;
            Application.Current.Deactivated += (s1, e) => left = true; Application.Current.Activated += (s1, e) => { if (!left || opened.Count == 0 || busy) return; left = false; var keys = new HashSet<string>(opened); opened.Clear(); Quietly("look again", () => Check(true, x => keys.Contains(x.Key))); };
        }
        readonly HashSet<string> opened = new HashSet<string>(); bool hear;
        public void Finish(Offer o) { if (o.Store == "Epic") { Browser(o); return; } Visit(o.Url, x => x.Key == o.Key && x.Store == o.Store && x.Store != "Xbox" && x.Store != "Amazon"); if (o.Store == "Xbox" || o.Store == "Amazon") Hide(o); }
        public void Hide(Offer o) { o.Dismissed = true; Save(); Tell(); }

        // ---- What Home shows. Aura Home asks for these by name.
        public List<Offer> News { get { return List.Where(o => !o.Dismissed && (o.Status == Status.Claimed && o.Done > DateTime.Now.AddDays(-7) || o.Live && !(o.Store == "Amazon" && o.Status != Status.Claimed) && (o.Status == Status.SignIn || o.Status == Status.NeedsYou || o.Status == Status.Found && !s.Auto))).OrderBy(o => o.Status == Status.Claimed ? 0 : 1).ThenByDescending(o => o.Done).ToList(); } }
        public string HomeNews { get { return string.Join("|", News.Select(o => o.Key + o.Status)); } }
        public FrameworkElement HomeStrip() { return FreeGames.Strip(this); }
    }
}
