// The Free games window and the strip on Home.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Playnite.SDK;

namespace Playknight
{
    static class Ui
    {
        public static SolidColorBrush Rgba(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
        public static readonly Brush Glass = Rgba(0x1F, 255, 255, 255), Edge = Rgba(0x1F, 255, 255, 255), Deep = Rgba(0xCC, 0x24, 0x2C, 0x3E), Dark = Rgba(255, 0x07, 0x10, 0x1C), Tile = Rgba(255, 0x12, 0x19, 0x29), Good = Rgba(255, 0x7F, 0xE0, 0xC4);
        public static TextBlock Text(string s, string brush, double size, bool bold) { var t = new TextBlock { Text = s, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis }; t.SetResourceReference(TextBlock.ForegroundProperty, brush); t.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily"); if (bold) t.FontWeight = FontWeights.SemiBold; return t; }
        static ControlTemplate Shell()
        {
            var b = new FrameworkElementFactory(typeof(Border), "B"); b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(11)); b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty)); b.SetValue(Border.BorderThicknessProperty, new Thickness(2)); b.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); c.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); b.AppendChild(c); var t = new ControlTemplate(typeof(Button)) { VisualTree = b };
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "B")); t.Triggers.Add(h); var d = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; d.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5, "B")); t.Triggers.Add(d);
            var f = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.White, "B")); t.Triggers.Add(f); return t;
        }
        static readonly ControlTemplate shell = Shell();
        public static Button Pill(string label, string name, bool primary, Action go)
        {
            var b = new Button { Content = label, Template = shell, Padding = new Thickness(16, 6, 16, 7), FontSize = 14, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null, Background = Deep, Foreground = primary ? Dark : Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            if (primary) b.SetResourceReference(Control.BackgroundProperty, Application.Current.TryFindResource("AuraAccentBrush") != null ? "AuraAccentBrush" : "GlyphBrush"); b.SetResourceReference(Control.FontFamilyProperty, "FontFamily"); AutomationProperties.SetName(b, name); b.Click += (s, e) => { e.Handled = true; Plugin.Quietly("button", go); }; return b;
        }
        public static Border Picture(string file, double w, double h)
        {
            var box = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(9), Background = Tile, VerticalAlignment = VerticalAlignment.Center };
            try { if (file != null) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = (int)(w * 2); using (var f = File.OpenRead(file)) { b.StreamSource = f; b.EndInit(); } b.Freeze(); box.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; } } catch { } return box;
        }
    }

    public static class FreeGames
    {
        static Window open;
        static string Day(DateTime d) { var n = (d.Date - DateTime.Today).Days; return n <= 0 ? "today at " + d.ToString("h:mm tt", CultureInfo.InvariantCulture) : n == 1 ? "tomorrow at " + d.ToString("h:mm tt", CultureInfo.InvariantCulture) : d.ToString("MMMM d", CultureInfo.InvariantCulture); }
        static string Join(params string[] p) { return string.Join(" \u00B7 ", p.Where(x => !string.IsNullOrEmpty(x))); }
        static string Facts(Offer o) { return Join(o.Store, o.Worth == null ? null : "Usually " + o.Worth, o.Status == Status.Claimed || o.Ends == null ? null : "Free until " + Day(o.Ends.Value)); }
        static string Says(Offer o, Plugin p) { switch (o.Status) { case Status.Claimed: return (o.Store == "Epic" ? "Added to your account" : "Claimed for you") + (o.Done == null ? "" : o.Done.Value.Date == DateTime.Today ? " today" : " on " + o.Done.Value.ToString("MMMM d", CultureInfo.InvariantCulture)); case Status.Owned: return "You already own it"; case Status.Found: return p.Auto ? "Will be claimed at the next check" : "Free to claim"; default: return o.Note ?? "Not claimed yet"; } }
        static Button Act(Offer o, Plugin p, bool primary)
        {
            if (o.Status == Status.SignIn) return Ui.Pill("Sign in to " + o.Store, "Sign in to " + o.Store, primary, () => p.SignIn(o.Store)); if (o.Status == Status.NeedsYou) return Ui.Pill(o.Store == "Epic" ? "Get it on Epic" : "Open the page", (o.Store == "Epic" ? "Get it on Epic: " : "Open the page for ") + o.Title, primary, () => p.Finish(o));
            if (o.Status == Status.Found && !p.Auto || o.Status == Status.Failed) return Ui.Pill(o.Status == Status.Failed ? "Try again" : "Claim", (o.Status == Status.Failed ? "Try again: " : "Claim ") + o.Title, primary, () => p.Check(true, x => x.Key == o.Key)); return null;
        }

        public static void Open(Plugin p)
        {
            if (open != null) { open.Activate(); return; }
            var w = open = p.Api.Dialogs.CreateWindow(new WindowCreationOptions { ShowMinimizeButton = false, ShowMaximizeButton = false, ShowCloseButton = true }); w.Title = "Free games"; w.Width = 760; w.Height = 720; w.MinWidth = 520; w.MinHeight = 340; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; w.Owner = p.Api.Dialogs.GetCurrentAppWindow(); w.ShowInTaskbar = false;
            w.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; w.Close(); } }; var body = new StackPanel { Margin = new Thickness(26, 18, 26, 24) }; w.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            Action fill = () => Fill(p, body); p.Changed += fill; w.Closed += (s, e) => { p.Changed -= fill; open = null; }; fill(); w.Show();
        }
        static void Fill(Plugin p, StackPanel body)
        {
            var had = Keyboard.FocusedElement as Button; var name = had == null ? null : AutomationProperties.GetName(had); body.Children.Clear();
            var top = new DockPanel(); var now = Ui.Pill(p.Busy ? "Checking\u2026" : "Check now", "Check now", true, () => p.Check(true)); now.IsEnabled = !p.Busy; DockPanel.SetDock(now, Dock.Right); top.Children.Add(now);
            var auto = Ui.Pill(p.Auto ? "Auto-claim is on" : "Auto-claim is off", p.Auto ? "Auto-claim is on" : "Auto-claim is off", false, () => p.Auto = !p.Auto); auto.Margin = new Thickness(12, 0, 8, 0); auto.ToolTip = p.Auto ? "Stop claiming on its own" : "Claim new free games on its own"; if (p.Auto) auto.Foreground = Ui.Good; DockPanel.SetDock(auto, Dock.Right); top.Children.Add(auto);
            var line = Ui.Text(p.Doing != null ? p.Doing + "\u2026" : p.Checked == null ? "Not checked yet" : "Last checked " + (p.Checked.Value.Date == DateTime.Today ? "at " + p.Checked.Value.ToString("h:mm tt", CultureInfo.InvariantCulture) : "on " + p.Checked.Value.ToString("MMMM d", CultureInfo.InvariantCulture)), "TextBrushDarker", 14, false); line.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(line); body.Children.Add(top);
            var all = p.List; var live = all.Where(o => o.Status != Status.Claimed && o.Live && o.Status != Status.NotFree).OrderBy(o => o.Status == Status.Owned ? 1 : 0).ThenBy(o => o.Ends ?? DateTime.MaxValue).ToList();
            Section(p, body, "Added to your account", all.Where(o => o.Status == Status.Claimed).OrderByDescending(o => o.Done)); Section(p, body, "Free right now", live); if (live.Count == 0 && !p.Busy) { var none = Ui.Text("No free games right now. It looks again every few hours.", "TextBrushDarker", 14.5, false); none.Margin = new Thickness(0, 22, 0, 0); body.Children.Add(none); }
            Section(p, body, "Left alone", all.Where(o => o.Status == Status.NotFree && o.Live));
            var end = Ui.Text("Steam and Amazon games are claimed for you. Epic only lets people claim, not apps, so its games open in your browser: check that the total is zero, then place the order.\nOnly takes games the store itself shows as free. It never pays, starts a trial or subscription, or installs anything. Passwords, age checks, license terms and \u201Care you human\u201D checks are left to you.\nFound on the Epic Games Store, Steam, Amazon Prime and GamerPower.com.", "TextBrushDarker", 12.5, false); end.TextWrapping = TextWrapping.Wrap; end.Margin = new Thickness(0, 26, 0, 0); end.LineHeight = 19; body.Children.Add(end);
            if (name != null) body.Dispatcher.BeginInvoke(new Action(() => { var b = Brand.All<Button>(body).FirstOrDefault(x => AutomationProperties.GetName(x) == name); if (b != null) b.Focus(); }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        static void Section(Plugin p, StackPanel body, string title, IEnumerable<Offer> items)
        {
            var l = items.ToList(); if (l.Count == 0) return; var h = Ui.Text(title, "TextBrush", 18, true); h.Margin = new Thickness(0, 24, 0, 8); body.Children.Add(h);
            foreach (var o in l)
            {
                var row = new DockPanel(); var pic = Ui.Picture(p.Picture(o, false), 128, 72); DockPanel.SetDock(pic, Dock.Left); row.Children.Add(pic); var act = p.Busy ? null : Act(o, p, true); if (act != null) { act.Margin = new Thickness(14, 0, 4, 0); DockPanel.SetDock(act, Dock.Right); row.Children.Add(act); }
                var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; t.Children.Add(Ui.Text(o.Title, "TextBrush", 16, true)); var f = Ui.Text(Facts(o), "TextBrushDarker", 13, false); f.Margin = new Thickness(0, 3, 0, 3); t.Children.Add(f); var s = Ui.Text(Says(o, p), "TextBrush", 13, false); if (o.Status == Status.Claimed) s.Foreground = Ui.Good; s.TextWrapping = TextWrapping.Wrap; t.Children.Add(s); row.Children.Add(t);
                body.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 10), Child = row, Opacity = o.Status == Status.Owned || o.Status == Status.NotFree ? 0.65 : 1 });
            }
        }

        // One slim line on Home, only while there is something new. The buttons are in Tag, for the arrow keys.
        public static FrameworkElement Strip(Plugin p)
        {
            var n = p.News; if (n.Count == 0) return null; var got = n.Where(o => o.Status == Status.Claimed).ToList(); var show = got.Count > 0 ? got : n; var one = show[0]; var keys = new List<Control>(); var row = new DockPanel();
            var x = Ui.Pill("\uE711", "Hide the free games line", false, () => { foreach (var o in n) p.Hide(o); }); x.Uid = "free.x"; x.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); x.FontSize = 13; x.Background = Brushes.Transparent; x.SetResourceReference(Control.ForegroundProperty, "TextBrushDarker"); x.Padding = new Thickness(9); DockPanel.SetDock(x, Dock.Right); row.Children.Add(x);
            var see = show.Count == 1 && got.Count == 0 ? Act(one, p, true) : null; var all = Ui.Pill("Free games", "See all free games", false, () => Open(p)); all.Uid = "free.all"; all.Margin = new Thickness(8, 0, 6, 0); DockPanel.SetDock(all, Dock.Right); row.Children.Add(all); if (see != null) { see.Uid = "free.go"; DockPanel.SetDock(see, Dock.Right); row.Children.Add(see); keys.Add(see); } keys.Add(all); keys.Add(x);
            foreach (var o in show.Take(3)) { var pic = Ui.Picture(p.Picture(o, false), 92, 52); pic.Margin = new Thickness(0, 0, 10, 0); pic.ToolTip = o.Title; DockPanel.SetDock(pic, Dock.Left); row.Children.Add(pic); }
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 12, 0) }; var names = string.Join(", ", show.Take(3).Select(o => o.Title)) + (show.Count > 3 ? " and " + (show.Count - 3) + " more" : "");
            t.Children.Add(Ui.Text(got.Count == 1 ? one.Title + " is yours" : got.Count > 1 ? got.Count + " free games are yours" : show.Count == 1 ? one.Title + " is free" : show.Count + " free games are waiting for you", "TextBrush", 16, true));
            int left = n.Count - got.Count; var sub = got.Count > 0 ? Join(got.Count == 1 ? (one.Store == "Epic" ? "In your account on " : "Claimed for you on ") + one.Store : names, got.Count == 1 && one.Worth != null ? "usually " + one.Worth : null, left == 0 ? null : left == 1 ? "1 more needs you" : left + " more need you") : show.Count == 1 ? Join(one.Status == Status.Found || one.Status == Status.SignIn ? one.Store : one.Note, one.Worth == null ? null : "Usually " + one.Worth, one.Ends == null ? null : "Free until " + Day(one.Ends.Value)) : names; var st = Ui.Text(sub, "TextBrushDarker", 13.5, false); st.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(st); row.Children.Add(t);
            return new Border { CornerRadius = new CornerRadius(18), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Padding = new Thickness(12, 9, 10, 9), Margin = new Thickness(0, 0, 0, 22), Child = row, Tag = keys };
        }
    }
}
