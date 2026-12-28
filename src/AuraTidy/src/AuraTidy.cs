// Aura Tidy: shows one entry per game. Repeats, add-ons, test builds and console-only titles are
// hidden with Playnite's own Hidden flag and listed under their main game. Closed online games, old test
// builds and tools that are not installed are tucked away too, each with a way back. Nothing is ever deleted.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Playnite.SDK;
using Playnite.SDK.Controls;
using Playnite.SDK.Data;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace AuraTidy
{
    public enum Kind { AddOn, Version, Copy, Console, Closed, Test, Tool }

    public class State
    {
        public bool Enabled { get; set; }
        public bool ShowConsole { get; set; }
        public List<Guid> Hidden { get; set; }      // hidden by this add-on
        public List<Guid> Keep { get; set; }        // brought back by the user: never hide again
        public List<Guid> Pending { get; set; }     // about to change; empty again once the library has been updated
        public State() { Enabled = true; Hidden = new List<Guid>(); Keep = new List<Guid>(); Pending = new List<Guid>(); }
    }

    public class Item
    {
        public Guid Id; public Guid Store; public string Name; public string GameId; public bool Installed; public ulong Playtime;
        public Kind Kind; public Item Parent; public bool Tidy;
        public bool Closed; public DateTime? Seen;  // servers closed; last played, or added when never played
        public bool Ours, Out;                      // Ours: already hidden by this add-on. Out: hidden by the user
        public string Norm;
        public bool IsConsole { get { return (GameId ?? "").StartsWith("CONSOLE_", StringComparison.Ordinal); } }
    }

    // Pure rules, no Playnite calls.
    public static class Rules
    {
        public static readonly Guid Steam = new Guid("cb91dfc9-b977-43bf-8e70-55f46e410fab"), Epic = new Guid("00000002-dbd1-46c6-b5d0-b1ba559d10e4"),
            Xbox = new Guid("7e4fbb5e-2ae3-48d4-8ba0-6b30e7a4e287");
        static readonly Regex AddOnWords = new Regex(@"\b(dlc|scenario pack|season pass|expansion pass|expansion pack|soundtrack|bonus content)\b");
        static readonly Regex VersionWords = new Regex(@"\b(dedicated server|public test(ing|( realm| server))?|test (server|branch)|testing grounds|final( technical)? test|playtest|insider|demo|((open|closed|private|blitz) )*beta)\b");

        public static string Norm(string s)
        {
            s = (s ?? "").ToLowerInvariant().Replace("\u2019", "").Replace("'", "").Replace("\u2122", "").Replace("\u00ae", "");
            s = Regex.Replace(s, @"\((xbox|windows|pc)[^)]*\)", " ");
            s = Regex.Replace(s, @"[^\p{L}\p{N}+!]+", " ").Trim();
            s = Regex.Replace(s, @"^sid meiers ", "");
            if (s == "killingfloor2beta") s = "killing floor 2 beta";                                 // Epic's own spelling
            s = Regex.Replace(s, @" (for windows|windows edition|xbox one edition|xbox)$", "");
            return s.Trim();
        }
        static readonly HashSet<string> Tools = new HashSet<string> { "431960" };                      // Steam: Wallpaper Engine
        static readonly HashSet<string> EpicTools = new HashSet<string> { "ark modkit ue4" };            // by title
        static bool IsTool(Item g) { return g.Store == Steam && Tools.Contains(g.GameId ?? "") || g.Store == Epic && EpicTools.Contains(g.Norm ?? ""); }
        // Test builds with no main game in the library, once they have been quiet for a while.
        static bool OldTest(Item g) { return VersionWords.IsMatch(g.Norm) && g.Seen != null && (DateTime.Now - g.Seen.Value).TotalDays > 60; }
        static int Rank(Item g) { return g.Store == Steam ? 0 : g.Store == Epic ? 1 : g.Store == Xbox ? 2 : 3; }
        static bool Starts(string longer, string shorter) { return shorter.Length > 0 && longer.StartsWith(shorter + " ", StringComparison.Ordinal); }

        public static void Sort(List<Item> all, bool showConsole)
        {
            foreach (var g in all) { g.Norm = Norm(g.Name); g.Parent = null; g.Tidy = false; }
            var extras = new List<Item>(); var mains = new List<Item>(); var outs = new List<Item>();
            var epicIds = all.Where(g => g.Store == Epic && (g.GameId ?? "").Length >= 5).ToList();
            foreach (var g in all)
            {
                if (g.Out) { outs.Add(g); continue; }
                // Epic names add-ons after the base game's id: Kinglet -> KingletPoland
                bool epicAddOn = g.Store == Epic && epicIds.Any(b => b != g && g.GameId.Length > b.GameId.Length && g.GameId.StartsWith(b.GameId, StringComparison.Ordinal));
                if (epicAddOn || AddOnWords.IsMatch(g.Norm)) { g.Kind = Kind.AddOn; extras.Add(g); }
                else if (VersionWords.IsMatch(g.Norm)) { g.Kind = Kind.Version; extras.Add(g); }
                else mains.Add(g);
            }
            var tops = new List<Item>();
            foreach (var grp in mains.GroupBy(g => g.Norm.Length == 0 ? g.Id.ToString() : g.Norm))
            {
                var o = grp.OrderBy(g => g.IsConsole ? 1 : 0).ThenBy(g => g.Installed ? 0 : 1).ThenByDescending(g => g.Playtime).ThenBy(Rank).ThenBy(g => g.Id).ToList();
                tops.Add(o[0]);
                foreach (var g in o.Skip(1)) { g.Kind = Kind.Copy; g.Parent = o[0]; g.Tidy = true; }
            }
            var pcTops = tops.Where(t => !t.IsConsole).ToList();
            foreach (var g in extras)
            {
                var bare = Regex.Replace(VersionWords.Replace(AddOnWords.Replace(g.Norm, " "), " "), " +", " ").Trim();
                var p = pcTops.Where(t => g.IsConsole ? t.Norm == bare : Starts(g.Norm, t.Norm)).OrderByDescending(t => t.Norm.Length).FirstOrDefault();
                if (p == null && !g.IsConsole)
                {
                    var c = pcTops.Where(t => t.Norm == bare || (bare.Length >= 6 && Starts(t.Norm, bare))).ToList();
                    if (c.Count == 1) p = c[0];
                }
                if (p == null && g.Ours && !g.IsConsole) p = outs.Where(t => Starts(g.Norm, t.Norm) || t.Norm == bare || (t.Store == Epic && g.Store == Epic && (t.GameId ?? "").Length >= 5 && g.GameId.StartsWith(t.GameId, StringComparison.Ordinal))).OrderByDescending(t => t.Norm.Length).FirstOrDefault();   // the user hid the main game: its extras stay hidden too
                if (p != null) { g.Parent = p; g.Tidy = true; }     // no main game found: leave it visible
                else if (g.IsConsole && !showConsole) { g.Kind = Kind.Console; g.Tidy = true; }
            }
            if (!showConsole) foreach (var t in tops.Where(t => t.IsConsole)) { t.Kind = Kind.Console; t.Tidy = true; }
            // An installed game is never tucked away for one of these reasons.
            foreach (var g in all.Where(g => !g.Tidy && !g.Out && !g.Installed && !g.IsConsole))
            {
                if (g.Closed) { g.Kind = Kind.Closed; g.Tidy = true; } else if (IsTool(g)) { g.Kind = Kind.Tool; g.Tidy = true; } else if (OldTest(g)) { g.Kind = Kind.Test; g.Tidy = true; }
            }
        }
    }

    public class Plugin : GenericPlugin
    {
        public static readonly ILogger Log = LogManager.GetLogger();
        public override Guid Id { get { return new Guid("4b1f7c52-8a0e-4c53-9a7e-2d1c5f7a90be"); } }
        public State S; readonly string file; string saved; bool busy, broken;
        public Dictionary<Guid, List<Item>> Children = new Dictionary<Guid, List<Item>>();
        List<Item> tucked = new List<Item>();           // closed games, tests and tools, also the ones brought back
        public event Action Changed;

        public Plugin(IPlayniteAPI api) : base(api)
        {
            Properties = new GenericPluginProperties { HasSettings = false };
            AddCustomElementSupport(new AddCustomElementSupportArgs { SourceName = "AuraTidy", ElementList = new List<string> { "Extras", "Facts", "Icon" } });
            file = Path.Combine(GetPluginUserDataPath(), "state.json");
            S = Load(); Try("list icons", () => CoverIcon.Start(api));
        }
        // A spare copy is kept beside the file, for when the file itself is damaged.
        State Load()
        {
            if (!File.Exists(file) && !File.Exists(file + ".bak")) return new State();
            foreach (var f in new[] { file, file + ".bak" })
            {
                try
                {
                    if (!File.Exists(f)) continue; var s = Serialization.FromJsonFile<State>(f); if (s == null) throw new Exception("empty file");
                    if (s.Hidden == null) s.Hidden = new List<Guid>(); if (s.Keep == null) s.Keep = new List<Guid>(); if (s.Pending == null) s.Pending = new List<Guid>();
                    if (f != file) Log.Warn("state.json could not be read; using the spare copy"); return s;
                }
                catch (Exception e) { Log.Error(e, Path.GetFileName(f) + " could not be read"); }
            }
            broken = true; Log.Error("no readable state; pausing so nothing is changed"); return new State { Enabled = false };
        }
        void Save()
        {
            if (broken) return; var j = Serialization.ToJson(S, true); if (j == saved && File.Exists(file)) return; var t = file + ".tmp"; var b = Encoding.UTF8.GetBytes(j);
            using (var f = File.Create(t)) { f.Write(b, 0, b.Length); f.Flush(true); } if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); File.Copy(file, file + ".bak", true); saved = j;
        }

        public override void OnApplicationStarted(OnApplicationStartedEventArgs a) { Run(); Try("choose a game", () => Chooser.Start(this)); }
        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs a) { Run(); }
        public override void OnGameInstalled(OnGameInstalledEventArgs a) { Run(); }
        public override void OnGameUninstalled(OnGameUninstalledEventArgs a) { Run(); }
        public override Control GetGameViewControl(GetGameViewControlArgs a)
        {
            try { return a.Name == "Extras" ? new ExtrasView(this) : a.Name == "Facts" ? (Control)new FactsView(this) : a.Name == "Icon" ? new IconView() : null; } catch (Exception e) { Log.Error(e, "element " + a.Name); return null; }
        }

        public void Run()
        {
            var ui = Application.Current == null ? null : Application.Current.Dispatcher;
            if (ui != null && !ui.CheckAccess()) { ui.BeginInvoke(new Action(Run)); return; }
            if (busy || broken) return; busy = true;
            try
            {
                var games = PlayniteApi.Database.Games.ToList(); var ours = new HashSet<Guid>(S.Hidden); var half = new HashSet<Guid>(S.Pending); var keep = new HashSet<Guid>(S.Keep);
                // Everything we hid is visible again at once: the library was put back while the list could not be saved, or a backup was restored. That is a pause, not a wish to keep each game for good.
                var seen = games.Where(g => ours.Contains(g.Id)).ToList(); if (S.Enabled && half.Count == 0 && seen.Count >= 10 && seen.All(g => !g.Hidden)) { S.Enabled = false; ours.Clear(); S.Hidden = S.Hidden.Except(seen.Select(g => g.Id)).ToList(); Log.Info("everything is visible again, pausing"); }
                // Something we hid is visible again: the user wants it, so remember that. Not when our own last change was cut short.
                foreach (var g in games.Where(g => ours.Contains(g.Id) && !g.Hidden)) { if (!half.Contains(g.Id)) keep.Add(g.Id); ours.Remove(g.Id); }
                var items = games.Select(g => Make(g, ours.Contains(g.Id))).ToList();
                Rules.Sort(items, S.ShowConsole);
                var kids = new Dictionary<Guid, List<Item>>();
                foreach (var i in items.Where(i => i.Parent != null)) { List<Item> l; if (!kids.TryGetValue(i.Parent.Id, out l)) kids[i.Parent.Id] = l = new List<Item>(); l.Add(i); }
                Children = kids; tucked = items.Where(i => i.Tidy && i.Kind >= Kind.Closed).OrderBy(i => i.Name).ToList();
                var want = S.Enabled ? new HashSet<Guid>(items.Where(i => i.Tidy && !keep.Contains(i.Id)).Select(i => i.Id)) : new HashSet<Guid>();
                var hide = games.Where(g => want.Contains(g.Id) && !g.Hidden).ToList(); var show = games.Where(g => ours.Contains(g.Id) && !want.Contains(g.Id) && g.Hidden).ToList(); var change = hide.Concat(show).ToList();
                // Games we hid that are missing from the library stay on the list, in case the library is put back from a backup.
                var here = new HashSet<Guid>(games.Select(g => g.Id)); var away = S.Hidden.Where(i => !here.Contains(i)).ToList(); bool kept = true; S.Keep = keep.ToList();
                if (change.Count > 0)
                {
                    // Written first, with old and new together, so undo always knows whatever happens next. If this fails, no game is hidden, but games still come back:
                    // one that is visible and on the old list counts as wanted by the user next time.
                    S.Hidden = want.Concat(show.Select(g => g.Id)).Concat(away).ToList(); S.Pending = change.Select(g => g.Id).ToList();
                    try { Save(); } catch (Exception e) { if (show.Count == 0) throw; Log.Error(e, "list not saved, only bringing games back"); kept = false; hide.Clear(); change = show; }
                    foreach (var g in hide) g.Hidden = true; foreach (var g in show) g.Hidden = false;
                    try { PlayniteApi.Database.Games.Update(change); } catch { foreach (var g in hide) g.Hidden = false; foreach (var g in show) g.Hidden = true; throw; }
                }
                if (kept) { S.Hidden = want.Concat(away).ToList(); S.Pending = new List<Guid>(); Save(); } else S.Hidden = S.Hidden.Except(show.Select(g => g.Id)).ToList();
                Log.Info(string.Format("tidied: {0} hidden, {1} changed, {2} visible, {3} closed or test", want.Count, change.Count, games.Count(g => !g.Hidden), Tucked));
            }
            catch (Exception e) { Log.Error(e, "tidy failed"); }
            finally { busy = false; }
            try { if (Changed != null) Changed(); } catch (Exception e) { Log.Error(e, "refresh"); }
        }
        static Item Make(Game g, bool mine)
        {
            var c = Aura.Closed.Find(g);
            return new Item { Ours = mine, Out = g.Hidden && !mine, Id = g.Id, Store = g.PluginId, Name = g.Name, GameId = g.GameId, Installed = g.IsInstalled, Playtime = g.Playtime, Closed = c != null && c.Gone && c.Checked, Seen = g.LastActivity ?? g.Added };
        }

        // ---- closed games, tests and tools. Aura Home calls these two by name.
        public int Tucked { get { var h = new HashSet<Guid>(S.Hidden); return tucked.Count(i => h.Contains(i.Id)); } }
        public void ShowTucked() { try { TuckedWindow.Open(this); } catch (Exception e) { Log.Error(e, "closed games window"); } }
        public List<Item> TuckedItems { get { return tucked; } }
        public bool IsAway(Guid id) { return S.Hidden.Contains(id); }
        public void BringBack(Guid id) { if (!S.Keep.Contains(id)) S.Keep.Add(id); Run(); }
        public void TuckAgain(Guid id) { S.Keep.Remove(id); Run(); }
        public static void Try(string what, Action a) { try { a(); } catch (Exception e) { Log.Error(e, what); } }

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs a)
        {
            var sec = "@Aura Tidy";
            if (broken) { yield return new MainMenuItem { MenuSection = sec, Description = "Why is this paused?", Action = x => PlayniteApi.Dialogs.ShowMessage("The saved list of hidden games can't be read, so Aura Tidy is paused and nothing will be changed. You can still see hidden games with the filter.", "Aura Tidy") }; yield break; }
            yield return new MainMenuItem { MenuSection = sec, Description = "Tidy now", Action = x => { S.Enabled = true; Run(); } };
            yield return new MainMenuItem { MenuSection = sec, Description = "Closed games, tests and tools" + (Tucked > 0 ? " (" + Tucked + ")" : ""), Action = x => ShowTucked() };
            yield return new MainMenuItem { MenuSection = sec, Description = S.ShowConsole ? "Hide console-only games" : "Show console-only games", Action = x => { S.ShowConsole = !S.ShowConsole; Run(); } };
            yield return new MainMenuItem { MenuSection = sec, Description = "What's hidden?", Action = x => ShowHidden() };
            yield return new MainMenuItem { MenuSection = sec, Description = "Put everything back and pause", Action = x => { S.Enabled = false; Run(); } };
        }
        void ShowHidden()
        {
            var names = S.Hidden.Select(i => PlayniteApi.Database.Games.Get(i)).Where(g => g != null).OrderBy(g => g.Name).Select(g => g.Name + "   (" + StoreName(g.Id) + ")");
            PlayniteApi.Dialogs.ShowSelectableString("Hidden by Aura Tidy. To keep one visible, show hidden games in the filter, then unhide it from its menu. Closed games, tests and tools have their own list with a Bring back button.", "Aura Tidy", string.Join(Environment.NewLine, names));
        }
        public string StoreName(Guid id)
        {
            var g = PlayniteApi.Database.Games.Get(id); if (g == null) return "";
            if ((g.GameId ?? "").StartsWith("CONSOLE_")) return "Xbox console";
            return g.PluginId == Rules.Steam ? "Steam" : g.PluginId == Rules.Epic ? "Epic" : g.PluginId == Rules.Xbox ? "Xbox" : g.Source != null ? g.Source.Name : "Other";
        }
    }

    // The dropdown shown in the game's details.
    public class ExtrasView : PluginUserControl
    {
        readonly Plugin p; Guid shown; bool open;
        public ExtrasView(Plugin plugin)
        {
            p = plugin; Visibility = Visibility.Collapsed;
            Loaded += (s, e) => { p.Changed -= Later; p.Changed += Later; Build(); };
            Unloaded += (s, e) => p.Changed -= Later;
        }
        void Later() { Dispatcher.BeginInvoke(new Action(Build)); }
        void Build() { Plugin.Try("extras", Fill); }
        public override void GameContextChanged(Game o, Game n) { var id = n == null ? Guid.Empty : n.Id; if (id != shown) { shown = id; open = false; } Build(); }

        void Fill()
        {
            List<Item> kids; if (shown == Guid.Empty || !p.Children.TryGetValue(shown, out kids) || kids.Count == 0) { Content = null; Visibility = Visibility.Collapsed; return; }
            Visibility = Visibility.Visible;
            int adds = kids.Count(k => k.Kind == Kind.AddOn), rest = kids.Count - adds;
            var title = adds > 0 && rest > 0 ? "Add-ons & other versions" : adds > 0 ? "Add-ons" : "Other versions";
            var head = new DockPanel { Background = Brushes.Transparent };
            var chev = Ui.Text(open ? "\u25B4" : "\u25BE", "TextBrushDarker", "FontSize", false); DockPanel.SetDock(chev, Dock.Right); head.Children.Add(chev);
            var n = Ui.Text(kids.Count.ToString(), "GlyphBrush", "FontSize", true); n.Margin = new Thickness(8, 0, 10, 0); DockPanel.SetDock(n, Dock.Right); head.Children.Add(n);
            head.Children.Add(Ui.Text(title, "TextBrush", "FontSize", true));
            var toggle = new ToggleButton { Content = head, IsChecked = open, Template = Ui.Plain, FocusVisualStyle = Ui.Focus, Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(toggle, title + ", " + kids.Count);
            toggle.Click += (s, e) => { open = !open; e.Handled = true; Build(); Dispatcher.BeginInvoke(new Action(() => { var c = Content as Border; if (c != null) ((StackPanel)c.Child).Children[0].Focus(); }), System.Windows.Threading.DispatcherPriority.Loaded); };       // rebuilt, so give it the keyboard back
            var stack = new StackPanel(); stack.Children.Add(toggle);
            if (open) foreach (var grp in kids.GroupBy(k => k.Kind).OrderBy(g => g.Key)) foreach (var k in grp.OrderBy(k => k.Name)) stack.Children.Add(Row(k));
            var card = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 8), Child = stack, Background = new SolidColorBrush(Color.FromArgb(0x14, 255, 255, 255)) };
            Content = card;
        }
        FrameworkElement Row(Item k)
        {
            var d = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var g = p.PlayniteApi.Database.Games.Get(k.Id); bool inst = g != null && g.IsInstalled;
            if (g != null && !k.IsConsole)
            {
                if (inst && k.Kind != Kind.AddOn) d.Children.Add(Act("Play", k.Name, () => p.PlayniteApi.StartGame(k.Id)));
                if (inst && k.Kind != Kind.AddOn) d.Children.Add(Act("Uninstall", k.Name, () => Remove(k)));
                if (!inst) d.Children.Add(Act("Install", k.Name, () => p.PlayniteApi.InstallGame(k.Id)));
            }
            var name = k.Name; var cut = Regex.Match(name, @"\s+:\s+(.+)$"); if (k.Kind == Kind.AddOn && cut.Success) name = cut.Groups[1].Value;
            var t = Ui.Text(name, "TextBrush", "FontSize", false); t.ToolTip = k.Name;
            var kind = k.Kind == Kind.AddOn ? "Add-on" : k.Kind == Kind.Version ? "Test or demo version" : "Another copy";
            var sub = Ui.Text(kind + "  \u00B7  " + p.StoreName(k.Id) + (inst ? "  \u00B7  Installed" : ""), "TextBrushDarker", "FontSizeSmall", false);
            var col = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; col.Children.Add(t); col.Children.Add(sub); d.Children.Add(col); return d;
        }
        // Same question as on Aura Home's Storage page: some launchers remove a game without asking.
        void Remove(Item k)
        {
            var g = p.PlayniteApi.Database.Games.Get(k.Id); if (g == null || !g.IsInstalled) return; if (g.IsRunning) { p.PlayniteApi.Dialogs.ShowMessage(g.Name + " is running. Close it first.", "Uninstall"); return; }
            if (p.PlayniteApi.Dialogs.ShowMessage("Uninstall " + g.Name + "?\n\nYou'll still own it and can install it again later. Saves that aren't backed up online could be lost.", "Uninstall", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes) p.PlayniteApi.UninstallGame(g.Id);
        }
        public static Button Act(string label, string about, Action go)
        {
            var b = new Button { Content = label, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var st = Application.Current.TryFindResource(typeof(Button)) as Style; if (st != null) b.Style = st;
            DockPanel.SetDock(b, Dock.Right); AutomationProperties.SetName(b, label + " " + about); b.Click += (s, e) => { e.Handled = true; Plugin.Try(label, go); }; return b;
        }
    }
}
