// Aura Home: "Your gaming life", a page that celebrates everything played so far. Opens in place of Home, reads the library only.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace AuraHome
{
    // The numbers. Lifetime only: the stores give one total and one last date per game, nothing in between.
    public class LifeStory
    {
        internal static readonly Regex Test = new Regex(@"\b(beta|alpha|playtest|demo|insider|dedicated server|test server|public test|testing grounds|(final|technical) test)\b"), Box = new Regex(@"\((xbox|windows|pc)[^)]*\)|\b(for windows|windows edition|xbox one edition|xbox 360 edition|xbox series x ?s|xbox one|xbox 360)\s*$", RegexOptions.IgnoreCase);
        public List<Game> All; public ulong Total; public int Played; public Game Main; public List<Game> Next = new List<Game>(); public List<Tuple<string, ulong>> Kinds = new List<Tuple<string, ulong>>(); public List<Tuple<int, Game>> Years = new List<Tuple<int, Game>>(); public string Month;
        public ulong Rest { get { return Main == null ? 0 : Total - Main.Playtime; } }

        public static LifeStory Of(IEnumerable<Game> library, List<Journal.Session> sessions, DateTime today, Dictionary<Guid, string> past = null)
        {
            // One copy per title, the one with the most hours: two stores may be counting the same evenings.
            // Console and closed games that Aura Tidy put away were still played, so they count when no visible game has the same title. What the player hid stays out.
            var every = library.Where(g => !string.IsNullOrEmpty(g.Name) && !HomeView.IsTool(g)).ToList(); var seen = new HashSet<string>(every.Where(g => !g.Hidden).Select(g => Same(g.Name))); string t;
            var games = every.Where(g => !g.Hidden).Select(g => new { g, key = Same(g.Name) }).Concat(every.Where(g => g.Hidden && past != null && past.ContainsKey(g.Id) && !Test.IsMatch(Titles.Plain(g.Name))).Select(g => new { g, key = past.TryGetValue(g.Id, out t) ? t : null }).Where(x => !seen.Contains(x.key) && !seen.Contains(Same(x.g.Name))))
                .GroupBy(x => x.key).Select(x => x.Select(y => y.g).OrderByDescending(g => g.Playtime).ThenByDescending(g => g.LastActivity).First()).Where(g => g.Playtime > 0).OrderByDescending(g => g.Playtime).ThenBy(g => g.Name).ToList();
            var s = new LifeStory { Played = games.Count, All = games }; foreach (var g in games) s.Total += g.Playtime; s.Month = ThisMonth(sessions, today); if (s.Total < 120) return s;
            s.Main = games[0]; var rest = games.Skip(1).ToList(); s.Next = rest.Where(g => g.Playtime >= 3600).Take(5).ToList();
            var kinds = new Dictionary<string, ulong>(); foreach (var g in rest) if (g.Genres != null) foreach (var k in g.Genres.Where(x => x != null && x.Name != null && x.Name != "Indie" && x.Name != "Adventure").Select(x => Kind(x.Name)).Distinct()) { ulong v; kinds.TryGetValue(k, out v); kinds[k] = v + g.Playtime; }
            s.Kinds = kinds.Where(k => k.Value >= 3600).OrderByDescending(k => k.Value).Take(5).Select(k => Tuple.Create(k.Key, k.Value)).ToList();
            s.Years = rest.Where(g => g.LastActivity != null && g.Playtime >= 3600 && g.LastActivity.Value.Year > 2000 && g.LastActivity.Value.Date <= today.Date).GroupBy(g => g.LastActivity.Value.Year).OrderBy(y => y.Key).Select(y => Tuple.Create(y.Key, y.First())).ToList();
            return s;
        }
        // The same game under slightly different store names gets the same key.
        internal static string Same(string name) { var n = Box.Replace(name.Replace("\u2122", "").Replace("\u00ae", ""), " ").Trim(); return Titles.Key(n == "" ? name : n); }
        // What Aura Tidy itself hid, without add-ons, other versions, tests and tools, each with the key of the game it is a copy of. Empty when Aura Tidy is missing or older: then nobody can tell who hid a game.
        public static Dictionary<Guid, string> Past(IPlayniteAPI api)
        {
            var o = new Dictionary<Guid, string>(); try
            {
                var tidy = api.Addons.Plugins.FirstOrDefault(p => p.Id == new Guid("4b1f7c52-8a0e-4c53-9a7e-2d1c5f7a90be")); if (tidy == null) return o; Func<object, string, object> get = (x, name) => { var f = x.GetType().GetField(name); return f != null ? f.GetValue(x) : x.GetType().GetProperty(name).GetValue(x, null); };
                foreach (var id in ((List<Guid>)get(get(tidy, "S"), "Hidden")).ToList()) { var g = api.Database.Games.Get(id); if (g != null && g.Hidden && !string.IsNullOrEmpty(g.Name)) o[id] = Same(g.Name); }
                foreach (var i in (System.Collections.IEnumerable)get(tidy, "TuckedItems")) if (get(i, "Kind").ToString() != "Closed") o.Remove((Guid)get(i, "Id"));
                foreach (System.Collections.IEnumerable kids in ((System.Collections.IDictionary)get(tidy, "Children")).Values) foreach (var i in kids) { var id = (Guid)get(i, "Id"); if (!o.ContainsKey(id)) continue; var kind = get(i, "Kind").ToString(); if (kind == "AddOn" || kind == "Version") o.Remove(id); else o[id] = Same((string)get(get(i, "Parent"), "Name")); }
            }
            catch (Exception e) { Plugin.Log.Error(e, "hidden games for the life page"); o.Clear(); } return o;
        }
        // Home's way in: "1,234 hours in 56 games".
        public static string Line(IPlayniteAPI api)
        {
            try { var s = Of(api.Database.Games.ToList(), new List<Journal.Session>(), DateTime.Today, Past(api)); if (s.Main != null) return HomeView.Hours(s.Total) + " in " + s.Played.ToString("N0", CultureInfo.InvariantCulture) + (s.Played == 1 ? " game" : " games"); } catch (Exception e) { Plugin.Log.Error(e, "hours on Home"); } return "Your gaming life";
        }
        // The small note on a cover, or null. Only for closings someone has checked.
        public static string Note(Game g) { var c = Aura.Closed.Find(g); return c == null || !c.Gone || !c.Checked ? null : c.MonthOnly ? "Beta ended" : "Servers closed"; }
        // "Role-playing (RPG)" and "Hack and slash/Beat 'em up" without the store's extras.
        static string Kind(string s) { int i = s.IndexOfAny(new[] { '(', '/' }); return i > 2 ? s.Substring(0, i).Trim() : s; }
        // Only from our own journal, and only once it holds seven different days. Until then there is nothing honest to say about a month.
        static string ThisMonth(List<Journal.Session> all, DateTime today)
        {
            var done = all.Where(x => x.End != null && x.Seconds > 0).Select(x => new { x, day = x.Start.AddSeconds(x.Seconds / 2.0).ToLocalTime().Date }).ToList(); if (done.Select(x => x.day).Distinct().Count() < 7) return null;
            var now = done.Where(x => x.day.Year == today.Year && x.day.Month == today.Month && x.day <= today.Date).ToList(); ulong sum = 0; foreach (var x in now) sum += x.x.Seconds; if (sum < 3600) return null;
            int days = now.Select(x => x.day).Distinct().Count(); var most = now.GroupBy(x => x.x.Game).OrderByDescending(x => x.Sum(y => (double)y.x.Seconds)).First().First().x.Name; var first = done.Min(x => x.day); bool part = first.Year == today.Year && first.Month == today.Month && first.Day > 1;
            return (part ? "Since " + HomeView.Day(first) : "This month") + ": " + HomeView.Hours(sum) + " on " + days + (days == 1 ? " day" : " days") + ", most of all " + most + ", counting games started here.";
        }
    }

    // Holds Home, and shows the life page in its place when asked. Home stops listening while it is away, as if another page were open.
    public class LifeHost : ContentControl
    {
        static LifeHost open; static bool wanted; readonly IPlayniteAPI api; readonly Plugin owner; readonly HomeView home;
        public LifeHost(IPlayniteAPI a, Plugin p)
        {
            api = a; owner = p; Focusable = false; HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch; home = new HomeView(a, p); if (wanted) Life(); else Content = home;
            Loaded += (s, e) => open = this; Unloaded += (s, e) => { if (open == this) open = null; };
        }
        void Life() { wanted = false; try { Content = new LifeView(api, owner, Home); } catch (Exception e) { Plugin.Log.Error(e, "life page"); Content = home; } }
        void Home() { Content = home; home.Returned(); }
        // From the menu or from Home's header. goHome presses Home's own sidebar button.
        public static void Show(Action goHome)
        {
            if (open != null && open.IsVisible) { if (!(open.Content is LifeView)) open.Life(); return; }
            wanted = true; goHome(); if (open != null && open.IsVisible && wanted) open.Life();
            Application.Current.Dispatcher.BeginInvoke(new Action(() => wanted = false), System.Windows.Threading.DispatcherPriority.ContextIdle);       // if Home could not be opened, the next click on Home still shows Home
        }
    }

    public class LifeView : UserControl
    {
        const double Side = 28, Gap = 20; readonly IPlayniteAPI api; readonly Plugin owner; readonly Action back; readonly LifeStory story; readonly Grid page = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; readonly ScrollViewer scroll; TextBlock title; readonly List<Action<double, double, bool>> fits = new List<Action<double, double, bool>>();      // page width, height of the three rows together, small window
        Window win; Button home, save; TextBlock told; bool shown; double rowA, rowB, rowC;
        internal static string Folder;                                                                                             // only set on the test benches; otherwise the Pictures folder

        public LifeView(IPlayniteAPI a, Plugin p, Action goBack)
        {
            api = a; owner = p; back = goBack; Focusable = true; IsTabStop = false; FocusVisualStyle = null; story = LifeStory.Of(pretend ?? api.Database.Games.ToList(), pretendDays ?? Journal.Read(), DateTime.Today, LifeStory.Past(api));
            scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = page, Focusable = false }; Content = scroll; Build();
            SizeChanged += (s, e) => Ui.Try(Fit);
            Loaded += (s, e) => Ui.Try(() => { if (shown) return; shown = true; owner.Banner(story.Main); win = Window.GetWindow(this); if (win != null) { win.PreviewKeyDown += Keys; win.PreviewMouseDown += Mouse; } Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => { if (win != null && win.IsActive) (ByKeys ? (UIElement)home : this).Focus(); })), DispatcherPriority.Input); });
            Unloaded += (s, e) => Ui.Try(() => { if (!shown) return; shown = false; owner.Banner(null); if (win != null) { win.PreviewKeyDown -= Keys; win.PreviewMouseDown -= Mouse; } win = null; });
        }
        void Keys(object s, KeyEventArgs e) { if (e.Key == Key.Escape && IsVisible && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Ui.Try(back); } }
        void Mouse(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.XButton1 && IsVisible) { e.Handled = true; Ui.Try(back); } }

        // The white keyboard ring only appears for someone who came here by keyboard.
        public static bool ByKeys { get { return InputManager.Current.MostRecentInputDevice is KeyboardDevice; } }
        static string N(double n) { return n.ToString("N0", CultureInfo.InvariantCulture); }
        static string Percent(double part) { var p = Math.Round(100 * part); return p < 1 ? "under 1%" : p + "%"; }

        void Build()
        {
            for (int i = 0; i < 4; i++) page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); page.Children.Add(Head());
            if (story.Main == null) { var e = Empty(); Grid.SetRow(e, 1); page.Children.Add(e); fits.Add((w, h, small) => rowA = 300); return; }
            var a = new Grid(); a.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) }); a.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) }); a.Children.Add(Total()); var m = MainGame(); m.Margin = new Thickness(Gap, 0, 0, 0); Grid.SetColumn(m, 1); a.Children.Add(m); Put(a, 1);
            bool next = story.Next.Count > 0, kinds = story.Kinds.Count > 0, years = story.Years.Count > 1;
            if (next || kinds)
            {
                var b = new Grid(); if (next) b.Children.Add(Next()); if (kinds) { var k = Kinds(); if (next) { b.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) }); b.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) }); k.Margin = new Thickness(Gap, 0, 0, 0); Grid.SetColumn(k, 1); } b.Children.Add(k); } Put(b, 2);
            }
            if (years) Put(Years(), 3);
            // Runs first: how the height is shared out. Nothing grows beyond what looks good when a part is missing.
            fits.Insert(0, (w, h, small) =>
            {
                bool b = next || kinds; double free = h - Gap * ((b ? 1 : 0) + (years ? 1 : 0)), parts = 0.27 + (b ? 0.38 : 0) + (years ? 0.35 : 0);
                // Covers stop growing when they are as wide as their column; what is left goes to the rows above.
                rowC = years ? Math.Max(280, Math.Min(Math.Floor(YearWide(w) / 0.75) + YearText, free * 0.35 / parts)) : 0; free -= rowC; parts -= years ? 0.35 : 0;
                rowB = b ? Math.Max(290, Math.Min(next ? Math.Floor(NextWide(w) / 0.75) + NextText : 420, free * 0.38 / parts)) : 0; rowA = Math.Max(small ? 220 : 270, Math.Min(small ? 280 : 400, free - rowB));
                page.RowDefinitions[1].Height = new GridLength(rowA); page.RowDefinitions[2].Height = new GridLength(rowB > 0 ? rowB + Gap : 0); page.RowDefinitions[3].Height = new GridLength(rowC > 0 ? rowC + Gap : 0);
            });
        }
        const double YearText = 167, NextText = 164;                                                                            // what a row needs besides its covers
        int YearCount(double w) { return Math.Max(2, Math.Min(story.Years.Count, (int)((w - 52) / 92))); }
        double YearWide(double w) { return Math.Min(210, (w - 52 + 16) / YearCount(w) - 16); }
        double NextWide(double w) { return Math.Min(260, ((story.Kinds.Count > 0 ? (w - Gap) * 0.6 : w) - 54 + 18) / 5 - 18); }
        void Put(FrameworkElement e, int row) { if (row > 1) e.Margin = new Thickness(0, Gap, 0, 0); Grid.SetRow(e, row); page.Children.Add(e); }
        void Fit()
        {
            double w = Math.Max(480, (ActualWidth > 0 ? ActualWidth : 1874) - 2 * Side - 6), h = ActualHeight > 0 ? ActualHeight : 1267; bool small = w < 1390 || h < 880; double top = small ? 40 : 44;
            page.Width = w; page.Margin = new Thickness(Side, top, 0, 28); foreach (var f in fits) f(w, h - top - 28 - 52 - 2, small);
        }

        FrameworkElement Head()
        {
            var d = new DockPanel { Height = 36, Margin = new Thickness(2, 0, 0, 16) }; home = Ui.Quiet("\uE72B", "Home", "Back to Home", back); home.ToolTip = "Back to Home (Esc)"; home.Margin = new Thickness(-4, 0, 12, 0); home.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(home);
            var t = title = Ui.Text("Your gaming life", "TextBrush", 26, true); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t);
            var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }; told = Ui.Text("", "TextBrushDarker", 14, false); told.VerticalAlignment = VerticalAlignment.Center; told.Margin = new Thickness(0, 0, 14, 0); r.Children.Add(told);
            save = Ui.Quiet("\uE74E", "Save as picture", "Save as picture", Save); save.ToolTip = "Puts a picture of this page in your Pictures folder"; if (story.Main != null) r.Children.Add(save); d.Children.Add(r); return d;
        }
        static Border Plate(FrameworkElement child, Thickness pad) { return new Border { CornerRadius = new CornerRadius(20), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Padding = pad, Child = child }; }
        static StackPanel Title(string text, string note)
        {
            var s = new StackPanel { Margin = new Thickness(0, 0, 0, 14) }; s.Children.Add(Ui.Text(text, "TextBrush", 19, true)); var n = Ui.Text(note, "TextBrushDarker", 13, false); n.ToolTip = note; n.Margin = new Thickness(0, 2, 0, 0); s.Children.Add(n); DockPanel.SetDock(s, Dock.Top); return s;
        }
        static FrameworkElement Empty()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var i = new TextBlock { Text = "\uE7FC", FontFamily = Ui.Icons, FontSize = 44, HorizontalAlignment = HorizontalAlignment.Center }; i.SetResourceReference(TextBlock.ForegroundProperty, "GlyphBrush"); s.Children.Add(i);
            var a = Ui.Text("Your story starts with the first game", "TextBrush", 22, true); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 14, 0, 4); s.Children.Add(a); var b = Ui.Text("Once you have played something, your hours and favorites show up here.", "TextBrushDarker", 15, false); b.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(b);
            var p = Plate(s, new Thickness(20)); p.Height = 300; return p;
        }

        // ---- 1. Everything together
        FrameworkElement Total()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(Ui.Text("All your games together", "GlyphBrush", 14, true));
            var hours = HomeView.Hours(story.Total); var cut = hours.IndexOf(' '); var line = new StackPanel { Orientation = Orientation.Horizontal }; var big = Ui.Text(hours.Substring(0, cut), "TextBrush", 84, true); Ui.Accent(big, TextBlock.ForegroundProperty); line.Children.Add(big); var unit = Ui.Text(hours.Substring(cut + 1), "TextBrush", 26, true); unit.VerticalAlignment = VerticalAlignment.Bottom; line.Children.Add(unit); s.Children.Add(line);
            double days = story.Total / 86400.0; var say = Ui.Text((days >= 2 ? "That is about " + N(Math.Round(days)) + " full days, in " : "Played in ") + (story.Played == 1 ? "one game" : N(story.Played) + " different games") + ", as counted by your stores, one copy of each game.", "TextBrush", 15.5, false); say.TextWrapping = TextWrapping.Wrap; s.Children.Add(say);
            if (story.Month != null) { var m = Ui.Text(story.Month, "TextBrushDarker", 14, false); m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(0, 8, 0, 0); s.Children.Add(m); }
            fits.Add((w, h, small) => { big.FontSize = small ? 60 : w > 2100 ? 104 : 88; unit.FontSize = small ? 20 : 26; unit.Margin = new Thickness(12, 0, 0, small ? 11 : w > 2100 ? 20 : 16); say.FontSize = small ? 14 : 16; }); return Plate(s, new Thickness(30, 18, 26, 20));
        }

        // ---- 2. The main game, apart from the rest
        FrameworkElement MainGame()
        {
            var g = story.Main; var root = new Grid(); root.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = Ui.Tile }); var clip = new Grid(); clip.SizeChanged += (s, e) => clip.Clip = new RectangleGeometry(new Rect(0, 0, clip.ActualWidth, clip.ActualHeight), 20, 20);
            var bg = HomeView.PathOf(api, g.BackgroundImage); var cover = HomeView.PathOf(api, g.CoverImage); if (bg != null) { var art = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality); Ui.Load(art, bg, 1600); clip.Children.Add(art); }
            clip.Children.Add(new Border { Background = HomeView.Fade(new Point(0, 0), new Point(1, 0), 0xF2, 0.0, 0.9) }); clip.Children.Add(new Border { Background = HomeView.Fade(new Point(0, 1), new Point(0, 0), 0xA0, 0.0, 0.7) }); root.Children.Add(clip); root.Children.Add(new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), BorderBrush = Ui.Edge, IsHitTestVisible = false });
            var row = new DockPanel { Margin = new Thickness(28) }; root.Children.Add(row); if (cover != null) { var c = Cover(g, 14); c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(0, 0, 28, 0); row.Children.Add(c); fits.Add((w, h, small) => { c.Height = rowA - 56; c.Width = Math.Round((rowA - 56) * 0.75); }); }
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(info); info.Children.Add(Ui.Text(story.Played == 1 ? "Your game" : "Your main game", "GlyphBrush", 14, true)); var name = Ui.Text(g.Name, "TextBrush", 36, true); name.TextWrapping = TextWrapping.Wrap; name.ToolTip = g.Name; name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; info.Children.Add(name);
            double part = story.Total == 0 ? 0 : g.Playtime / (double)story.Total; var hours = Ui.Text(HomeView.Hours(g.Playtime) + (story.Played == 1 ? ", all of your time so far" : ", " + Percent(part) + " of all your time"), "TextBrush", 17, false); info.Children.Add(hours);
            if (story.Played > 1) { var bar = Bar(part, 8); bar.Margin = new Thickness(0, 14, 0, 0); bar.HorizontalAlignment = HorizontalAlignment.Left; info.Children.Add(bar); fits.Add((w, h, small) => bar.Width = Math.Max(160, Math.Min(520, w * 0.6 - Gap - 88 - (rowA - 56) * 0.75))); }
            fits.Add((w, h, small) => { double size = small ? 28 : 40; if (g.Name.Length > 26) size *= 0.76; name.FontSize = size; name.LineHeight = Math.Round(size * 1.18); name.MaxHeight = name.LineHeight * 2; name.Margin = new Thickness(0, 4, 0, 6); hours.FontSize = small ? 14.5 : 17; }); return root;
        }

        // ---- 3. The next five
        FrameworkElement Next()
        {
            var d = new DockPanel(); d.Children.Add(Title(story.Next.Count == 1 ? "Your next favorite" : "Your next " + new[] { "", "", "two", "three", "four", "five" }[story.Next.Count], "Apart from " + story.Main.Name + ", these have your most hours")); var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = 5, Margin = new Thickness(-9, 0, -9, 0) }; d.Children.Add(row); double most = story.Next[0].Playtime;
            foreach (var x in story.Next)
            {
                var g = x; var s = new StackPanel { Margin = new Thickness(9, 0, 9, 0) }; var c = Cover(g, 13); c.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(c); var n = Ui.Text(g.Name, "TextBrush", 14, true); n.ToolTip = g.Name; n.Margin = new Thickness(1, 10, 0, 1); s.Children.Add(n); s.Children.Add(Ui.Text(HomeView.Hours(g.Playtime), "TextBrushDarker", 13.5, false)); var b = Bar(g.Playtime / most, 6); b.Margin = new Thickness(0, 8, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(b); row.Children.Add(s);
                fits.Add((w, h, small) => { double high = Math.Min(rowB - NextText, NextWide(w) / 0.75); c.Height = Math.Floor(high); c.Width = b.Width = Math.Floor(high * 0.75); });
            }
            return Plate(d, new Thickness(26, 20, 26, 18));
        }

        // ---- 4. Kinds of games
        FrameworkElement Kinds()
        {
            var d = new DockPanel(); d.Children.Add(Title("What you play most", (story.Played > 1 ? "Apart from " + story.Main.Name + ". " : "") + "One game can be several kinds")); var rows = new System.Windows.Controls.Primitives.UniformGrid { Columns = 1, Rows = 5 }; d.Children.Add(rows);
            foreach (var k in story.Kinds)
            {
                var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var l = new DockPanel { Margin = new Thickness(0, 0, 0, 7) }; fits.Add((w, x, small) => l.Margin = new Thickness(0, 0, 0, small ? 3 : 7)); var h = Ui.Text(HomeView.Hours(k.Item2), "TextBrushDarker", 14, false); DockPanel.SetDock(h, Dock.Right); l.Children.Add(h); l.Children.Add(Ui.Text(k.Item1, "TextBrush", 15, true)); s.Children.Add(l); s.Children.Add(Bar(story.Rest == 0 ? 0 : k.Item2 / (double)story.Rest, 8)); rows.Children.Add(s);
            }
            return Plate(d, new Thickness(26, 20, 26, 14));
        }

        // ---- 5. Years. The only date a store keeps is the last one, so each year shows a game that was last played then.
        FrameworkElement Years()
        {
            var d = new DockPanel(); d.Children.Add(Title("When you last played them", "The biggest game you put down in each year")); var holder = new Grid(); d.Children.Add(holder); var line = new Border { Height = 2, Background = Ui.Raised, VerticalAlignment = VerticalAlignment.Top }; holder.Children.Add(line); var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; holder.Children.Add(row);
            fits.Add((w, h, small) =>
            {
                int n = YearCount(w); double high = Math.Floor(Math.Min(rowC - YearText, YearWide(w) / 0.75)); line.Margin = new Thickness(0, high + 17, 0, 0); row.Margin = new Thickness(-8, 0, -8, 0); holder.HorizontalAlignment = HorizontalAlignment.Left; holder.Width = Math.Min(w - 54, n * (YearWide(w) + 60));      // two or three years stay together on the left
                row.Columns = n; if (row.Children.Count != n) { row.Children.Clear(); foreach (var y in story.Years.Skip(story.Years.Count - n)) row.Children.Add(Year(y)); }
                foreach (StackPanel s in row.Children) { var c = (FrameworkElement)s.Children[0]; c.Height = high; c.Width = Math.Floor(high * 0.75); }
            });
            return Plate(d, new Thickness(26, 20, 26, 16));
        }
        FrameworkElement Year(Tuple<int, Game> y)
        {
            var g = y.Item2; var s = new StackPanel { Margin = new Thickness(8, 0, 8, 0) }; var c = Cover(g, 11); s.Children.Add(c); var dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 13, 0, 7) }; Ui.Accent(dot, Border.BackgroundProperty); s.Children.Add(dot);
            var t = Ui.Text(y.Item1.ToString(CultureInfo.InvariantCulture), "TextBrush", 15, true); t.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(t); var n = Ui.Text(g.Name, "TextBrushDarker", 12.5, false); n.HorizontalAlignment = HorizontalAlignment.Center; n.ToolTip = g.Name; s.Children.Add(n); return s;
        }

        static readonly ControlTemplate bare = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        // A cover that opens the game's page. A hidden game has no page to open, so there it is only a picture.
        FrameworkElement Cover(Game g, double r)
        {
            var path = HomeView.PathOf(api, g.CoverImage); var p = HomeView.Picture(path, r, 400, null); if (path == null) { var n = Ui.Text(g.Name, "TextBrush", 13, true); n.TextWrapping = TextWrapping.Wrap; n.TextAlignment = TextAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(8); p.Children.Add(n); }
            var ring = new Border { CornerRadius = new CornerRadius(r), BorderThickness = new Thickness(1), BorderBrush = Ui.Edge, IsHitTestVisible = false }; p.Children.Add(ring); var tip = g.Name + ", " + HomeView.Hours(g.Playtime) + " in all" + (g.LastActivity == null ? "" : ", last played " + HomeView.Ago(g.LastActivity.Value)); var note = LifeStory.Note(g); if (note != null)
            {
                tip += ". " + Aura.Closed.Find(g).Words; var t = Ui.Text(note, "TextBrush", 11.5, false); t.Foreground = Brushes.White; var pill = new Border { CornerRadius = new CornerRadius(9), Background = Ui.Rgba(0xD8, 0x0B, 0x0F, 0x17), Padding = new Thickness(8, 2, 8, 3), Child = t };
                p.Children.Add(new Viewbox { Child = pill, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(5, 0, 5, 7), IsHitTestVisible = false });
            }
            if (g.Hidden) { p.ToolTip = tip; p.Background = Brushes.Transparent; return p; }
            var b = new Button { Template = bare, Content = p, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = tip }; AutomationProperties.SetName(b, tip + ". Open its page"); b.Click += (s, e) => { e.Handled = true; Ui.Try(() => Finder.Page(api, g)); };
            Action look = () => { bool on = b.IsMouseOver || b.IsKeyboardFocused; if (b.IsKeyboardFocused) ring.BorderBrush = Brushes.White; else if (on) Ui.Accent(ring, Border.BorderBrushProperty); else ring.BorderBrush = Ui.Edge; ring.BorderThickness = new Thickness(on ? 2 : 1); }; b.MouseEnter += (s, e) => look(); b.MouseLeave += (s, e) => look(); b.IsKeyboardFocusedChanged += (s, e) => look(); return b;
        }
        static Grid Bar(double part, double high)
        {
            part = Math.Max(0.004, Math.Min(1, part)); var g = new Grid { Height = high }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(part, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - part, GridUnitType.Star) });
            var b = new Border { CornerRadius = new CornerRadius(high / 2), Background = Ui.Raised }; Grid.SetColumnSpan(b, 2); g.Children.Add(b); var f = new Border { CornerRadius = new CornerRadius(high / 2), MinWidth = high }; Ui.Accent(f, Border.BackgroundProperty); g.Children.Add(f); return g;
        }

        // ---- The picture. Drawn from the page as it is, without its buttons, and written only on a click.
        RenderTargetBitmap Draw()
        {
            double pad = 32, w = page.ActualWidth + 2 * pad, h = page.ActualHeight + 2 * pad, k = Math.Max(1, 1920 / w); var hide = new FrameworkElement[] { home, save }; var was = told.Text; try
            {
                foreach (var x in hide) x.Opacity = 0; told.Text = DateTime.Today.ToString("D", CultureInfo.CurrentCulture); page.UpdateLayout();
                title.RenderTransform = new TranslateTransform(-title.TransformToAncestor(page).Transform(new Point()).X + 2, 0); told.RenderTransform = new TranslateTransform(page.ActualWidth - told.TransformToAncestor(page).Transform(new Point(told.ActualWidth, 0)).X - 4, 0);
                page.UpdateLayout(); var at = VisualTreeHelper.GetOffset(page); var v = new DrawingVisual(); using (var c = v.RenderOpen())
                {
                    c.DrawRectangle(Ui.Rgba(255, 0x0B, 0x0F, 0x17), null, new Rect(0, 0, w, h)); var glow = TryFindResource("WindowBackgourndBrush") as Brush; if (glow != null) c.DrawRectangle(glow, null, new Rect(0, 0, w, h));
                    c.DrawRectangle(new VisualBrush(page) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(at.X, at.Y, page.ActualWidth, page.ActualHeight) }, null, new Rect(pad, pad, page.ActualWidth, page.ActualHeight));
                }
                var b = new RenderTargetBitmap((int)Math.Ceiling(w * k), (int)Math.Ceiling(h * k), 96 * k, 96 * k, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
            }
            finally { foreach (var x in hide) x.Opacity = 1; title.RenderTransform = told.RenderTransform = null; told.Text = was; }
        }
        void Save()
        {
            var picture = Draw(); save.IsEnabled = false; told.Text = "Saving\u2026"; var ui = Dispatcher; var folder = Folder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            Task.Factory.StartNew(() =>
            {
                string file = null; try
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) throw new DirectoryNotFoundException("no Pictures folder"); var name = "My gaming life " + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(picture));
                    using (var m = new MemoryStream()) { e.Save(m); for (int i = 1; file == null; i++) { var to = Path.Combine(folder, name + (i == 1 ? "" : " (" + i + ")") + ".png"); try { using (var f = new FileStream(to, FileMode.CreateNew, FileAccess.Write)) m.WriteTo(f); file = to; } catch (IOException) { if (i > 200 || !File.Exists(to)) throw; } } }      // never writes over a picture that is already there
                }
                catch (Exception x) { Plugin.Log.Error(x, "picture not saved"); file = null; }
                ui.BeginInvoke(new Action(() => Ui.Try(() => { save.IsEnabled = true; told.Text = file == null ? "The picture could not be saved." : "Saved in your Pictures folder as " + Path.GetFileName(file); told.ToolTip = file; })));
            });
        }

        // ---- Self-test
        public static string SelfTest(IPlayniteAPI api)
        {
            var o = new List<string>(); int bad = 0; Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); }; var today = DateTime.Today; var none = new List<Journal.Session>(); var all = api.Database.Games.ToList(); var past = LifeStory.Past(api); var s = LifeStory.Of(all, none, today, past);
            o.Add("total " + (s.Total / 3600.0).ToString("0.0", CultureInfo.InvariantCulture) + " h in " + s.Played + " games; main " + (s.Main == null ? "none" : s.Main.Name + " " + (s.Main.Playtime / 3600.0).ToString("0.0", CultureInfo.InvariantCulture) + " h, " + Percent(s.Main.Playtime / (double)Math.Max(1, s.Total))));
            o.Add("next: " + string.Join("; ", s.Next.Select(g => g.Name + " " + (g.Playtime / 3600.0).ToString("0.0", CultureInfo.InvariantCulture)))); o.Add("kinds: " + string.Join("; ", s.Kinds.Select(k => k.Item1 + " " + (k.Item2 / 3600.0).ToString("0.0", CultureInfo.InvariantCulture)))); o.Add("years: " + string.Join("; ", s.Years.Select(y => y.Item1 + " " + y.Item2.Name)));
            var seen = all.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name)).ToList(); o.Add("every visible entry " + (seen.Sum(g => (double)g.Playtime) / 3600).ToString("0.0", CultureInfo.InvariantCulture) + " h; left out as tools: " + string.Join("; ", seen.Where(HomeView.IsTool).Select(g => g.Name + " " + (g.Playtime / 3600.0).ToString("0.0", CultureInfo.InvariantCulture))) + "; same title: " + string.Join("; ", seen.Where(g => !HomeView.IsTool(g)).GroupBy(g => Titles.Key(g.Name)).Where(x => x.Count() > 1).Select(x => string.Join(" = ", x.Select(g => g.Name + " " + (g.Playtime / 3600.0).ToString("0.0", CultureInfo.InvariantCulture))))));
            Func<string, double, Game> make = (name, h) => new Game(name) { Playtime = (ulong)(h * 3600) }; var one = LifeStory.Of(new[] { make("Only", 5) }, none, today); check(one.Main.Name == "Only" && one.Played == 1 && one.Next.Count == 0 && one.Years.Count == 0, "one game"); var zero = LifeStory.Of(new Game[0], none, today); check(zero.Main == null && zero.Total == 0, "empty library");
            var hid = make("Secret", 900); hid.Hidden = true; var two = LifeStory.Of(new[] { make("Halo Wars", 10), make("Halo Wars: Definitive Edition", 4), hid, make("Other", 3), make("Never", 0) }, none, today); check(two.Total == 13 * 3600 && two.Played == 2, "two copies count once, hidden games never");
            // Closed games
            var shut = make("New World: Aeternum", 642); shut.Hidden = true; shut.LastActivity = new DateTime(2026, 2, 4); var copy = make("New World: Aeternum", 20); copy.Hidden = true; var tool = make("Wallpaper Engine", 8); tool.Hidden = true; var mine = make("Mine", 50); var away = new[] { shut, copy, tool }.ToDictionary(g => g.Id, g => LifeStory.Same(g.Name));
            check(LifeStory.Of(new[] { shut, copy, tool, hid, mine }, none, today, away).Total == 692 * 3600 && LifeStory.Of(new[] { shut, mine }, none, today, away).Main == shut, "a closed game that was put away counts once; tools and games the player hid do not");
            check(LifeStory.Of(new[] { shut, mine }, none, today, new Dictionary<Guid, string>()).Total == 50 * 3600, "the same game hidden by the player stays out"); var live = make("New World: Aeternum", 30); check(LifeStory.Of(new[] { shut, live }, none, today, away).Total == 30 * 3600, "a visible copy is the one that counts");
            var nw = Aura.Closed.Find(shut); if (nw != null) { bool was = nw.Checked; var date = nw.Date; try { nw.Date = today.AddDays(-1); nw.Checked = false; var before = LifeStory.Note(shut); nw.Checked = true; check(before == null && LifeStory.Note(shut) == "Servers closed", "New World: note only once the closing is checked"); } finally { nw.Checked = was; nw.Date = date; } } else check(false, "New World is in the closed list");
            var d1 = make("Destiny", 654); var d2 = make("Destiny (Xbox One)", 200); var beta = make("Destiny Beta", 9); foreach (var g in new[] { d1, d2, beta }) g.Hidden = true; var cons = new[] { d1, d2, beta }.ToDictionary(g => g.Id, g => LifeStory.Same(g.Name)); check(LifeStory.Of(new[] { d1, d2, beta, mine }, none, today, cons).Total == 704 * 3600, "one game on two consoles counts once, its beta never");
            var put = s.All.Where(g => g.Hidden).ToList(); check(put.All(g => past.ContainsKey(g.Id) && !HomeView.IsTool(g)), "every hidden game counted was put away by Aura Tidy"); check(s.All.Select(g => LifeStory.Same(g.Name)).Distinct().Count() == s.All.Count, "no title twice");
            Func<Game, string> row = g => g.Name + " | " + (g.Playtime / 3600.0).ToString("0.0", CultureInfo.InvariantCulture) + " h | " + (g.Source == null ? "?" : g.Source.Name) + " | " + (g.LastActivity == null ? "no date" : g.LastActivity.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            o.Add("COUNTED from hidden entries, " + put.Count + " games, " + (put.Sum(g => (double)g.Playtime) / 3600).ToString("0.0", CultureInfo.InvariantCulture) + " h:"); foreach (var g in put) o.Add("  + " + row(g));
            var chosen = new HashSet<Guid>(s.All.Select(g => g.Id)); var left = all.Where(g => g.Hidden && g.Playtime > 0 && !chosen.Contains(g.Id)).OrderByDescending(g => g.Playtime).ToList(); o.Add("NOT counted, hidden and played, " + left.Count + ":"); foreach (var g in left) { string k; o.Add("  - " + row(g) + (past.TryGetValue(g.Id, out k) ? " | copy or test, key " + k : " | add-on, version, test, tool or hidden by the player")); }
            Func<int, DateTime, List<Journal.Session>> days = (n, from) => Enumerable.Range(0, n).Select(i => new Journal.Session { Game = one.Main.Id, Name = "Only", Start = from.AddDays(i).AddHours(12).ToUniversalTime(), End = from.AddDays(i).AddHours(14).ToUniversalTime(), Seconds = 7200 }).ToList(); var mid = new DateTime(2027, 3, 20);
            check(LifeStory.Of(all, days(6, new DateTime(2027, 3, 2)), mid).Month == null, "six days of sessions: no month"); var m7 = LifeStory.Of(all, days(7, new DateTime(2027, 3, 2)), mid).Month; check(m7 == "Since " + HomeView.Day(new DateTime(2027, 3, 2)) + ": 14 hours on 7 days, most of all Only, counting games started here.", "seven days: " + m7); var m9 = LifeStory.Of(all, days(35, new DateTime(2027, 2, 10)), mid).Month; check(m9 != null && m9.StartsWith("This month: 32 hours on 16 days"), "a full month: " + m9);
            check(LifeStory.Of(all, days(9, new DateTime(2027, 1, 2)), mid).Month == null, "nothing this month: no line");
            var late = days(9, new DateTime(2027, 2, 1)); late.Add(new Journal.Session { Game = one.Main.Id, Name = "Only", Start = new DateTime(2027, 2, 28, 23, 0, 0).ToUniversalTime(), End = new DateTime(2027, 3, 1, 3, 0, 0).ToUniversalTime(), Seconds = 14400 }); var ml = LifeStory.Of(all, late, mid).Month; check(ml != null && ml.StartsWith("This month: 4 hours on 1 day,"), "a night over the end of the month counts where most of it was: " + ml); return (bad == 0 ? "LIFE: all passed" : "LIFE: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
        // Benches only: other libraries to look at.
        static List<Game> pretend; static List<Journal.Session> pretendDays;
        public static string BenchEmpty() { pretendDays = null; pretend = new List<Game>(); return "empty library"; }
        public static string BenchOne(IPlayniteAPI api) { pretendDays = null; pretend = api.Database.Games.Where(g => !g.Hidden && g.Name == "Valheim").ToList(); return pretend.Count + " game"; }
        public static string BenchFew(IPlayniteAPI api) { pretend = api.Database.Games.Where(g => !g.Hidden && (g.Name == "Valheim" || g.Name == "Grounded" || g.Name == "Lost Ark")).ToList(); return pretend.Count + " games"; }
        public static string BenchMonth(IPlayniteAPI api) { pretend = null; var g = api.Database.Games.First(x => !x.Hidden && x.Name == "Apex Legends"); pretendDays = Enumerable.Range(0, 9).Select(i => DateTime.Today.AddDays(-i).AddHours(1)).Select(t => new Journal.Session { Game = g.Id, Name = g.Name, Start = t.ToUniversalTime(), End = t.AddHours(3).ToUniversalTime(), Seconds = 10000 }).ToList(); return "nine days of sessions"; }
        public static string BenchNoFolder() { Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "out", "missing"); return Folder; }
        // Benches only: pictures go to the bench's own output folder.
        public static string BenchFolder() { Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "out", "saved"); Directory.CreateDirectory(Folder); return Folder; }
    }
}
