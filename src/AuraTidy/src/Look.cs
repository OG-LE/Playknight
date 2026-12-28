// Aura Tidy: the facts line on a game's page, and the list of closed games, tests and tools.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Playnite.SDK;
using Playnite.SDK.Controls;
using Playnite.SDK.Models;

namespace AuraTidy
{
    static class Ui
    {
        public static readonly ControlTemplate Plain = MakePlain();
        public static readonly Style Focus = MakeFocus();
        static ControlTemplate MakePlain() { var t = new ControlTemplate(typeof(ToggleButton)); t.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)); return t; }
        static Style MakeFocus()
        {
            var r = new FrameworkElementFactory(typeof(Rectangle)); r.SetResourceReference(Shape.StrokeProperty, "GlyphBrush"); r.SetValue(Shape.StrokeThicknessProperty, 2.0); r.SetValue(Rectangle.RadiusXProperty, 8.0); r.SetValue(Rectangle.RadiusYProperty, 8.0); r.SetValue(FrameworkElement.MarginProperty, new Thickness(-6, -5, -6, -5));
            var s = new Style(typeof(Control)); s.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = r })); return s;
        }
        public static TextBlock Text(string s, string brush, string size, bool bold)
        {
            var t = new TextBlock { Text = s, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush); t.SetResourceReference(TextBlock.FontSizeProperty, size); t.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily");
            if (bold) t.FontWeight = FontWeights.SemiBold; return t;
        }
        public static BitmapSource Picture(string path, int width)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = width;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b.StreamSource = f; b.EndInit(); } b.Freeze(); return b;
            }
            catch { return null; }
        }
    }

    public static class Facts
    {
        const string Dot = " \u00B7 ";
        // Same wording as Aura Home.
        public static string Ago(DateTime d)
        {
            if (d.Kind == DateTimeKind.Utc) d = d.ToLocalTime(); var days = (DateTime.Today - d.Date).Days; if (days <= 0) return "today"; if (days == 1) return "yesterday"; if (days < 14) return days + " days ago";
            if (days < 60) return days / 7 + " weeks ago"; if (days < 730) return days / 30 + " months ago"; return days / 365 + " years ago";
        }
        public static string Played(ulong s)
        {
            if (s < 60) return ""; var m = s / 60; if (m < 60) return m + (m == 1 ? " minute" : " minutes"); var h = (ulong)Math.Round(s / 3600.0); return h.ToString("N0", CultureInfo.InvariantCulture) + (h == 1 ? " hour" : " hours");
        }
        public static string Size(ulong? b)
        {
            if (b == null || b.Value < 1048576) return ""; double g = b.Value / 1073741824.0; return g >= 10 ? g.ToString("0", CultureInfo.InvariantCulture) + " GB" : g >= 1 ? g.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : (b.Value / 1048576).ToString() + " MB";
        }
        // A line breaks between facts, never inside one.
        static string Join(IEnumerable<string> l) { return string.Join(Dot, l.Where(x => !string.IsNullOrEmpty(x)).Select(x => x.Replace(' ', '\u00A0'))); }
        public static string Line(Game g, string store)
        {
            var hours = Played(g.Playtime); var last = g.LastActivity == null ? "" : (hours == "" ? "Last played " : "last played ") + Ago(g.LastActivity.Value);
            return Join(new[] { hours == "" && last == "" ? Aura.PlayRecord.None(g) : hours, last, Size(g.InstallSize), store });
        }
        public static string Sort(Game g)
        {
            var kinds = g.Genres == null ? "" : string.Join(", ", g.Genres.Where(x => x != null && !string.IsNullOrEmpty(x.Name)).Select(x => System.Text.RegularExpressions.Regex.Replace(x.Name, @"\s*\([^)]*\)$", "")).OrderBy(x => x).Take(3));
            var y = g.ReleaseDate == null ? 0 : g.ReleaseDate.Value.Year; return string.Join(Dot, new[] { kinds, y >= 1970 && y <= DateTime.Today.Year + 5 ? y.ToString() : "" }.Where(x => x != ""));      // some stores send the year 9998
        }
    }

    // One line about the game, under its title.
    public class FactsView : PluginUserControl
    {
        readonly Plugin p; Guid shown;
        public FactsView(Plugin plugin)
        {
            p = plugin; Focusable = false; IsTabStop = false;
            Loaded += (s, e) => Plugin.Try("facts", () => { p.PlayniteApi.Database.Games.ItemUpdated -= Updated; p.PlayniteApi.Database.Games.ItemUpdated += Updated; Build(); });
            SizeChanged += (s, e) => { if (e.WidthChanged) Later(); };
            Unloaded += (s, e) => Plugin.Try("facts", () => { p.PlayniteApi.Database.Games.ItemUpdated -= Updated; });
        }
        void Updated(object s, ItemUpdatedEventArgs<Game> e) { if (e.UpdatedItems.Any(u => u.NewData != null && u.NewData.Id == shown)) Later(); }
        void Later() { Dispatcher.BeginInvoke(new Action(Build)); }
        public override void GameContextChanged(Game o, Game n) { shown = n == null ? Guid.Empty : n.Id; Build(); }
        void Build() { Plugin.Try("facts", Fill); }
        void Fill()
        {
            var g = shown == Guid.Empty ? null : p.PlayniteApi.Database.Games.Get(shown); if (g == null) { Content = null; return; }
            var s = new StackPanel(); var store = p.StoreName(g.Id); var line = Ui.Text(Facts.Line(g, store), "TextBrush", "FontSize", false); var sort = Facts.Sort(g);
            // Too long for a narrow panel: the store starts the second line instead of dangling on its own.
            if (ActualWidth > 0) { s.Children.Add(line); Content = s; line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); if (line.DesiredSize.Width > ActualWidth) { line.Text = Facts.Line(g, ""); sort = store + (sort == "" ? "" : " \u00B7 " + sort); } s.Children.Clear(); }
            line.TextWrapping = TextWrapping.Wrap; line.LineHeight = 21; s.Children.Add(line);
            if (sort != "") { var t = Ui.Text(sort, "TextBrushDarker", "FontSize", false); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(t); }
            var c = Aura.Closed.Find(g); if (c != null) s.Children.Add(Note(c.Words));
            Content = s;
        }
        public static FrameworkElement Note(string words)
        {
            var t = Ui.Text(words, "DataChangeNotifBrush", "FontSize", true); t.TextWrapping = TextWrapping.Wrap;
            return new Border { Child = t, Background = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xBE, 0x85)), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 10, 6), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        }
    }

    // A library page that opens with nothing chosen shows the game played last instead of an empty page.
    static class Chooser
    {
        static Plugin p;
        public static void Start(Plugin plugin)
        {
            if (p != null) return; p = plugin; var app = System.Reflection.Assembly.GetEntryAssembly(); if (app == null) return;
            foreach (var t in app.GetTypes().Where(t => (t.Name == "GridViewGameOverview" || t.Name == "DetailsViewGameOverview") && typeof(FrameworkElement).IsAssignableFrom(t)))
                EventManager.RegisterClassHandler(t, FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) => Plugin.Try("choose a game", () => Watch((FrameworkElement)s))));
        }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, object> known = new System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, object>();
        static void Watch(FrameworkElement page)
        {
            object o; if (known.TryGetValue(page, out o)) return; known.Add(page, page.GetType()); var opened = DateTime.UtcNow; int tries = 0;
            page.IsVisibleChanged += (s, e) => { if (page.IsVisible) { opened = DateTime.UtcNow; tries = 0; Choose(page); } };
            // Playnite drops the choice a moment after it opens the page. Later on, an empty page is the player's own doing.
            page.DataContextChanged += (s, e) => { if (e.NewValue == null && page.IsVisible && tries < 3 && (DateTime.UtcNow - opened).TotalSeconds < 2) { tries++; Choose(page); } };
            Choose(page);
        }
        static void Choose(FrameworkElement page)
        {
            page.Dispatcher.BeginInvoke(new Action(() => Plugin.Try("choose a game", () =>
            {
                if (!page.IsVisible || page.DataContext != null) return; var v = p.PlayniteApi.MainView;
                var list = v.FilteredGames; var g = list == null ? null : list.Where(x => x.LastActivity != null).OrderByDescending(x => x.LastActivity).FirstOrDefault(); if (g != null) v.SelectGame(g.Id);
            })), System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    // Closed games, tests and tools, with dates and a way back.
    static class TuckedWindow
    {
        public static void Open(Plugin p)
        {
            var w = p.PlayniteApi.Dialogs.CreateWindow(new WindowCreationOptions { ShowMinimizeButton = false, ShowMaximizeButton = false, ShowCloseButton = true });
            w.Title = "Closed games, tests and tools"; w.Width = 640; w.Height = 720; w.MinWidth = 460; w.MinHeight = 320; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; w.Owner = p.PlayniteApi.Dialogs.GetCurrentAppWindow(); w.ShowInTaskbar = false;
            w.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; w.Close(); } };
            var body = new StackPanel { Margin = new Thickness(24, 18, 24, 22) }; w.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Fill(p, body); w.ShowDialog();
        }
        static void Fill(Plugin p, StackPanel body)
        {
            body.Children.Clear(); var all = p.TuckedItems; var on = p.S.Enabled;
            var top = Ui.Text(!on ? "Aura Tidy is paused, so all of these are in your library." : all.Count == 0 ? "Nothing here. No closed games, old tests or tools were found." : "These are out of your library, but nothing was deleted. Bring back any you want to see.", "TextBrush", "FontSize", false); top.TextWrapping = TextWrapping.Wrap; body.Children.Add(top);
            Section(p, body, "Servers closed", all.Where(i => i.Kind == Kind.Closed)); Section(p, body, "Tests and tools", all.Where(i => i.Kind != Kind.Closed));
        }
        static void Section(Plugin p, StackPanel body, string title, IEnumerable<Item> items)
        {
            var l = items.ToList(); if (l.Count == 0) return; var h = Ui.Text(title, "TextBrush", "FontSizeLarger", true); h.Margin = new Thickness(0, 20, 0, 4); body.Children.Add(h); foreach (var i in l) body.Children.Add(Row(p, body, i));
        }
        static FrameworkElement Row(Plugin p, StackPanel body, Item i)
        {
            var g = p.PlayniteApi.Database.Games.Get(i.Id); if (g == null) return new Border(); var away = p.IsAway(i.Id); var d = new DockPanel();
            if (p.S.Enabled) d.Children.Add(ExtrasView.Act(away ? "Bring back" : "Tuck away", g.Name, () => { if (away) p.BringBack(i.Id); else p.TuckAgain(i.Id); Fill(p, body); }));
            var pic = Ui.Picture(string.IsNullOrEmpty(g.CoverImage) ? null : p.PlayniteApi.Database.GetFullFilePath(g.CoverImage), 96); var art = new Border { Width = 48, Height = 64, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 14, 0) };
            if (pic != null) { var b = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); art.Background = b; } else art.SetResourceReference(Border.BackgroundProperty, "GridItemBackgroundBrush"); d.Children.Add(art);
            var c = Aura.Closed.Find(g); var why = i.Kind == Kind.Closed && c != null ? c.Words : i.Kind == Kind.Tool ? "A tool, not a game" : "A test build";
            var hours = Facts.Played(g.Playtime); var last = g.LastActivity == null ? "" : "last played " + Facts.Ago(g.LastActivity.Value); var mine = string.Join(" \u00B7 ", new[] { hours, last }.Where(x => x != "")); if (mine == "") mine = "Not played"; else if (hours == "") mine = "L" + mine.Substring(1);
            var col = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var name = Ui.Text(g.Name, "TextBrush", "FontSizeLarge", true); name.ToolTip = g.Name; col.Children.Add(name); var one = Ui.Text(why, "DataChangeNotifBrush", "FontSize", false); one.Margin = new Thickness(0, 2, 0, 1); col.Children.Add(one); col.Children.Add(Ui.Text(mine + (away ? "" : " \u00B7 In your library"), "TextBrushDarker", "FontSize", false)); d.Children.Add(col);
            return new Border { Child = d, Background = new SolidColorBrush(Color.FromArgb(0x14, 255, 255, 255)), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 10, 14, 10), Margin = new Thickness(0, 6, 0, 0) };
        }
    }
}
