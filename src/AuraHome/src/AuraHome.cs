// Aura Home: a start page for Playnite. Reads the library only; it never changes a game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace AuraHome
{
    public class Options { public bool OpenAtStart { get; set; } public bool FollowColors { get; set; } public DateTime? TuckedShown { get; set; } public Options() { OpenAtStart = true; FollowColors = true; } }

    public class Plugin : GenericPlugin
    {
        public static readonly ILogger Log = LogManager.GetLogger();
        public override Guid Id { get { return new Guid("9d2e6a17-51c3-4f0e-b8a4-6f3d7c20e911"); } }
        const string Title = "Home"; readonly string file; Options o = new Options();

        public Plugin(IPlayniteAPI api) : base(api)
        {
            Properties = new GenericPluginProperties { HasSettings = false };
            file = Path.Combine(GetPluginUserDataPath(), "options.json");
            try { if (File.Exists(file)) o = Serialization.FromJsonFile<Options>(file) ?? o; } catch (Exception e) { Log.Error(e, "options"); }
            var folder = Path.GetDirectoryName(file); Quietly("choices", () => Verdicts.Open(folder)); Quietly("journal", () => Journal.Open(folder));
        }
        static void Quietly(string what, Action a) { try { a(); } catch (Exception e) { Log.Error(e, what); } }
        public override void OnGameStarted(OnGameStartedEventArgs a) { Quietly("journal start", () => Journal.Start(a.Game)); }
        public override void OnGameStopped(OnGameStoppedEventArgs a) { Quietly("journal stop", () => Journal.Stop(a.Game, a.ElapsedSeconds)); }
        // The drive glyph in Windows' icon font is a tiny dash next to the other icons, so draw one that fills the same box.
        static FrameworkElement DriveIcon()
        {
            var p = new System.Windows.Shapes.Path { StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Data = Geometry.Parse("M3.5,1.75 H14.5 A1.75,1.75 0 0 1 16.25,3.5 V6.5 A1.75,1.75 0 0 1 14.5,8.25 H3.5 A1.75,1.75 0 0 1 1.75,6.5 V3.5 A1.75,1.75 0 0 1 3.5,1.75 Z M3.5,9.75 H14.5 A1.75,1.75 0 0 1 16.25,11.5 V14.5 A1.75,1.75 0 0 1 14.5,16.25 H3.5 A1.75,1.75 0 0 1 1.75,14.5 V11.5 A1.75,1.75 0 0 1 3.5,9.75 Z M4.75,5 H4.8 M4.75,13 H4.8 M9.5,5 H13.25 M9.5,13 H13.25") };
            p.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding { Path = new PropertyPath(System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self });
            var g = new Grid { Width = 18, Height = 18 }; g.Children.Add(p); return g;
        }
        public override IEnumerable<SidebarItem> GetSidebarItems()
        {
            yield return new SidebarItem
            {
                Title = Title, Type = SiderbarItemType.View, IconPadding = new Thickness(11),
                Icon = new TextBlock { Text = "\uE80F", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets") },
                Opened = () => new LifeHost(PlayniteApi, this)
            };
            yield return new SidebarItem
            {
                Title = "Storage", Type = SiderbarItemType.View, IconPadding = new Thickness(11),
                Icon = DriveIcon(),
                Opened = () => new StorageView(PlayniteApi)
            };
        }
        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs a)
        {
            yield return new MainMenuItem { MenuSection = "@Aura Home", Description = "Your gaming life", Action = x => Quietly("life page", ShowLife) };
            yield return new MainMenuItem { MenuSection = "@Aura Home", Description = o.OpenAtStart ? "Stop opening Home at startup" : "Open Home at startup", Action = x => { o.OpenAtStart = !o.OpenAtStart; Save(); } };
            yield return new MainMenuItem { MenuSection = "@Aura Home", Description = o.FollowColors ? "Stop colors following the game" : "Let colors follow the game", Action = x => { o.FollowColors = !o.FollowColors; Save(); if (o.FollowColors) Recolor(); else Colors.Off(); } };
        }
        // The day the "tucked away" line was first on screen. A night runs until 5 in the morning.
        static DateTime Night(DateTime t) { return t.AddHours(-5).Date; }
        public bool TuckedEarlier { get { return o.TuckedShown != null && Night(o.TuckedShown.Value) < Night(DateTime.Now); } }
        public void TuckedSeen() { if (o.TuckedShown != null) return; o.TuckedShown = DateTime.Now; Save(); }
        public void ShowLife() { LifeHost.Show(OpenHome); }
        void Save() { try { var t = file + ".tmp"; File.WriteAllText(t, Serialization.ToJson(o, true), Encoding.UTF8); if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); } catch (Exception e) { Log.Error(e, "options not saved"); } }
        // On Home the banner's game sets the colors; in the library it's the selected game.
        Game banner, selected;
        public override void OnGameSelected(OnGameSelectedEventArgs a) { selected = a.NewValue != null && a.NewValue.Count > 0 ? a.NewValue[0] : null; Recolor(); }
        public void Banner(Game g) { banner = g; Recolor(); }
        void Recolor()
        {
            if (!o.FollowColors || PlayniteApi.ApplicationInfo.Mode != ApplicationMode.Desktop) return;
            try { var g = banner ?? selected; Colors.Show(g == null ? null : HomeView.PathOf(PlayniteApi, g.CoverImage) ?? HomeView.PathOf(PlayniteApi, g.BackgroundImage)); } catch (Exception e) { Log.Error(e, "colors"); }
        }
        public override void OnApplicationStarted(OnApplicationStartedEventArgs a)
        {
            if (!o.OpenAtStart || PlayniteApi.ApplicationInfo.Mode != ApplicationMode.Desktop) return;
            Application.Current.Dispatcher.BeginInvoke(new Action(OpenHome), DispatcherPriority.Loaded);
        }
        // Playnite has no official call for "open this sidebar page", so press our own sidebar button.
        // If a future version changes this, Home simply waits to be clicked.
        void OpenHome()
        {
            try
            {
                foreach (Window w in Application.Current.Windows)
                {
                    var vm = w.DataContext; var p = vm == null ? null : vm.GetType().GetProperty("SidebarItems"); if (p == null) continue;
                    foreach (var i in (IEnumerable)p.GetValue(vm, null))
                    {
                        dynamic d = i; string t = null; try { t = d.SideItem.Title as string; } catch { try { t = d.Title as string; } catch { } }
                        if (t != Title) continue;
                        var c = i.GetType().GetProperty("Command").GetValue(i, null) as ICommand; if (c != null) c.Execute(null); Log.Info("opened at startup"); return;
                    }
                }
                Log.Warn("sidebar button not found");
            }
            catch (Exception e) { Log.Error(e, "could not open Home at startup"); }
        }
    }

    static class Ui
    {
        public static TextBlock Text(string s, string brush, double size, bool bold)
        {
            var t = new TextBlock { Text = s, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush); t.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily");
            if (bold) t.FontWeight = FontWeights.SemiBold; return t;
        }
        public static SolidColorBrush Rgba(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
        public static readonly Brush Glass = Rgba(0x1F, 255, 255, 255), GlassDeep = Rgba(0xCC, 0x24, 0x2C, 0x3E), Raised = Rgba(0x2E, 255, 255, 255), Edge = Rgba(0x1F, 255, 255, 255), Dark = Rgba(255, 0x07, 0x10, 0x1C), Tile = Rgba(255, 0x12, 0x19, 0x29), Dot = Rgba(255, 0x7F, 0xE0, 0xC4);
        // A live reference, so accents follow the game's colors.
        public static void Accent(FrameworkElement e, DependencyProperty p) { e.SetResourceReference(p, Application.Current.TryFindResource("AuraAccentBrush") != null ? "AuraAccentBrush" : "GlyphBrush"); }
        static ControlTemplate Shell()
        {
            var b = new FrameworkElementFactory(typeof(Border), "B"); b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty)); b.SetValue(Border.BorderThicknessProperty, new Thickness(2)); b.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); c.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); b.AppendChild(c);
            var t = new ControlTemplate(typeof(Button)) { VisualTree = b };
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "B")); t.Triggers.Add(h);
            var f = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.White, "B")); t.Triggers.Add(f); return t;
        }
        static readonly ControlTemplate shell = Shell();
        public static Button Pill(string label, bool primary, double size, Thickness pad, Action go)
        {
            var b = new Button { Content = label, Template = shell, Padding = pad, FontSize = size, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null, Background = GlassDeep, Foreground = primary ? Dark : Brushes.White };
            if (primary) Accent(b, Control.BackgroundProperty); b.SetResourceReference(Control.FontFamilyProperty, "FontFamily"); b.Click += (s, e) => { e.Handled = true; Try(go); }; return b;
        }
        // Button presses run in Playnite's message loop: an error that escapes there closes Playnite.
        public static void Try(Action a) { try { a(); } catch (Exception e) { Plugin.Log.Error(e, "button"); } }
        // Quiet: no fill until the mouse is over it, for the smaller choices next to a main button.
        public static Button Quiet(string glyph, string label, string name, Action go)
        {
            var b = Pill(label, false, 13.5, new Thickness(11, 7, 11, 8), go); b.Background = Brushes.Transparent; b.SetResourceReference(Control.ForegroundProperty, "TextBrush"); b.FontWeight = FontWeights.Normal; AutomationProperties.SetName(b, name);
            if (glyph != null)
            {
                var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(new TextBlock { Text = glyph, FontFamily = Icons, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
                if (label != null) p.Children.Add(new TextBlock { Text = label, Margin = new Thickness(7, 0, 0, 0) }); b.Content = p;
            }
            b.MouseEnter += (s, e) => b.Background = Glass; b.MouseLeave += (s, e) => b.Background = Brushes.Transparent; return b;
        }
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static TimeSpan Ms(int ms) { return TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? ms : 0); }      // follows Windows' "animation effects" switch
        static readonly Dictionary<string, WeakReference> known = new Dictionary<string, WeakReference>();       // pictures still in memory come back at once, without a fade
        public static void Load(Image img, string path, int width) { Load(img, path, width, null); }
        public static void Load(Image img, string path, int width, Action failed) { Load(img, path, width, failed, false); }
        static readonly HashSet<string> plain = new HashSet<string>();
        public static bool IsPlain(string path) { return plain.Contains(path); }          // known to be one flat colour
        // Some stores hand out a background that is a single flat grey. Dark or misty art still varies by more than this.
        static bool Plain(BitmapSource b)
        {
            double k = Math.Min(1, 32.0 / Math.Max(b.PixelWidth, b.PixelHeight)); var t = new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(k, k)), PixelFormats.Bgr32, null, 0); int w = t.PixelWidth, h = t.PixelHeight; var px = new byte[w * h * 4]; t.CopyPixels(px, w * 4, 0);
            for (int c = 0; c < 3; c++) { double sum = 0, two = 0; int n = w * h; for (int i = c; i < px.Length; i += 4) { sum += px[i]; two += px[i] * (double)px[i]; } if (Math.Sqrt(Math.Max(0, two / n - sum / n * (sum / n))) > 1.2) return false; } return true;
        }
        // Decode off the drawing thread, at the size it is shown, and fade in. With check on, a flat picture counts as failed.
        public static void Load(Image img, string path, int width, Action failed, bool check)
        {
            if (string.IsNullOrEmpty(path)) return; var key = width + "|" + path; WeakReference w; var ready = known.TryGetValue(key, out w) ? w.Target as BitmapSource : null; if (ready != null) { img.Source = ready; return; }
            img.Opacity = 0; var ui = img.Dispatcher;
            Task.Factory.StartNew(() =>
            {
                try
                {
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = width;
                    using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b.StreamSource = f; b.EndInit(); }
                    b.Freeze();
                    if (check && Plain(b)) { ui.BeginInvoke(new Action(() => { plain.Add(path); if (failed != null) Try(failed); })); return; }
                    ui.BeginInvoke(new Action(() => { known[key] = new WeakReference(b); img.Source = b; img.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(260))); }));
                }
                catch (Exception e) { Plugin.Log.Warn("image skipped: " + e.Message); if (failed != null) ui.BeginInvoke(new Action(() => Try(failed))); }
            });
        }
    }

    // Home. Hard limit: one message line, one banner with two games, one picker strip, three rows of ten. A new item replaces something.
    public class HomeView : UserControl
    {
        const double Gap = 16, Side = 28; const int Most = 10;
        readonly IPlayniteAPI api; readonly Plugin owner; readonly StackPanel page = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left }; readonly ScrollViewer scroll; readonly DispatcherTimer later;
        Game top; bool shown; string drawn; Window win; DateTime checkedUpdates;
        readonly List<List<Control>> lanes = new List<List<Control>>();                 // what the arrow keys walk through: across a lane, up and down between lanes
        readonly List<Action<double, double, bool>> fits = new List<Action<double, double, bool>>();      // page width, card width, small window

        public HomeView(IPlayniteAPI a, Plugin p)
        {
            api = a; owner = p; Focusable = true; IsTabStop = false; FocusVisualStyle = null;
            scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = page, Focusable = false }; Content = scroll;
            later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; later.Tick += (s, e) => { later.Stop(); Safe(false); };
            Loaded += (s, e) => { HearKnight(true); Ui.Try(Shown); }; Unloaded += (s, e) => { HearKnight(false); Ui.Try(Gone); }; SizeChanged += (s, e) => Ui.Try(Fit);
            Safe(true);
        }
        void Shown()
        {
            if (shown) return; shown = true; owner.Banner(top); api.Database.Games.ItemUpdated += Upd; api.Database.Games.ItemCollectionChanged += Col;
            win = Window.GetWindow(this); if (win != null) { win.PreviewTextInput += Typed; win.PreviewKeyDown += Keys; win.Activated += Back; }
            Seen(); FirstFocus(); CheckUpdates();
        }
        void Gone()
        {
            if (!shown) return; shown = false; later.Stop(); owner.Banner(null); api.Database.Games.ItemUpdated -= Upd; api.Database.Games.ItemCollectionChanged -= Col;
            if (win != null) { win.PreviewTextInput -= Typed; win.PreviewKeyDown -= Keys; win.Activated -= Back; } win = null;
        }
        void Upd(object s, ItemUpdatedEventArgs<Game> e) { Soon(); }
        void Col(object s, ItemCollectionChangedEventArgs<Game> e) { Soon(); }
        void Soon() { Dispatcher.BeginInvoke(new Action(() => { if (!shown) return; later.Stop(); later.Start(); })); }
        // Coming back to Playnite, perhaps hours later: refresh the greeting and "days ago", and put the keyboard back where it was.
        void Back(object s, EventArgs e) { Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => { if (!shown) return; Safe(false); CheckUpdates(); PutFocus(FocusKey()); })), DispatcherPriority.Input); }
        void CheckUpdates()
        {
            if ((DateTime.Now - checkedUpdates).TotalSeconds < 60 || api.Database.Games.Any(g => g.IsRunning)) return; checkedUpdates = DateTime.Now;
            Ready.Refresh(api, () => { if (shown) Safe(false); });
        }
        // Back from "Your gaming life": catch up with what changed meanwhile, and leave the keyboard on the way in.
        public void Returned() { bool redo = away != Guid.Empty; away = Guid.Empty; Safe(redo); Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => { if (shown) PutFocus(LifeView.ByKeys ? "life" : ""); })), DispatcherPriority.Input); }
        void Safe(bool always) { try { Build(always); } catch (Exception e) { Plugin.Log.Error(e, "home page"); } }

        public static bool IsTool(Game g) { return g.Name != null && g.Name.StartsWith("Wallpaper Engine", StringComparison.OrdinalIgnoreCase); }
        string FileOf(string id) { return PathOf(api, id); }
        public static string PathOf(IPlayniteAPI api, string id) { if (string.IsNullOrEmpty(id) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null; try { var p = api.Database.GetFullFilePath(id); return File.Exists(p) ? p : null; } catch { return null; } }
        public static string Ago(DateTime d)
        {
            var days = (DateTime.Today - d.Date).Days; if (days <= 0) return "today"; if (days == 1) return "yesterday"; if (days < 14) return days + " days ago";
            if (days < 60) return days / 7 + " weeks ago"; if (days < 730) return days / 30 + " months ago"; return days / 365 + " years ago";
        }
        // "1,234 hours", "25 minutes", or "" when it was hardly opened
        public static string Hours(ulong s) { var h = (long)Math.Round(s / 3600.0); return s >= 3600 ? h.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + (h == 1 ? " hour" : " hours") : s >= 120 ? Math.Min(59, Math.Round(s / 60.0)) + " minutes" : ""; }
        // A day in a sentence, the way this PC writes it: "January 31" in the US, "31 January" in the UK.
        public static string Day(DateTime d) { return d.ToString("M", System.Globalization.CultureInfo.CurrentCulture); }
        public static string Played(ulong s) { var h = Hours(s); return h == "" ? "" : h + " played"; }
        static double Idle(Game g) { return g.LastActivity == null ? 0 : (DateTime.Now - g.LastActivity.Value).TotalDays; }
        static bool Busy(Game g) { return g.IsRunning || g.IsLaunching || g.IsInstalling || g.IsUninstalling; }
        static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1); }

        Guid lastGo; DateTime lastGoAt;
        void Go(Game g)
        {
            var now = api.Database.Games.Get(g.Id); if (now == null || Busy(now) || lastGo == g.Id && (DateTime.Now - lastGoAt).TotalSeconds < 3) return;      // a double press starts it once
            lastGo = g.Id; lastGoAt = DateTime.Now; if (now.IsInstalled) api.StartGame(g.Id); else api.InstallGame(g.Id);
        }
        void Details(Game g)
        {
            api.MainView.SwitchToLibraryView();
            // A filter left on in the library would hide the page we were asked for.
            if (!api.MainView.FilteredGames.Any(x => x.Id == g.Id)) api.MainView.ApplyFilterPreset(new FilterPreset { Name = "", Settings = new FilterPresetSettings() });
            api.MainView.SelectGame(g.Id);
            // In the grid with its side panel shut, a selected game shows nothing about itself.
            if (api.MainView.ActiveDesktopView == DesktopView.Grid && PanelShut()) { api.MainView.ActiveDesktopView = DesktopView.Details; api.MainView.SelectGame(g.Id); }
        }
        // Playnite has no official way to ask. If this ever stops working, the view stays as it is.
        bool PanelShut()
        {
            try
            {
                var vm = Application.Current.MainWindow.DataContext; var a = vm.GetType().GetProperty("AppSettings"); var set = a == null ? null : a.GetValue(vm, null); var p = set == null ? null : set.GetType().GetProperty("GridViewSideBarVisible");
                var v = p == null ? null : p.GetValue(set, null); return v is bool && !(bool)v;
            }
            catch (Exception e) { Plugin.Log.Warn("grid panel: " + e.Message); return false; }
        }

        // ---- What goes on the page
        class Plan { public List<Game> All; public Game Top, Pick; public string TopTag, Say, Link; public Action Follow; public string SayKey; public string Note; public List<Tuple<string, List<Game>, Func<Game, string>>> Rows = new List<Tuple<string, List<Game>, Func<Game, string>>>(); }
        Plan Decide()
        {
            var p = new Plan(); var all = p.All = api.Database.Games.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name) && !IsTool(g)).OrderBy(g => g.Name).ToList(); if (all.Count == 0) return p;
            var shut = new Dictionary<Guid, Aura.Closing>(); foreach (var g in all) { var c = Aura.Closed.Find(g); if (c != null) shut[g.Id] = c; }
            var open = all.Where(g => !shut.ContainsKey(g.Id) || !shut[g.Id].Gone).ToList(); var used = new HashSet<Guid>();

            var recent = all.Where(g => g.LastActivity != null).OrderByDescending(g => g.LastActivity).ToList();
            var t = p.Top = recent.FirstOrDefault(g => g.IsInstalled) ?? recent.FirstOrDefault(g => open.Contains(g)) ?? all.FirstOrDefault(g => g.IsInstalled) ?? open.FirstOrDefault() ?? all[0]; used.Add(t.Id);
            p.TopTag = t.IsRunning ? "Playing now" : t.IsLaunching ? "Starting" : t.IsInstalling ? "Installing" : t.LastActivity != null ? "Continue playing" : "Start here";
            p.Pick = PickUp(open, t); if (p.Pick != null) { used.Add(p.Pick.Id); p.Note = FirstLine(p.Pick.Notes); }

            Action<string, IEnumerable<Game>, Func<Game, string>> row = (title, games, sub) => { var l = games.Where(g => !used.Contains(g.Id)).Take(Most).ToList(); foreach (var g in l) used.Add(g.Id); if (l.Count > 0 && p.Rows.Count < 3) p.Rows.Add(Tuple.Create(title, l, sub)); };
            row("Ready to play", all.Where(g => g.IsInstalled).OrderByDescending(g => g.LastActivity ?? DateTime.MinValue).ThenBy(g => g.Name), g => Ready.Note(g) ?? (g.LastActivity == null ? Aura.PlayRecord.None(g) : "Played " + Ago(g.LastActivity.Value)));
            row("Jump back in", open.Where(g => !g.IsInstalled && !shut.ContainsKey(g.Id) && g.Playtime >= 20 * 3600 && Idle(g) >= 90).OrderByDescending(g => g.Playtime), g => Hours(g.Playtime) + ", " + Ago(g.LastActivity.Value));
            // Everything arrives at once on the first import, so "new" means added after that.
            var first = all.Where(g => g.Added != null).Select(g => g.Added.Value).DefaultIfEmpty(DateTime.Now).Min();
            var fresh = open.Where(g => g.Added != null && g.Added.Value > first.AddDays(1) && g.Added.Value > DateTime.Now.AddDays(-14) && g.Playtime == 0 && g.LastActivity == null && !used.Contains(g.Id)).OrderByDescending(g => g.Added).ToList();
            int day = DateTime.Today.DayOfYear + DateTime.Today.Year * 400;        // a fresh mix each day, steady within it
            var untouched = open.Where(g => Aura.PlayRecord.Known(g) && g.Playtime == 0 && g.LastActivity == null && !fresh.Contains(g)).OrderBy(g => new Random(g.Id.GetHashCode() ^ day * 7919).Next());
            row(fresh.Count > 0 ? "New in your library" : "Not played yet", fresh.Concat(untouched), g => fresh.Contains(g) ? "Added " + Ago(g.Added.Value) : g.ReleaseYear != null && g.ReleaseYear > 1970 && g.ReleaseYear <= DateTime.Today.Year ? "From " + g.ReleaseYear : g.Source != null ? g.Source.Name : "");
            Message(p, all, shut); return p;
        }
        // The player's own words from Playnite's Notes field, if they ever wrote any.
        static string FirstLine(string notes)
        {
            foreach (var l in (notes ?? "").Split('\n')) { var t = System.Text.RegularExpressions.Regex.Replace(l, "<[^>]*>", " ").Trim(' ', '\t', '\r', '#', '*', '-', '>', '\u00A0'); if (t != "") return t.Length > 300 ? t.Substring(0, 300) + "\u2026" : t; } return null;
        }
        // One installed game that was put down a while ago. A different one each day, unless the player keeps one or sends one away.
        static Game PickUp(List<Game> open, Game top)
        {
            var kept = open.FirstOrDefault(g => g.Id == Verdicts.Kept && g.IsInstalled); if (kept != null && kept.Id != top.Id) return kept;
            var l = open.Where(g => g.IsInstalled && g.Id != top.Id && g.Playtime >= 2 * 3600 && Idle(g) >= 14 && !Busy(g)).OrderBy(g => g.Id).ToList(); if (l.Count == 0) return null;
            int start = (int)((DateTime.Today - new DateTime(2026, 1, 1)).TotalDays) % l.Count; return Enumerable.Range(0, l.Count).Select(i => l[(Math.Max(0, start) + i) % l.Count]).FirstOrDefault(g => !Verdicts.Snoozed(g.Id));
        }
        // One line at a time. What was tucked away comes first, because it answers "where did my games go?"; left alone, it makes way for a closing game the next day.
        void Message(Plan p, List<Game> all, Dictionary<Guid, Aura.Closing> shut)
        {
            if (owner.TuckedEarlier) { Closing(p, all, shut); if (p.Say == null) Tucked(p); } else { Tucked(p); if (p.Say == null) Closing(p, all, shut); }
        }
        void Closing(Plan p, List<Game> all, Dictionary<Guid, Aura.Closing> shut)
        {
            foreach (var g in all.Where(g => shut.ContainsKey(g.Id) && !shut[g.Id].Gone && g.Playtime >= 3600).OrderBy(g => shut[g.Id].Date))
            {
                int left = (shut[g.Id].Date.Date - DateTime.Today).Days; if (left > 120) continue; var x = g;
                // Dismissed is dismissed, but the last week says it once more.
                var key = "closing " + g.Name + " " + shut[g.Id].Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + (left <= 7 ? " last week" : ""); if (Verdicts.Dismissed(key)) continue;
                p.Say = (left == 0 ? "Last day of " : left == 1 ? "1 day left in " : left + " days left in ") + g.Name + ". You gave it " + Hours(g.Playtime) + "."; p.Link = "See it"; p.Follow = () => Details(x); p.SayKey = key; return;
            }
        }
        const string TuckedKey = "tucked";
        void Tucked(Plan p)
        {
            try
            {
                // Aura Tidy may be missing or older; then there is nothing to say.
                var tidy = api.Addons.Plugins.FirstOrDefault(q => q.Id == new Guid("4b1f7c52-8a0e-4c53-9a7e-2d1c5f7a90be")); var n = tidy == null ? null : tidy.GetType().GetProperty("Tucked"); var see = tidy == null ? null : tidy.GetType().GetMethod("ShowTucked", Type.EmptyTypes);
                if (n == null || see == null || Verdicts.Dismissed(TuckedKey)) return; int count = (int)n.GetValue(tidy, null); if (count <= 0) return;
                p.Say = count == 1 ? "1 closed or test game was tucked away." : count + " closed or test games were tucked away."; p.Link = "See them"; p.SayKey = TuckedKey; p.Follow = () => { Verdicts.Dismiss(TuckedKey); Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => Safe(false)))); see.Invoke(tidy, null); };
            }
            catch (Exception e) { Plugin.Log.Error(e, "tucked away"); }
        }
        static string Greeting() { int h = DateTime.Now.Hour; return h < 5 ? "Up late?" : h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening"; }
        // Everything the page shows, as text. Most library changes alter nothing here, and then nothing is redrawn.
        string Sign(Plan p)
        {
            var b = new StringBuilder(Greeting()).Append(DateTime.Today.Ticks).Append(p.Say).Append(p.TopTag).Append(Verdicts.Kept).Append(p.All.Count(g => g.IsInstalled));
            foreach (var g in p.All) b.Append('\n').Append(g.Id).Append(g.Name).Append(g.IsInstalled).Append(Busy(g)).Append(g.CoverImage).Append(g.Playtime).Append(g.LastActivity == null ? 0 : g.LastActivity.Value.Ticks);
            foreach (var r in p.Rows) { b.Append('\n').Append(r.Item1); foreach (var g in r.Item2) b.Append(g.Id).Append(r.Item3(g)); }
            foreach (var g in new[] { p.Top, p.Pick }) if (g != null) b.Append('\n').Append(g.Id).Append(g.BackgroundImage).Append(Ready.Note(g)); return b.Append(p.Note).Append(p.SayKey).Append(Knight("HomeNews")).ToString();
        }

        // ---- Drawing
        void Build(bool always)
        {
            var p = Decide(); var sign = Sign(p); if (!always && sign == drawn) return; drawn = sign;
            var at = scroll.VerticalOffset; var focus = FocusKey(); page.Children.Clear(); lanes.Clear(); fits.Clear();
            page.Children.Add(Head(p));
            if (p.All.Count == 0) { top = null; if (shown) owner.Banner(null); page.Children.Add(Empty()); Fit(); return; }
            var before = top; top = p.Top; if (shown && (before == null || before.Id != top.Id || before.CoverImage != top.CoverImage || always)) owner.Banner(top);
            said = p.SayKey; if (shown) Seen(); page.Children.Add(Banner(p)); page.Children.Add(Picker(p)); FreeLine(); foreach (var r in p.Rows) Row(r.Item1, r.Item2, r.Item3);
            Fit(); Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => { scroll.ScrollToVerticalOffset(at); if (focus != null) PutFocus(focus); })), DispatcherPriority.Loaded);
        }
        // Free games, from the Playknight add-on. Without it, or with nothing new, there is no line.
        object Knight(string what)
        {
            try { var k = api.Addons.Plugins.FirstOrDefault(q => q.Id == KnightId); if (k == null) return null; var t = k.GetType(); var q2 = t.GetProperty(what); if (q2 != null) return q2.GetValue(k, null); var m = t.GetMethod(what, Type.EmptyTypes); return m == null ? null : m.Invoke(k, null); }
            catch (Exception e) { Plugin.Log.Error(e, "free games line"); return null; }
        }
        static readonly Guid KnightId = new Guid("6e1d9b34-2f58-4c07-a3d6-90b7c4e8f215"); Action knightSays;
        void FreeLine() { var f = Knight("HomeStrip") as FrameworkElement; if (f == null) return; page.Children.Add(f); var keys = f.Tag as List<Control>; if (keys != null) lanes.Add(keys); }
        void HearKnight(bool on)
        {
            try { var k = api.Addons.Plugins.FirstOrDefault(q => q.Id == KnightId); var e = k == null ? null : k.GetType().GetEvent("Changed"); if (e == null) return; if (knightSays == null) knightSays = () => Safe(false); e.RemoveEventHandler(k, knightSays); if (on) e.AddEventHandler(k, knightSays); }
            catch (Exception e) { Plugin.Log.Error(e, "free games line"); }
        }
        string said; void Seen() { if (said == TuckedKey) owner.TuckedSeen(); }
        void Fit()
        {
            // Measured from the window, not the page, so a scrollbar coming or going can't make it flip back and forth.
            double w = Math.Max(480, (ActualWidth > 0 ? ActualWidth : 1874) - 2 * Side - 6), h = ActualHeight > 0 ? ActualHeight : 1267; bool small = w < 1390 || h < 880;
            int cols = Math.Max(3, Math.Min(Most, (int)((w + Gap) / (150 + Gap)))); double card = Math.Floor((w + Gap) / cols - Gap); w = cols * (card + Gap) - Gap; page.Width = w; page.Margin = new Thickness(Side, h < 880 ? 40 : 44, 0, 28); foreach (var f in fits) f(w, card, small);
        }
        static readonly Thickness Slim = new Thickness(9, 3, 9, 4);
        FrameworkElement Head(Plan p)
        {
            var head = new DockPanel { Margin = new Thickness(2, 0, 0, 16), Height = 36 }; var lane = new List<Control>(); lanes.Add(lane);
            var hi = Ui.Text(Greeting(), "TextBrush", 26, true); hi.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(hi);
            var hours = LifeStory.Line(api); var count = Ui.Quiet(null, hours + "  \u203A", "Your gaming life, " + hours, owner.ShowLife); count.SetResourceReference(Control.ForegroundProperty, "TextBrushDarker"); count.FontSize = 14; count.ToolTip = "Your gaming life"; count.Uid = "life"; count.Padding = Slim; count.Margin = new Thickness(7, 5, 0, 0); count.VerticalAlignment = VerticalAlignment.Center;
            if (p.All.Count > 0)
            {
                head.Children.Add(count); lane.Add(count);
                var find = Ui.Quiet("\uE721", "Type to find a game", "Find a game", () => Finder.Open(api, "")); find.SetResourceReference(Control.ForegroundProperty, "TextBrushDarker"); find.Padding = Slim; find.Margin = new Thickness(0, 5, 0, 0); find.VerticalAlignment = VerticalAlignment.Center; find.HorizontalAlignment = HorizontalAlignment.Left; find.Uid = "find"; head.Children.Add(find); lane.Add(find);
            }
            if (p.Say != null)
            {
                var line = new DockPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 4, 0, 0) }; var key = p.SayKey;
                var x = Ui.Quiet("\uE711", null, "Hide this message", () => { Verdicts.Dismiss(key); Safe(true); }); x.Uid = "say.x"; x.Padding = Slim; DockPanel.SetDock(x, Dock.Right); line.Children.Add(x);
                var see = Ui.Quiet(null, p.Link, p.Link, p.Follow); see.SetResourceReference(Control.ForegroundProperty, "GlyphBrush"); see.Uid = "say.see"; see.Padding = Slim; DockPanel.SetDock(see, Dock.Right); line.Children.Add(see);
                var say = Ui.Text(p.Say, "TextBrush", 14, false); say.VerticalAlignment = VerticalAlignment.Center; say.Margin = new Thickness(0, 0, 4, 1); say.ToolTip = p.Say; line.Children.Add(say); head.Children.Add(line); lane.Add(see); lane.Add(x);
            }
            return head;
        }
        FrameworkElement Empty()
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var i = new TextBlock { Text = "\uE7FC", FontFamily = Ui.Icons, FontSize = 44, HorizontalAlignment = HorizontalAlignment.Center }; i.SetResourceReference(TextBlock.ForegroundProperty, "GlyphBrush"); s.Children.Add(i);
            var a = Ui.Text("No games here yet", "TextBrush", 22, true); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 14, 0, 4); s.Children.Add(a);
            var b = Ui.Text("Your games will show up here after Playnite updates your library.", "TextBrushDarker", 15, false); b.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(b);
            return new Border { Height = 300, CornerRadius = new CornerRadius(20), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Child = s };
        }

        // The game you are playing, and next to it one you put down.
        Guid away; bool awayKept;      // the game "Not this one" just sent away
        FrameworkElement Banner(Plan p)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 20) }; var lane = new List<Control>(); lanes.Add(lane);
            var main = Panel(p.Top, p.TopTag, MainFacts(p.Top), true, MainButtons(p.Top), null, null); row.Children.Add(main); FrameworkElement side = null;
            var sent = p.All.FirstOrDefault(g => g.Id == away && away != Guid.Empty && Verdicts.Snoozed(g.Id)); FrameworkElement label = null; Button undo = null;
            if (sent != null)
            {
                // Said once, in the small label of the card itself; the next time Home opens it is gone.
                undo = Ui.Quiet(null, "Undo", "Undo, show " + sent.Name + " here again", () => { Verdicts.Unsnooze(sent.Id); if (awayKept) Verdicts.Kept = sent.Id; away = Guid.Empty; Safe(true); }); undo.Uid = "pick.undo"; undo.Padding = new Thickness(8, 2, 8, 3); undo.Margin = new Thickness(4, -4, 0, -4); undo.SetResourceReference(Control.ForegroundProperty, "GlyphBrush");
                var line = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left }; DockPanel.SetDock(undo, Dock.Right); line.Children.Add(undo); var say = Ui.Text(sent.Name + " is away for 30 days.", "TextBrush", 13.5, true); say.VerticalAlignment = VerticalAlignment.Center; say.ToolTip = say.Text; line.Children.Add(say); label = line;
            }
            if (p.Pick != null || sent != null) { row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) }); }
            if (p.Pick != null)
            {
                bool kept = Verdicts.Kept == p.Pick.Id; var facts = Sum(Hours(p.Pick.Playtime) == "" ? "" : Hours(p.Pick.Playtime) + " in, " + (p.Pick.LastActivity == null ? "" : Ago(p.Pick.LastActivity.Value)), Ready.Note(p.Pick));
                side = Panel(p.Pick, kept ? "Kept here" : "Pick back up", facts, false, SideButtons(p.Pick, kept), label, p.Note); if (undo != null) ((List<Control>)side.Tag).Insert(0, undo);
            }
            else if (sent != null)
            {
                // That was the last one: keep the card, so Undo has a place.
                var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 0, 24, 0) }; label.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(label); var none = Ui.Text("Nothing else to pick back up right now", "TextBrushDarker", 14, false); none.HorizontalAlignment = HorizontalAlignment.Center; none.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(none);
                side = new Border { CornerRadius = new CornerRadius(20), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Child = s, Tag = new List<Control> { undo } };
            }
            if (side != null) { side.Margin = new Thickness(20, 0, 0, 0); Grid.SetColumn(side, 1); row.Children.Add(side); }
            foreach (var b in new[] { main, side }) if (b != null) lane.AddRange((List<Control>)b.Tag);
            fits.Add((w, c, small) => row.Height = small ? 240 : w > 2100 ? 330 : 300); return row;
        }
        static string Sum(params string[] bits) { return string.Join("   \u00B7   ", bits.Where(x => !string.IsNullOrEmpty(x))); }
        static string MainFacts(Game g) { return Sum(g.IsRunning ? "Have fun" : g.LastActivity == null ? Aura.PlayRecord.None(g) : "Last played " + Ago(g.LastActivity.Value), Hours(g.Playtime), Ready.Note(g)); }
        List<Button> MainButtons(Game g)
        {
            var l = new List<Button>(); if (!Busy(g)) { var play = Start(g, true, 16.5, new Thickness(44, 12, 44, 13)); play.Uid = "top.play"; l.Add(play); }
            var d = Ui.Pill("Details", false, 15.5, new Thickness(22, 12, 22, 13), () => Details(g)); d.Uid = "top.details"; l.Add(d); return l;
        }
        List<Button> SideButtons(Game g, bool kept)
        {
            var l = new List<Button>(); if (!Busy(g)) { var play = Start(g, false, 14.5, new Thickness(24, 8, 24, 9)); play.Uid = "pick.play"; l.Add(play); }
            var no = Ui.Quiet(null, "Not this one", "Not this one", () => { awayKept = Verdicts.Kept == g.Id; away = g.Id; Verdicts.Snooze(g.Id); Safe(true); }); no.ToolTip = "Show another game. This one stays away for 30 days."; no.Uid = "pick.no"; l.Add(no);
            var keep = Ui.Quiet(kept ? "\uE77A" : "\uE718", kept ? "Unpin" : "Keep", kept ? "Stop keeping this here" : "Keep this here", () => { Verdicts.Kept = kept ? Guid.Empty : g.Id; away = Guid.Empty; Safe(true); }); keep.ToolTip = kept ? "Go back to a different game each day" : "Keep this game here until you unpin it"; keep.Uid = "pick.keep"; l.Add(keep); return l;
        }
        // Play and Install answer to click and Enter, never to Space: someone typing "apex " must not start a game.
        const string Starts = "starts a game";
        Button Start(Game g, bool primary, double size, Thickness pad) { var w = g.IsInstalled ? "Play" : "Install"; var b = Ui.Pill(w, primary, size, pad, () => Go(g)); AutomationProperties.SetName(b, w + " " + g.Name); b.Tag = Starts; return b; }

        FrameworkElement Panel(Game g, string tag, string facts, bool main, List<Button> buttons, FrameworkElement label, string note)
        {
            var root = new Grid(); root.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = Ui.Tile }); var clip = new Grid(); clip.SizeChanged += (s, e) => clip.Clip = new RectangleGeometry(new Rect(0, 0, clip.ActualWidth, clip.ActualHeight), 20, 20);
            var bg = FileOf(g.BackgroundImage); var cover = FileOf(g.CoverImage); var art = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
            clip.Children.Add(art);
            // No background, a broken one or a flat one: the cover, blurred. No cover either: the page's own colour.
            Action soften = () =>
            {
                art.Effect = new BlurEffect { Radius = 60 }; art.Margin = new Thickness(-70); Ui.Load(art, cover, 160);
                var tint = new Border { Opacity = cover == null ? 0.7 : 0.35 }; if (cover != null) tint.Background = Brushes.Black; else tint.SetResourceReference(Border.BackgroundProperty, "HoverBrush"); clip.Children.Insert(1, tint);
            };
            if (bg == null || Ui.IsPlain(bg)) soften(); else Ui.Load(art, bg, main ? 1600 : 1100, soften, true);
            if (main) { clip.Children.Add(new Border { Background = Fade(new Point(0, 0), new Point(1, 0), 0xF2, 0.0, g.Name.Length > 26 ? 1.1 : 0.8) }); clip.Children.Add(new Border { Background = Fade(new Point(0, 1), new Point(0, 0), 0xA0, 0.0, 0.6) }); }
            else { clip.Children.Add(new Border { Background = Ui.Rgba(0x40, 0x0B, 0x0F, 0x17) }); clip.Children.Add(new Border { Background = Fade(new Point(0, 1), new Point(0, 0), 0xF5, 0.12, 0.95) }); }
            root.Children.Add(clip); root.Children.Add(new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), BorderBrush = Ui.Edge, IsHitTestVisible = false });

            var row = new DockPanel(); root.Children.Add(row); Grid c = null;
            if (main && cover != null) { c = Picture(cover, 14, 360, null); c.VerticalAlignment = VerticalAlignment.Center; c.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 5, Opacity = 0.5 }; row.Children.Add(c); }
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; row.Children.Add(info);
            var t = Ui.Text(tag, main ? "GlyphBrush" : "TextBrush", 13.5, true); info.Children.Add(label ?? t);
            var name = Ui.Text(g.Name, "TextBrush", 30, true); name.TextWrapping = TextWrapping.Wrap; name.ToolTip = g.Name; info.Children.Add(name); info.Children.Add(Ui.Text(facts, "TextBrush", main ? 15 : 14, false)); if (note != null) { var own = Ui.Text(note, "TextBrush", 13.5, false); own.FontStyle = FontStyles.Italic; own.Margin = new Thickness(0, 5, 0, 0); own.ToolTip = note; info.Children.Add(own); }
            var act = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var b in buttons) { b.Margin = new Thickness(0, 0, main ? 12 : 6, 0); b.VerticalAlignment = VerticalAlignment.Center; act.Children.Add(b); } info.Children.Add(act); root.Tag = buttons.Cast<Control>().ToList();
            fits.Add((w, cw, small) =>
            {
                double pad = small ? 24 : 30, high = (small ? 240 : w > 2100 ? 330 : 300) - 2 * pad, size = main ? small ? 32 : 40 : small ? 23 : 28; if (g.Name.Length > (main ? 26 : 22)) size *= 0.76;
                row.Margin = new Thickness(pad, pad, pad, main ? pad : pad - 6); if (c != null) { c.Height = high; c.Width = Math.Round(high * 0.72); c.Margin = new Thickness(0, 0, pad, 0); info.VerticalAlignment = VerticalAlignment.Center; }
                name.FontSize = size; name.LineHeight = Math.Round(size * 1.18); name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; name.MaxHeight = name.LineHeight * 2; name.Margin = new Thickness(0, small ? 2 : 5, 0, small ? 3 : 6); act.Margin = new Thickness(-2, small ? 13 : 20, 0, 0);
            });
            return root;
        }
        public static Brush Fade(Point a, Point b, byte alpha, double from, double to)
        {
            var x = new LinearGradientBrush { StartPoint = a, EndPoint = b }; x.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, 0x0B, 0x0F, 0x17), from)); x.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0x0B, 0x0F, 0x17), to)); x.Freeze(); return x;
        }
        public static Grid Art(string path, double w, double h, double r) { var g = Picture(path, r, (int)(w * 2), null); g.Width = w; g.Height = h; return g; }
        // A rounded picture that takes whatever size it is given.
        public static Grid Picture(string path, double r, int pixels, Action failed)
        {
            var g = new Grid(); g.Children.Add(new Border { CornerRadius = new CornerRadius(r), Background = Ui.Tile }); if (path == null) return g;
            var i = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
            var c = new Grid(); c.SizeChanged += (s, e) => c.Clip = new RectangleGeometry(new Rect(0, 0, c.ActualWidth, c.ActualHeight), r, r); c.Children.Add(i); g.Children.Add(c); Ui.Load(i, path, pixels, failed); return g;
        }

        void Row(string title, List<Game> games, Func<Game, string> sub)
        {
            var lane = new List<Control>(); var strip = new StackPanel { Orientation = Orientation.Horizontal }; KeyboardNavigation.SetTabNavigation(strip, KeyboardNavigationMode.Once); foreach (var g in games) { var c = Card(g, sub(g)); lane.Add(c); strip.Children.Add(c); } lanes.Add(lane);
            var sv = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = strip, Focusable = false, Margin = new Thickness(-Gap / 2, 0, -Gap / 2, 14) };
            // The wheel moves the page; Shift+wheel moves the row.
            sv.PreviewMouseWheel += (s, e) => { e.Handled = true; if (Keyboard.Modifiers == ModifierKeys.Shift) sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta); else scroll.ScrollToVerticalOffset(scroll.VerticalOffset - e.Delta); };
            var head = new DockPanel { Margin = new Thickness(2, 0, 0, 2), LastChildFill = false, Height = 28 }; var name = Ui.Text(title, "TextBrush", 19, true); name.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(name);
            var right = Arrow("\uE76C", "Scroll " + title + " right", sv, 1); var left = Arrow("\uE76B", "Scroll " + title + " left", sv, -1); DockPanel.SetDock(right, Dock.Right); DockPanel.SetDock(left, Dock.Right); head.Children.Add(right); head.Children.Add(left);
            sv.ScrollChanged += (s, e) => { left.Opacity = sv.HorizontalOffset > 1 ? 1 : 0.3; right.Opacity = sv.HorizontalOffset < sv.ScrollableWidth - 1 ? 1 : 0.3; left.Visibility = right.Visibility = sv.ScrollableWidth > 1 ? Visibility.Visible : Visibility.Hidden; };
            page.Children.Add(head); page.Children.Add(sv);
        }
        static readonly DependencyProperty SlideProperty = DependencyProperty.RegisterAttached("Slide", typeof(double), typeof(HomeView), new PropertyMetadata(0.0, (d, e) => ((ScrollViewer)d).ScrollToHorizontalOffset((double)e.NewValue)));
        static Button Arrow(string glyph, string name, ScrollViewer sv, int dir)
        {
            var b = Ui.Pill(glyph, false, 11, new Thickness(8, 6, 8, 6), () =>
            {
                double from = sv.HorizontalOffset, to = Math.Max(0, Math.Min(sv.ScrollableWidth, from + dir * sv.ViewportWidth));
                sv.BeginAnimation(SlideProperty, new DoubleAnimation(from, to, Ui.Ms(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            });
            b.FontFamily = Ui.Icons; b.Margin = new Thickness(6, 0, 0, 0); b.IsTabStop = false; AutomationProperties.SetName(b, name); return b;        // the arrow keys already walk the row
        }
        static readonly ControlTemplate bare = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };

        // ---- What should I play? Choices last until Playnite closes. Late at night it starts on the short ones.
        static int time = DateTime.Now.Hour >= 23 || DateTime.Now.Hour < 5 ? 0 : 1; static string mood = "Surprise me"; static List<Guid> picks = new List<Guid>(); static bool asked; static readonly HashSet<Guid> seen = new HashSet<Guid>(); static readonly Random dice = new Random();
        static Guid turned, stand; static int slot;      // the pick just turned down, the one standing in for it, and where
        FrameworkElement Picker(Plan p)
        {
            var all = p.All; var off = new HashSet<Guid>(); if (p.Pick != null) off.Add(p.Pick.Id); if (!p.Top.IsInstalled || p.Top.LastActivity == null) off.Add(p.Top.Id);      // Choose leaves out the banner game itself
            Func<List<Guid>> choose = () => Picks.Choose(all.Where(g => { var c = Aura.Closed.Find(g); return !off.Contains(g.Id) && !Verdicts.NotForMe(g.Id) && (c == null || !c.Gone); }).ToList(), time, mood, seen, dice);
            // One new game in a slot, the other two stay. If nothing else fits, the slot closes.
            Func<int, Guid> refill = i => { foreach (var id in picks) seen.Add(id); var n = choose().FirstOrDefault(id => !picks.Contains(id)); if (n == Guid.Empty) picks.RemoveAt(i); else { picks[i] = n; seen.Add(n); } return n; };
            if (asked) for (int i = picks.Count - 1; i >= 0; i--) if (picks[i] == p.Top.Id || off.Contains(picks[i])) refill(i);
            var body = new StackPanel(); var box = new Border { CornerRadius = new CornerRadius(18), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Padding = new Thickness(22, 11, 12, 11), Margin = new Thickness(0, 0, 0, 22), Child = body };
            var results = new UniformGrid { Rows = 1, Columns = 3, Margin = new Thickness(-16, 13, -6, 1) }; var nothing = Ui.Text("Nothing fits that right now. Try another choice.", "TextBrushDarker", 14.5, false); nothing.Margin = new Thickness(0, 10, 0, 6);
            var lane = new List<Control>(); var found = new List<Control>(); lanes.Add(lane); lanes.Add(found); Button pick = null, close = null, back = null, undo = null; TextBlock sent = null; DockPanel last = null; var past = new List<Control>(); lanes.Add(past);
            Action<string> put = key => Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => PutFocus(key))), DispatcherPriority.Loaded);
            Action show = null; Action<Game> down = g =>
            {
                bool keys = FocusKey() == "found.no" + g.Id; Verdicts.SetNotForMe(g.Id, true); turned = g.Id; slot = picks.IndexOf(g.Id); stand = slot < 0 ? Guid.Empty : refill(slot); show(); if (keys) put("ask.undo");
            };
            show = () =>
            {
                var focus = FocusKey(); results.Children.Clear(); found.Clear(); var g = picks.Select(i => all.FirstOrDefault(x => x.Id == i)).Where(x => x != null).ToList(); foreach (var x in g) results.Children.Add(PickCard(x, found, down));
                results.Visibility = g.Count > 0 ? Visibility.Visible : Visibility.Collapsed; nothing.Visibility = asked && g.Count == 0 ? Visibility.Visible : Visibility.Collapsed; close.Visibility = asked ? Visibility.Visible : Visibility.Collapsed;
                var t0 = turned == Guid.Empty ? null : all.FirstOrDefault(x => x.Id == turned && Verdicts.NotForMe(x.Id)); if (t0 != null) { sent.Text = t0.Name + " won't be suggested again."; AutomationProperties.SetName(undo, "Undo, suggest " + t0.Name + " again"); } last.Visibility = asked && t0 != null ? Visibility.Visible : Visibility.Collapsed;
                int no = asked && t0 == null ? Verdicts.AllNotForMe().Count : 0; back.Content = no == 1 ? "Bring back the game you turned down" : "Bring back the " + no + " games you turned down"; back.Visibility = no > 0 ? Visibility.Visible : Visibility.Collapsed; pick.Content = g.Count > 0 ? "Three more" : "Pick for me"; AutomationProperties.SetName(pick, (string)pick.Content);
                if (focus != null) Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => PutFocus(focus))), DispatcherPriority.Loaded);
            };
            Action roll = () =>
            {
                asked = true; turned = Guid.Empty; picks = choose(); foreach (var i in picks) seen.Add(i); show();
                results.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ui.Ms(220)));
            };
            Action changed = () => { seen.Clear(); if (asked) roll(); };           // open picks follow the choice at once
            pick = Ui.Pill("Pick for me", false, 15, new Thickness(24, 8, 24, 9), roll); pick.Uid = "ask"; pick.MinWidth = 128;
            close = Ui.Quiet("\uE711", null, "Close the picks", () => { asked = false; turned = Guid.Empty; picks.Clear(); seen.Clear(); show(); }); close.Uid = "ask.x"; close.Margin = new Thickness(6, 0, 0, 0);
            back = Ui.Quiet(null, "", "Bring back games you turned down", () => { foreach (var id in Verdicts.AllNotForMe()) Verdicts.SetNotForMe(id, false); show(); }); back.SetResourceReference(Control.ForegroundProperty, "TextBrushDarker"); back.FontSize = 13; back.Padding = Slim; back.HorizontalAlignment = HorizontalAlignment.Left; back.Margin = new Thickness(-9, 8, 0, 0); back.Uid = "ask.back"; past.Add(back);
            sent = Ui.Text("", "TextBrushDarker", 13, false); sent.VerticalAlignment = VerticalAlignment.Center; undo = Ui.Quiet(null, "Undo", "Undo", () =>
            {
                Verdicts.SetNotForMe(turned, false); int at = stand == Guid.Empty ? -1 : picks.IndexOf(stand); if (!off.Contains(turned) && !picks.Contains(turned)) { if (at >= 0) picks[at] = turned; else if (picks.Count < 3) picks.Insert(Math.Min(Math.Max(0, slot), picks.Count), turned); }
                var back0 = "found.no" + turned; bool keys = FocusKey() == "ask.undo"; turned = Guid.Empty; show(); if (keys) put(back0);
            });
            undo.SetResourceReference(Control.ForegroundProperty, "GlyphBrush"); undo.FontSize = 13; undo.Padding = Slim; undo.Margin = new Thickness(4, 0, 0, 0); undo.Uid = "ask.undo"; past.Add(undo); last = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 8, 0, 0) }; DockPanel.SetDock(undo, Dock.Right); last.Children.Add(undo); last.Children.Add(sent);
            var end = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; end.Children.Add(pick); end.Children.Add(close); DockPanel.SetDock(end, Dock.Right);
            var head = new DockPanel(); head.Children.Add(end); var title = Ui.Text("What should I play?", "TextBrush", 19, true); title.VerticalAlignment = VerticalAlignment.Center; title.Margin = new Thickness(0, 0, 22, 1); head.Children.Add(title);
            var names = Picks.Moods.Select(m => m.Name).ToArray(); var choices = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(choices);
            choices.Children.Add(Group("I have", "AuraTime", Picks.Times, time, i => { time = i; changed(); }, lane, 20)); choices.Children.Add(Group("I want", "AuraMood", names, Math.Max(0, Array.IndexOf(names, mood)), i => { mood = names[i]; changed(); }, lane, 0));
            lane.Add(pick); lane.Add(close); body.Children.Add(head); body.Children.Add(nothing); body.Children.Add(results); body.Children.Add(back); body.Children.Add(last); show(); return box;
        }
        static WrapPanel Group(string label, string group, string[] names, int on, Action<int> set, List<Control> lane, double after)
        {
            var w = new WrapPanel { Margin = new Thickness(0, 0, after, 0) }; KeyboardNavigation.SetTabNavigation(w, KeyboardNavigationMode.Once);
            for (int i = 0; i < names.Length; i++) { var r = Chip(label, group, names, i, on, set); r.Uid = group + i; if (lane != null) lane.Add(r); w.Children.Add(r); } return w;
        }
        static RadioButton Chip(string label, string group, string[] names, int n, int on, Action<int> set)
        {
            var r = new RadioButton { Content = names[n], GroupName = group, IsChecked = n == on, Template = chip, Cursor = Cursors.Hand, FocusVisualStyle = null, FontSize = 14, Margin = new Thickness(0, 2, 8, 2), Foreground = Brushes.White }; r.SetResourceReference(Control.FontFamilyProperty, "FontFamily"); KeyboardNavigation.SetAcceptsReturn(r, true);
            AutomationProperties.SetName(r, label + " " + names[n]); r.Checked += (s, e) => Ui.Try(() => set(n)); return r;
        }
        public static FrameworkElement Chips(string label, string group, string[] names, int on, Action<int> set)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) }; var l = Ui.Text(label, "TextBrushDarker", 14, false); l.Width = 62; l.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(l); row.Children.Add(Group(label, group, names, on, set, null, 0)); return row;
        }
        static readonly ControlTemplate chip = ChipShell();
        static ControlTemplate ChipShell()
        {
            var b = new FrameworkElementFactory(typeof(Border), "B"); b.SetValue(Border.BackgroundProperty, Ui.GlassDeep); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(17)); b.SetValue(Border.PaddingProperty, new Thickness(15, 6, 15, 7)); b.SetValue(Border.BorderThicknessProperty, new Thickness(1.5)); b.SetValue(Border.BorderBrushProperty, Ui.Edge);
            b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); var t = new ControlTemplate(typeof(RadioButton)) { VisualTree = b };
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BorderBrushProperty, Ui.Rgba(0x88, 0xA0, 0xC8, 0xFF), "B")); t.Triggers.Add(h);
            var c = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true }; c.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("HoverBrush"), "B")); c.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("GlyphBrush"), "B")); t.Triggers.Add(c);
            var f = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.White, "B")); t.Triggers.Add(f); return t;
        }
        static Border Plate(UIElement child) { return new Border { CornerRadius = new CornerRadius(15), Background = Ui.Rgba(0x59, 0x0B, 0x0F, 0x17), Padding = new Thickness(12), Margin = new Thickness(8, 0, 8, 0), MinHeight = 152, Child = child }; }
        FrameworkElement PickCard(Game g, List<Control> lane, Action<Game> down)
        {
            var d = new DockPanel(); var art = Art(FileOf(g.CoverImage), 96, 128, 11); var ring = new Border { CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, IsHitTestVisible = false }; art.Children.Add(ring);
            var page = new Button { Template = bare, Content = art, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = "Open its page", Uid = "found.page" + g.Id }; AutomationProperties.SetName(page, "Details for " + g.Name); page.Click += (s, e) => { e.Handled = true; Ui.Try(() => Details(g)); };
            Action look = () => { if (page.IsKeyboardFocused) ring.BorderBrush = Brushes.White; else if (page.IsMouseOver) Ui.Accent(ring, Border.BorderBrushProperty); else ring.BorderBrush = Brushes.Transparent; }; page.MouseEnter += (s, e) => look(); page.MouseLeave += (s, e) => look(); page.IsKeyboardFocusedChanged += (s, e) => look(); d.Children.Add(page); lane.Add(page);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var n = Ui.Text(g.Name, "TextBrush", 17, true); n.TextWrapping = TextWrapping.Wrap; n.MaxHeight = 46; n.ToolTip = g.Name; t.Children.Add(n);
            var why = Ui.Text(Picks.Why(g, time, mood), "TextBrushDarker", 13.5, false); why.TextWrapping = TextWrapping.Wrap; why.MaxHeight = 57; why.ToolTip = why.Text; why.Margin = new Thickness(0, 4, 0, 10); t.Children.Add(why);
            var b = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-2, 0, 0, 0) }; if (!Busy(g)) { var go = Start(g, g.IsInstalled, 13.5, new Thickness(18, 5, 18, 6)); AutomationProperties.SetName(go, (g.IsInstalled ? "Play " : "Install ") + g.Name + ", suggestion"); if (!g.IsInstalled) go.Background = Ui.Raised; go.Uid = "found.go" + g.Id; go.Margin = new Thickness(0, 0, 4, 0); b.Children.Add(go); lane.Add(go); }
            var no = Ui.Quiet(null, "Not for me", "Not for me, " + g.Name, () => down(g)); no.FontSize = 13.5; no.Padding = new Thickness(9, 5, 9, 6); no.Uid = "found.no" + g.Id; no.ToolTip = "Never suggest this game again"; b.Children.Add(no); t.Children.Add(b); d.Children.Add(t); lane.Add(no); return Plate(d);
        }
        Button Card(Game g, string about)
        {
            var path = FileOf(g.CoverImage); Grid pic = null; Action label = () => { var n = Ui.Text(g.Name, "TextBrush", 15, true); n.TextWrapping = TextWrapping.Wrap; n.TextAlignment = TextAlignment.Center; n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(12, 30, 12, 46); pic.Children.Insert(1, n); };
            pic = Picture(path, 13, 340, label); pic.RenderTransformOrigin = new Point(0.5, 0.5); var sc = new ScaleTransform(1, 1); pic.RenderTransform = sc; if (path == null) label();
            var shade = new Border { CornerRadius = new CornerRadius(13), Background = Fade(new Point(0, 1), new Point(0, 0), 0xE6, 0.15, 0.7), Opacity = 0 }; pic.Children.Add(shade);
            var go = Start(g, true, 13.5, new Thickness(0, 6, 0, 7)); go.Uid = "go" + g.Id; go.VerticalAlignment = VerticalAlignment.Bottom; go.Margin = new Thickness(11); go.Opacity = 0; pic.Children.Add(go); if (Busy(g)) go.Visibility = Visibility.Collapsed;
            if (g.IsInstalled) pic.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Ui.Dot, BorderBrush = Ui.Rgba(0xCC, 0x0B, 0x0F, 0x17), BorderThickness = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10), IsHitTestVisible = false });
            var ring = new Border { CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(1), BorderBrush = Ui.Edge, IsHitTestVisible = false }; pic.Children.Add(ring);
            var name = Ui.Text(g.Name, "TextBrush", 13.5, false); name.Margin = new Thickness(2, 9, 2, 0); var sub = Ui.Text(about, "TextBrushDarker", 12.5, false); sub.Margin = new Thickness(2, 1, 2, 0);
            var col = new StackPanel { Background = Brushes.Transparent }; col.Children.Add(pic); col.Children.Add(name); col.Children.Add(sub); fits.Add((w, c, small) => { col.Width = c; pic.Height = Math.Round(c * 4 / 3); });
            var b = new Button { Template = bare, Content = col, Margin = new Thickness(Gap / 2, 10, Gap / 2, 8), Cursor = Cursors.Hand, FocusVisualStyle = null, ToolTip = g.Name, Uid = "card" + g.Id }; AutomationProperties.SetName(b, g.Name + ", details"); b.Click += (s, e) => { e.Handled = true; Ui.Try(() => Details(g)); };
            Action look = () => { bool on = b.IsMouseOver || b.IsKeyboardFocusWithin; To(sc, ScaleTransform.ScaleXProperty, on ? 1.045 : 1); To(sc, ScaleTransform.ScaleYProperty, on ? 1.045 : 1); To(shade, UIElement.OpacityProperty, on ? 1 : 0); To(go, UIElement.OpacityProperty, on ? 1 : 0); go.IsHitTestVisible = on; if (b.IsKeyboardFocused) ring.BorderBrush = Brushes.White; else if (on) Ui.Accent(ring, Border.BorderBrushProperty); else ring.BorderBrush = Ui.Edge; ring.BorderThickness = new Thickness(on ? 2 : 1); };
            go.IsHitTestVisible = false; b.MouseEnter += (s, e) => look(); b.MouseLeave += (s, e) => look(); b.IsKeyboardFocusWithinChanged += (s, e) => look(); b.IsKeyboardFocusedChanged += (s, e) => look(); return b;
        }
        static void To(IAnimatable x, DependencyProperty p, double v) { x.BeginAnimation(p, new DoubleAnimation(v, Ui.Ms(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }

        // ---- Keyboard
        static bool greeted;
        // Opening Playnite and pressing Enter plays. Only the first time: after that Home never takes the focus by itself.
        void FirstFocus() { if (greeted) return; greeted = true; Dispatcher.BeginInvoke(new Action(() => Ui.Try(() => { if (shown) PutFocus(top != null && top.IsInstalled && !Busy(top) ? "top.play" : "top.details"); })), DispatcherPriority.Input); }
        Control Focused() { return (Keyboard.FocusedElement ?? (win == null ? null : FocusManager.GetFocusedElement(win))) as Control; }
        string FocusKey() { var c = Focused(); return c == null || !IsAncestorOf(c) ? null : c == this ? "" : c.Uid; }
        void PutFocus(string key)
        {
            if (key == null) return; Control to = lanes.SelectMany(l => l).FirstOrDefault(c => c.Uid == key && c.IsVisible); if (to == null && key.StartsWith("go")) to = lanes.SelectMany(l => l).FirstOrDefault(c => c.Uid == "card" + key.Substring(2)); if (to == null && key.StartsWith("pick.")) { var near = key == "pick.undo" ? "pick.no" : "pick.undo"; to = lanes.SelectMany(l => l).FirstOrDefault(c => c.Uid == near && c.IsVisible); } if (to == null) to = this;
            if (win == null || win.IsActive) to.Focus(); else FocusManager.SetFocusedElement(win, to);        // in the background: only remember it, never pull the keyboard over
        }
        void Keys(object s, KeyEventArgs e) { Ui.Try(() => Keys(e)); }
        void Keys(KeyEventArgs e)
        {
            var on = Focused(); if (!IsVisible) return; if (on == null || on == win) on = this; if (on != this && !IsAncestorOf(on)) return; bool starts = Starts.Equals(on.Tag);
            if (e.Key == Key.Space && starts || e.Key == Key.Enter && e.IsRepeat) { e.Handled = true; return; }
            var li = lanes.FindIndex(l => l.Any(c => c == on || c.IsAncestorOf(on))); var lane = li < 0 ? null : lanes[li]; var me = lane == null ? null : lane.First(c => c == on || c.IsAncestorOf(on));
            if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None && on == me && on.Uid.StartsWith("card")) { var go = Inside(on); if (go != null && go.IsVisible) { e.Handled = true; go.Focus(); } return; }      // from a card, Tab reaches its Play button, then leaves the row
            if (Keyboard.Modifiers != ModifierKeys.None) return; int across = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0, down = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0; if (across == 0 && down == 0) return; e.Handled = true;
            if (lane == null) { Move(lanes.SelectMany(l => l).FirstOrDefault(c => c.Uid == "top.play") ?? lanes.SelectMany(l => l).FirstOrDefault(c => c.IsVisible)); return; }
            if (across != 0) { var seen = lane.Where(c => c.IsVisible).ToList(); int i = seen.IndexOf(me) + across; if (i >= 0 && i < seen.Count) Move(seen[i]); return; }
            for (int i = li + down; i >= 0 && i < lanes.Count; i += down)
            {
                var next = lanes[i].Where(c => c.IsVisible).ToList(); if (next.Count == 0) continue; double x = Middle(me); Move(next.OrderBy(c => { var m = Middle(c); return Math.Abs(m - x) + (m < 0 || m > page.Width ? 1e5 : 0); }).First()); return;
            }
        }
        double Middle(FrameworkElement c) { return c.TransformToAncestor(page).Transform(new Point(c.ActualWidth / 2, 0)).X; }
        static Control Inside(DependencyObject n) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(n); i++) { var c = VisualTreeHelper.GetChild(n, i); var b = c as Button ?? Inside(c); if (b != null) return b; } return null; }
        void Move(Control to)
        {
            if (to == null) return; to.Focus(); if (lanes.IndexOf(lanes.First(l => l.Contains(to))) < 3) scroll.ScrollToTop(); else to.BringIntoView(new Rect(-Gap / 2, -48, to.ActualWidth + Gap, to.ActualHeight + 72));
        }
        // Any letter or number typed on Home starts a search with it.
        void Typed(object s, TextCompositionEventArgs e)
        {
            try { if (!shown || !IsVisible || string.IsNullOrEmpty(e.Text) || !char.IsLetterOrDigit(e.Text[0]) || Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is PasswordBox) return; e.Handled = true; Finder.Open(api, e.Text); }
            catch (Exception x) { Plugin.Log.Error(x, "type to find"); }
        }
    }
}
