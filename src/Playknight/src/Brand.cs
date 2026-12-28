// Gives Playnite the Playknight name and face while it runs. Nothing in Playnite's own files is changed, so its updates keep working
// and removing this add-on brings the old look straight back.
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Playknight
{
    public static class Brand
    {
        public const string Name = "Playknight", Version = "1.4", AppId = "Aura.Playknight";
        static readonly Regex word = new Regex(@"\bPlaynite\b(?!\.)"); static ImageSource icon; static bool on; public static int Changed;
        // Sentences about Playnite itself: who makes it, who pays for it, where to report bugs.
        static readonly HashSet<string> keep = new HashSet<string> { "LOCPatreonDevelopMessage", "LOCSettingsCreateLocalization", "LOCDBCorruptionCrashMessage", "LOCSpecificExtensionLoadSDKError", "LOCSpecificThemeLoadSDKError", "LOCThemeUnsupported", "LOCExtensionUnsupported", "LOCAddonErrorNotCompatible" };
        public static string Fix(string s) { return s == null ? null : word.Replace(s, Name); }

        public static void Start(string folder)
        {
            if (on) return; on = true;
            var file = Path.Combine(folder, "applogo.ico"); if (File.Exists(file)) { var b = BitmapDecoder.Create(new Uri(file), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); icon = b.Frames.OrderByDescending(f => f.PixelWidth).First(); if (icon.CanFreeze) icon.Freeze(); icon = BitmapFrame.Create(new Uri(file), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
            Texts(); EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) => Plugin.Quietly("window", () => Dress((Window)s))));
        }
        // Every text Playnite shows comes from one table. Ours goes on top of it.
        public static void Texts()
        {
            var top = Application.Current.Resources; var found = new Dictionary<string, string>(); Collect(top, found, 0);
            foreach (var p in found) { if (keep.Contains(p.Key) || p.Value.IndexOf("http", StringComparison.OrdinalIgnoreCase) >= 0) continue; var n = Fix(p.Value); if (n != p.Value) { top[p.Key] = n; Changed++; } }
            top["LOCUpdateIsAvailableNotificationBody"] = "An update for Playnite, the engine inside Playknight, is available";
        }
        static void Collect(ResourceDictionary d, Dictionary<string, string> into, int deep)
        {
            if (d == null || deep > 6) return; foreach (var m in d.MergedDictionaries) Collect(m, into, deep + 1);
            foreach (var k in d.Keys.OfType<string>().Where(k => k.StartsWith("LOC", StringComparison.Ordinal)).ToList()) { var v = d[k] as string; if (v != null) into[k] = v; }
        }

        static readonly DependencyPropertyDescriptor title = DependencyPropertyDescriptor.FromProperty(Window.TitleProperty, typeof(Window));
        public static void Dress(Window w)
        {
            if (w.Title != null && word.IsMatch(w.Title)) w.SetCurrentValue(Window.TitleProperty, Fix(w.Title));
            EventHandler again = (s, e) => { if (w.Title != null && word.IsMatch(w.Title)) w.SetCurrentValue(Window.TitleProperty, Fix(w.Title)); }; title.AddValueChanged(w, again); w.Closed += (s, e) => title.RemoveValueChanged(w, again);
            if (icon != null) w.Icon = icon;
            if (w == Application.Current.MainWindow || w.GetType().Name == "MainWindow") Taskbar(w);
            if (w.GetType().Name == "AboutWindow") About(w);
        }
        static void About(Window w)
        {
            var line = All<TextBlock>(w).FirstOrDefault(t => t.Text != null && Regex.IsMatch(t.Text, @"^Playnite \d")); var box = line == null ? null : line.Parent as StackPanel; if (box == null || box.Children.OfType<FrameworkElement>().Any(c => (c.Tag as string) == AppId)) return;
            var engine = line.Text; int i = box.Children.IndexOf(line); w.Height = Math.Max(w.Height, 460);
            var head = new TextBlock { Text = Name + " " + Version, FontSize = line.FontSize * 1.5, FontWeight = FontWeights.SemiBold, Tag = AppId, Foreground = line.Foreground }; box.Children.Insert(i, head); line.Margin = new Thickness(0, 6, 0, 0); line.Text = "Built on " + engine;
            box.Children.Insert(i + 2, new TextBlock { Text = "by Josef Nemec and contributors, under the MIT license", Foreground = line.Foreground, TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 2, 0, 0) });
        }
        public static IEnumerable<T> All<T>(DependencyObject n) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(n); i++) { var c = VisualTreeHelper.GetChild(n, i); if (c is T) yield return (T)c; foreach (var x in All<T>(c)) yield return x; } }

        // The taskbar button belongs to Playknight: its own group, name and icon, and pinning it pins the Playknight launcher.
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        interface IPropertyStore { void GetCount(out uint c); void GetAt(uint i, out Key k); void GetValue(ref Key k, out Var v); void SetValue(ref Key k, ref Var v); void Commit(); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid F; public uint P; }
        [StructLayout(LayoutKind.Sequential)] struct Var { public ushort T, a, b, c; public IntPtr V, W; }
        [DllImport("shell32.dll", PreserveSig = false)] static extern void SHGetPropertyStoreForWindow(IntPtr w, ref Guid i, out IPropertyStore s);
        public static string Launcher { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Playknight", "Playknight.exe"); } }
        static void Taskbar(Window w)
        {
            if (!File.Exists(Launcher)) return; var h = new WindowInteropHelper(w).Handle; if (h == IntPtr.Zero) return; IPropertyStore s; var id = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); SHGetPropertyStoreForWindow(h, ref id, out s);
            Set(s, 2, "\"" + Launcher + "\""); Set(s, 3, Launcher + ",0"); Set(s, 4, Name); Set(s, 5, AppId); Marshal.ReleaseComObject(s);
        }
        static void Set(IPropertyStore s, uint p, string v) { var k = new Key { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), P = p }; var x = new Var { T = 31, V = Marshal.StringToCoTaskMemUni(v) }; try { s.SetValue(ref k, ref x); } finally { Marshal.FreeCoTaskMem(x.V); } }
        // The little picture by the clock has no name of its own.
        public static void Tray() { var app = Application.Current.GetType(); foreach (var a in AppDomain.CurrentDomain.GetAssemblies().Where(q => q.GetName().Name == "Playnite.DesktopApp")) { var t = a.GetType("Playnite.DesktopApp.DesktopApplication"); var c = t == null ? null : t.GetProperty("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly); var o = c == null ? null : c.GetValue(null, null); var f = t == null ? null : t.GetField("trayIcon", BindingFlags.NonPublic | BindingFlags.Instance); var i = o == null || f == null ? null : f.GetValue(o); if (i != null) i.GetType().GetProperty("ToolTipText").SetValue(i, Name, null); } }
    }
}
