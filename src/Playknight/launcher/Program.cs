// Playknight.exe: starts Playnite straight away and plays the launch animation beside it, so the show never delays the app.
//   Playknight.exe [Playnite's own options]      Playknight.exe --shortcuts on|off
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

[assembly: AssemblyTitle("Playknight")]
[assembly: AssemblyProduct("Playknight")]
[assembly: AssemblyDescription("Playknight, built on Playnite")]
[assembly: AssemblyCopyright("Built on Playnite, (c) Josef Nemec, MIT license")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Playknight
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        delegate bool Each(IntPtr w, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr p);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out R r);
        [StructLayout(LayoutKind.Sequential)] struct R { public int L, T, Rr, B; }

        static string Here { get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); } }
        static string Playnite()
        {
            var note = Path.Combine(Here, "playnite.txt"); if (File.Exists(note)) { var p = File.ReadAllText(note).Trim(); if (File.Exists(p)) return p; }
            var usual = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Playnite", "Playnite.DesktopApp.exe"); if (File.Exists(usual)) return usual;
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Playnite_is1")) { var d = k == null ? null : k.GetValue("InstallLocation") as string; if (d != null && File.Exists(Path.Combine(d, "Playnite.DesktopApp.exe"))) return Path.Combine(d, "Playnite.DesktopApp.exe"); }
            return null;
        }
        static string Quote(string a) { return a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0 ? a : "\"" + a.Replace("\"", "\\\"") + "\""; }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--shortcuts") { try { Shortcuts.Switch(args[1] == "on", Here, args.Length > 2 ? args[2] : null); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(Here, "shortcuts-error.txt"), e.ToString()); return 1; } }
            var exe = Playnite();
            if (exe == null) { MessageBox.Show("Playknight runs on Playnite, and Playnite isn't installed where it used to be.\n\nReinstall it from playnite.link, then start Playknight again.", "Playknight", MessageBoxButton.OK, MessageBoxImage.Information); return 1; }
            bool running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Length > 0;
            // Quiet starts stay quiet: already open, starting a game from a link, or starting in the tray.
            bool quiet = running || args.Any(a => a.StartsWith("--start", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--uridata", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--hidesplash", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--shutdown", StringComparison.OrdinalIgnoreCase));
            var list = args.ToList(); if (!list.Any(a => a.Equals("--hidesplashscreen", StringComparison.OrdinalIgnoreCase))) list.Add("--hidesplashscreen");
            Process p;
            try { p = Process.Start(new ProcessStartInfo(exe, string.Join(" ", list.Select(Quote))) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false }); AllowSetForegroundWindow(p.Id); }
            catch (Exception e) { MessageBox.Show("Playnite didn't start.\n\n" + e.Message, "Playknight", MessageBoxButton.OK, MessageBoxImage.Warning); return 1; }
            if (quiet) return 0;
            try { new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(new Show(p)); } catch { }       // the animation is decoration; it may never get in the way
            return 0;
        }

        // The first real window: the main page, or a question that needs an answer.
        public static bool Ready(int pid)
        {
            bool found = false;
            EnumWindows((w, z) => { int id; GetWindowThreadProcessId(w, out id); R r; if (id == pid && IsWindowVisible(w) && GetWindowRect(w, out r) && r.Rr - r.L > 200 && r.B - r.T > 100) found = true; return !found; }, IntPtr.Zero); return found;
        }
    }

    class Stage : FrameworkElement { public double T; public Film F; public ImageSource Still; protected override void OnRender(DrawingContext d) { Scene.Draw(d, T, Still ?? F.At(T)); } }

    class Show : Window
    {
        readonly Stage stage = new Stage { Width = Scene.W, Height = Scene.H }; readonly Stopwatch clock = new Stopwatch(); readonly Process app; volatile bool ready; bool leaving; double last = -1, worst; int drawn, slow; readonly Stopwatch up = Stopwatch.StartNew(); double seen, there;
        public Show(Process p)
        {
            app = p; Title = "Playknight"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen; Content = stage; Cursor = Cursors.Hand;
            bool still = !SystemParameters.ClientAreaAnimation; stage.F = Film.Open(3); if (still) { stage.T = Scene.Length; stage.Still = stage.F.Decode(stage.F.Count - 1); }      // Windows' "animation effects" switch is off
            MouseLeftButtonDown += (s, e) => Leave();
            var look = new System.Threading.Thread(() => { try { while (!ready) { app.Refresh(); if (app.HasExited || Program.Ready(app.Id)) { there = up.Elapsed.TotalSeconds; ready = true; } else System.Threading.Thread.Sleep(60); } } catch { ready = true; } }) { IsBackground = true };
            ContentRendered += (s, e) =>
            {
                seen = up.Elapsed.TotalSeconds; clock.Start(); look.Start();
                CompositionTarget.Rendering += (q, z) =>
                {
                    double t = clock.Elapsed.TotalSeconds; if (!still && (int)(t * 60) != (int)(last * 60)) { if (last >= 0 && t < Scene.Length) { drawn++; worst = Math.Max(worst, t - last); if (t - last > 0.034) slow++; } last = t; stage.T = t; stage.InvalidateVisual(); }
                    // Leave once the app is there and the name has been read; never hang around for more than 30 seconds.
                    if (ready && t > (still ? 0.5 : Scene.Length + 0.15) || t > 30) Leave();
                };
            };
        }
        void Leave() { if (leaving) return; leaving = true; stage.F.Stop(); var log = Environment.GetEnvironmentVariable("PLAYKNIGHT_LOG"); if (log != null) File.WriteAllText(log, string.Format(System.Globalization.CultureInfo.InvariantCulture, "on screen after {0:0.00} s, {1} pictures in {2} s, longest gap {3:0} ms, {4} over 34 ms, Playnite there after {5:0.00} s, memory {6} MB\r\n", seen, drawn, Scene.Length, worst * 1000, slow, there, Process.GetCurrentProcess().PeakWorkingSet64 >> 20)); var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }
    }

    // Desktop and Start menu shortcuts. Playnite's own ones are moved aside, not deleted, and come back with "off".
    static class Shortcuts
    {
        public const string Id = "Aura.Playknight";
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class Link { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, uint fl); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr w, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        interface IPropertyStore { void GetCount(out uint c); void GetAt(uint i, out Key k); void GetValue(ref Key k, out Var v); void SetValue(ref Key k, ref Var v); void Commit(); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid F; public uint P; }
        [StructLayout(LayoutKind.Sequential)] struct Var { public ushort T, a, b, c; public IntPtr V, W; }

        static void Make(string file, string exe)
        {
            var l = (IShellLinkW)new Link(); l.SetPath(exe); l.SetWorkingDirectory(Path.GetDirectoryName(exe)); l.SetIconLocation(exe, 0); l.SetDescription("All your games in one place");
            var s = (IPropertyStore)l; var k = new Key { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), P = 5 }; var v = new Var { T = 31, V = Marshal.StringToCoTaskMemUni(Id) }; s.SetValue(ref k, ref v); s.Commit(); Marshal.FreeCoTaskMem(v.V);
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(file, true); Marshal.ReleaseComObject(l);
        }
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
        public static void Switch(bool on, string here, string practice)      // practice: a folder that stands in for the real desktop and Start menu
        {
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs), aside = Path.Combine(here, "playnite-shortcuts"), exe = Path.Combine(here, "Playknight.exe");
            if (practice != null) { desk = Path.Combine(practice, "Desktop"); menu = Path.Combine(practice, "Programs"); }
            var pairs = new[] { new[] { Path.Combine(desk, "Playnite.lnk"), Path.Combine(aside, "Desktop.lnk"), Path.Combine(desk, "Playknight.lnk") }, new[] { Path.Combine(menu, "Playnite", "Playnite.lnk"), Path.Combine(aside, "Start menu.lnk"), Path.Combine(menu, "Playknight.lnk") } };
            Directory.CreateDirectory(aside);
            foreach (var p in pairs)
            {
                if (on) { if (File.Exists(p[0])) { File.Copy(p[0], p[1], true); File.Delete(p[0]); } if (p[2].StartsWith(menu) || File.Exists(p[1])) Make(p[2], exe); }
                else { if (File.Exists(p[1])) { Directory.CreateDirectory(Path.GetDirectoryName(p[0])); File.Copy(p[1], p[0], true); } if (File.Exists(p[2])) File.Delete(p[2]); }
            }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
