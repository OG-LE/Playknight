// Storage: what installed games take up, and which haven't been played lately.
// Also lists big folders no launcher knows about. Only reads sizes. Uninstalling always asks first, then hands over to the game's own launcher.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace AuraHome
{
    public static class Sizes
    {
        static readonly Guid Steam = new Guid("cb91dfc9-b977-43bf-8e70-55f46e410fab");
        static readonly Dictionary<string, long> scanned = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);       // kept until Playnite closes
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr t, int p);
        public static void Quiet() { SetThreadPriority(GetCurrentThread(), 0x00010000); }                                        // Windows background mode: a running game's disk and CPU use come first

        public static string Folder(Game g)
        {
            try { if (string.IsNullOrWhiteSpace(g.InstallDirectory)) return null; var p = Path.GetFullPath(g.InstallDirectory).TrimEnd('\\'); return p.Length > 3 && Directory.Exists(p) ? p : null; } catch { return null; }
        }
        // Playnite and Steam already know most sizes; those are instant. -1 means a folder scan is needed.
        internal static bool Forget;                                                                                            // self-test: measure every game
        public static long Known(Game g, string dir)
        {
            if (Forget) return dir == null ? 0 : -1;
            if (g.InstallSize != null && g.InstallSize.Value > 0) return (long)g.InstallSize.Value;                             // measured by Playnite; Steam's own note can be far off
            if (g.PluginId == Steam && dir != null)
            {
                try
                {
                    var common = Path.GetDirectoryName(dir); var acf = common == null ? null : Path.Combine(Path.GetDirectoryName(common) ?? "", "appmanifest_" + g.GameId + ".acf");
                    if (acf != null && File.Exists(acf)) { var m = Manifest.Read(acf, "SizeOnDisk"); string t; long n; if (m != null && m.TryGetValue("SizeOnDisk", out t) && long.TryParse(t, out n) && n > 0) return n; }
                }
                catch { }
            }
            long s; lock (scanned) if (dir != null && scanned.TryGetValue(dir, out s)) return s; return -1;
        }
        // Returns 0 when nothing could be read (some Xbox folders are locked by Windows).
        public static long Scan(string dir, Func<bool> stop) { DateTime d; return Scan(dir, stop, out d); }
        public static int Running;                                                                                              // scans going on right now, for the self-test
        public static long Scan(string dir, Func<bool> stop, out DateTime changed)
        {
            Interlocked.Increment(ref Running); try { return Walk(dir, stop, out changed); } finally { Interlocked.Decrement(ref Running); }
        }
        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        struct Found { public uint Attributes; public long Created, Read; public uint WriteLow, WriteHigh, SizeHigh, SizeLow, R0, R1; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Short; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileExW(string path, int level, out Found f, int search, IntPtr filter, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextFileW(IntPtr h, out Found f);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
        // The long spelling of a path. Without it Windows stops at 260 letters and deep folders would be missed.
        public static string Deep(string p) { return p.StartsWith(@"\\?\") ? p : p.StartsWith(@"\\") ? @"\\?\UNC\" + p.Substring(2) : @"\\?\" + p; }
        // Reads names, sizes and dates only; links to other places are not followed. A folder that can't be opened is skipped.
        static long Walk(string dir, Func<bool> stop, out DateTime changed)
        {
            long sum = 0, newest = 0, limit = DateTime.UtcNow.AddDays(1).ToFileTimeUtc(); int n = 0; changed = DateTime.MinValue; var todo = new Stack<string>(); todo.Push(Deep(dir.TrimEnd('\\')));
            while (todo.Count > 0)
            {
                if (stop()) return -1; var at = todo.Pop(); Found f; var h = FindFirstFileExW(at + @"\*", 1, out f, 0, IntPtr.Zero, 2); if (h == new IntPtr(-1)) continue;      // 1 = skip short names, 2 = read in large blocks
                try
                {
                    do
                    {
                        if ((++n & 255) == 0 && stop()) return -1; if ((f.Attributes & 0x400) != 0) continue;
                        if ((f.Attributes & 0x10) != 0) { if (f.Name != "." && f.Name != "..") todo.Push(at + "\\" + f.Name); continue; }
                        sum += (long)f.SizeHigh << 32 | f.SizeLow; long w = (long)f.WriteHigh << 32 | f.WriteLow; if (w > newest && w < limit) newest = w;
                    } while (FindNextFileW(h, out f));
                }
                finally { FindClose(h); }
            }
            if (newest > 0) changed = DateTime.FromFileTimeUtc(newest).ToLocalTime();
            lock (scanned) scanned[dir] = sum; return sum;
        }
        public static string Text(long b) { return b >= 1L << 40 ? (b / (double)(1L << 40)).ToString("0.0") + " TB" : b >= 10L << 30 ? Math.Round(b / (double)(1L << 30)) + " GB" : b >= 1000L << 20 ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : Math.Max(1, b >> 20) + " MB"; }
    }

    // Big folders inside the launchers' own game folders that no launcher lists. Never looks anywhere else, never changes anything.
    public static class Unlisted
    {
        public class Folder { public string Dir; public long Size; public DateTime Changed; }
        public const long Limit = 5L << 30;
        internal static string TestRoot; internal static long TestLimit;                                                        // only set by the self-test
        static string Norm(string p) { try { if (string.IsNullOrWhiteSpace(p)) return null; p = Path.GetFullPath(p.Replace('/', '\\').Trim('"', ' ')).TrimEnd('\\'); return p.Length > 1 && p[1] == ':' ? char.ToUpperInvariant(p[0]) + p.Substring(1) : p; } catch { return null; } }
        static bool Inside(string a, string b) { return a.Equals(b, StringComparison.OrdinalIgnoreCase) || a.StartsWith(b + "\\", StringComparison.OrdinalIgnoreCase); }

        // A folder counts as listed when a listed game is it, is inside it, or is around it.
        public static void Find(IEnumerable<string> roots, ICollection<string> listed, long limit, Func<bool> stop, Action<Folder> found)
        {
            var all = roots.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var root in all)
            {
                string[] subs; try { if (stop()) return; if (!Directory.Exists(root)) continue; subs = Directory.GetDirectories(root); } catch { continue; }
                foreach (var dir in subs)
                {
                    if (stop()) return; try { if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    if (all.Any(r => Inside(r, dir)) || listed.Any(l => Inside(l, dir) || Inside(dir, l))) continue;
                    DateTime changed; var n = Sizes.Scan(dir, stop, out changed); if (stop()) return; if (n >= limit) found(new Folder { Dir = dir, Size = n, Changed = changed });
                }
            }
        }
        // Where launchers keep games, and every game folder a launcher (or Windows' own list of programs) knows.
        // If a launcher's own list can't be read, its folders are left out altogether: better silent than wrong.
        public static void Known(IEnumerable<string> games, List<string> roots, List<string> listed)
        {
            listed.AddRange(games.Select(Norm)); var libs = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var steam = Norm(Reg(RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath"));
            var drives = new List<string>(); foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) drives.Add(d.RootDirectory.FullName); } catch { }
            foreach (var d in drives) { libs.Add(d + "Steam"); libs.Add(d + "SteamLibrary"); libs.Add(d + @"Program Files (x86)\Steam"); }
            if (steam != null) { libs.Add(steam); try { var f = Path.Combine(steam, @"steamapps\libraryfolders.vdf"); if (File.Exists(f)) foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(Norm(m.Groups[1].Value.Replace("\\\\", "\\"))); } catch { } }
            foreach (var lib in libs.Where(x => x != null))
                try
                {
                    var apps = Path.Combine(lib, "steamapps"); if (!Directory.Exists(apps)) continue; bool sure = true; var mine = new List<string>();
                    foreach (var f in Directory.GetFiles(apps, "appmanifest_*.acf")) { if (!f.EndsWith(".acf", StringComparison.OrdinalIgnoreCase)) continue; var m = Manifest.Read(f, "installdir"); string n; if (m == null || !m.TryGetValue("installdir", out n) || n == "") { sure = false; break; } mine.Add(Norm(Path.Combine(apps, "common", n))); }
                    if (sure) { roots.Add(Path.Combine(apps, "common")); listed.AddRange(mine); }
                }
                catch { }
            bool epic = true; try { var e = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (Directory.Exists(e)) foreach (var f in Directory.GetFiles(e, "*.item")) { var p = Line(f, "InstallLocation"); if (p == null) epic = false; else listed.Add(p); } } catch { epic = false; }
            foreach (var d in drives)
            {
                if (epic) { roots.Add(d + "Epic Games"); roots.Add(d + @"Program Files\Epic Games"); }
                foreach (var x in new[] { "Ubisoft Game Launcher", @"Ubisoft Game Launcher\games", @"Ubisoft\Ubisoft Game Launcher\games", @"Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games", "EA Games", @"Program Files\EA Games", @"Program Files (x86)\Origin Games", "GOG Games", @"GOG Galaxy\Games", @"Program Files (x86)\GOG Galaxy\Games", @"Amazon Games\Library" }) roots.Add(d + x);
            }
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser }) Each(hive, view, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "InstallLocation", listed);
                Each(RegistryHive.LocalMachine, view, @"SOFTWARE\Ubisoft\Launcher\Installs", "InstallDir", listed); Each(RegistryHive.LocalMachine, view, @"SOFTWARE\GOG.com\Games", "path", listed);
            }
            // A short path such as "D:\Epic Games" would cover every game in it, so only whole game folders count.
            var known = listed.Where(x => x != null && x.Length > 3 && !roots.Any(r => Inside(r, x))).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); listed.Clear(); listed.AddRange(known);
        }
        static string Line(string file, string name) { try { using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f)) { string l; while ((l = r.ReadLine()) != null) { var m = Regex.Match(l, "^\\s*\"" + name + "\"\\s*:\\s*\"([^\"]*)\""); if (m.Success) return Norm(m.Groups[1].Value.Replace("\\\\", "\\")); } } } catch { } return null; }
        static string Reg(RegistryHive hive, string key, string name) { try { using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Default)) using (var k = b.OpenSubKey(key)) return k == null ? null : k.GetValue(name) as string; } catch { return null; } }
        static void Each(RegistryHive hive, RegistryView view, string key, string name, List<string> to) { try { using (var b = RegistryKey.OpenBaseKey(hive, view)) using (var k = b.OpenSubKey(key)) if (k != null) foreach (var n in k.GetSubKeyNames()) try { using (var s = k.OpenSubKey(n)) if (s != null) to.Add(Norm(s.GetValue(name) as string)); } catch { } } catch { } }

        // ---- Self-tests. They make a few small files in the temporary folder and change nothing else.
        static void Make(string file, int bytes) { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllBytes(file, new byte[bytes]); File.SetLastWriteTime(file, new DateTime(2025, 5, 4, 12, 0, 0)); }
        public static string SelfTest()
        {
            var o = new List<string>(); int bad = 0; Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); };
            var root = Path.Combine(Verdicts.TestFolder("folders"), "Epic Games"); Make(Path.Combine(root, @"Old Game\data\big.pak"), 3 << 20); Make(Path.Combine(root, @"Old Game\game.exe"), 1 << 20); Make(Path.Combine(root, @"Small Game\a.bin"), 1 << 10); Make(Path.Combine(root, @"Listed Game\bin\a.bin"), 5 << 20);
            var got = new List<Folder>(); Find(new[] { root }, new List<string> { Path.Combine(root, "listed game") }, 4 << 20, () => false, got.Add); check(got.Count == 1 && got[0].Dir.EndsWith("Old Game") && got[0].Size == 4 << 20 && got[0].Changed.Year == 2025, "only the big unlisted folder, with its size and date");
            got.Clear(); Find(new[] { root }, new List<string> { Path.Combine(root, @"Listed Game\bin"), Path.Combine(root, @"Old Game") }, 4 << 20, () => false, got.Add); check(got.Count == 0, "a game inside a folder counts as listed"); got.Clear(); Find(new[] { root, root + "x" }, new List<string>(), 1, () => true, got.Add); check(got.Count == 0, "stops at once when told to");
            // A file 400 letters deep, made and taken away again by its exact name.
            var deep = Path.Combine(Verdicts.TestFolder("deep")); var steps = new List<string>(); var at = Sizes.Deep(deep); long plain = 0, all = 0; try { for (int i = 0; i < 8; i++) { at += "\\" + new string((char)('a' + i), 50); Directory.CreateDirectory(at); steps.Add(at); } File.WriteAllBytes(at + "\\deep.bin", new byte[70000]); File.WriteAllBytes(Path.Combine(deep, "top.bin"), new byte[1000]); all = Sizes.Scan(deep, () => false); plain = new FileInfo(Path.Combine(deep, "top.bin")).Length; }
            catch (Exception e) { o.Add("note  " + e.Message); } finally { try { if (steps.Count > 0) File.Delete(steps.Last() + "\\deep.bin"); for (int i = steps.Count - 1; i >= 0; i--) Directory.Delete(steps[i]); } catch (Exception e) { o.Add("note  " + e.Message); } }
            check(all == plain + 70000, "a file " + (at.Length + 5) + " letters deep is counted: " + all + " bytes"); check(!Directory.Exists(steps.Count > 0 ? steps[0] : deep + "x"), "the deep test folder is gone again");
            check(StorageView.Why("XDefiant") == "XDefiant's servers closed on " + Aura.Closing.Day(new DateTime(2025, 6, 3)) + ". No launcher lists this folder" && StorageView.Why("XDefiant Old") == "No launcher lists this folder" && StorageView.Why("FINAL FANTASY XIV Online") == "No launcher lists this folder", StorageView.Why("XDefiant"));
            check(Sizes.Known(new Game("x") { InstallSize = 5000 }, deep) == 5000, "Playnite's own size comes first");
            var roots = new List<string>(); var listed = new List<string>(); Known(new[] { "D:/Test Game/", null, "" }, roots, listed); check(listed.Contains(@"D:\Test Game") && !listed.Contains(null), roots.Count + " launcher folders, " + listed.Count + " listed game folders");
            return (bad == 0 ? "FOLDERS: all passed" : "FOLDERS: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
        public static string ShowTest() { SelfTest(); TestRoot = Path.Combine(Verdicts.TestFolder("folders"), "Epic Games"); TestLimit = 4 << 20; return "the test folders now count on the Storage page, limit 4 MB for them"; }
        public static string SlowTest() { TestRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows); TestLimit = long.MaxValue; return "a slow folder to measure, so the page can be left half way"; }
        public static string MeasureAll() { Sizes.Forget = true; StorageView.Built = 0; return "every game will be measured"; }
        public static string Rebuilt() { return "list built " + StorageView.Built + " times"; }
        public static string Scanning() { return Sizes.Running + " scans running"; }
    }

    public class StorageView : UserControl
    {
        class Item { public Game G; public string Dir; public long Size; public bool Waiting, Server; public TextBlock Label; }
        class Space { public long All, Free; }
        static readonly string[] Orders = { "Suggested to clear", "Largest", "Longest since played" }; static int order = -1;      // -1 until the page has seen how full the drives are
        readonly IPlayniteAPI api; readonly StackPanel page = new StackPanel { Margin = new Thickness(28, 44, 28, 36) }, top = new StackPanel(), list = new StackPanel(); readonly DispatcherTimer later;
        List<Item> items = new List<Item>(); List<Unlisted.Folder> extra = new List<Unlisted.Folder>(); Dictionary<string, Space> drives = new Dictionary<string, Space>(); FrameworkElement chips; bool roomy; WrapPanel note; int run; volatile bool closed; TextBlock line; readonly StackPanel more = new StackPanel(); internal static int Built;

        public StorageView(IPlayniteAPI a)
        {
            api = a; Focusable = false; Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = page, Focusable = false };
            page.Children.Add(top); page.Children.Add(list); page.Children.Add(more);
            later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) }; later.Tick += (s, e) => { later.Stop(); Safe(Load); };
            Loaded += (s, e) => { closed = false; api.Database.Games.ItemCollectionChanged -= Col; api.Database.Games.ItemCollectionChanged += Col; api.Database.Games.ItemUpdated -= Upd; api.Database.Games.ItemUpdated += Upd; Safe(Load); };
            Unloaded += (s, e) => { closed = true; later.Stop(); api.Database.Games.ItemUpdated -= Upd; api.Database.Games.ItemCollectionChanged -= Col; };
        }
        void Upd(object s, ItemUpdatedEventArgs<Game> e) { if (e.UpdatedItems.Any(u => u.OldData.IsInstalled != u.NewData.IsInstalled || u.OldData.InstallDirectory != u.NewData.InstallDirectory)) Soon(); }
        void Col(object s, ItemCollectionChangedEventArgs<Game> e) { Soon(); }
        void Soon() { Dispatcher.BeginInvoke(new Action(() => { if (closed) return; later.Stop(); later.Start(); })); }
        static void Safe(Action a) { try { a(); } catch (Exception e) { Plugin.Log.Error(e, "storage page"); } }

        void Load()
        {
            int mine = ++run; var games = api.Database.Games.Where(g => g.IsInstalled && !string.IsNullOrEmpty(g.Name)).OrderBy(g => g.Hidden).ToList();
            var t = new Thread(() =>
            {
                Sizes.Quiet(); var found = new List<Item>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Func<bool> stop = () => closed || mine != run;
                try
                {
                    foreach (var g in games)
                    {
                        var dir = Sizes.Folder(g); if (dir != null ? !seen.Add(dir) : g.Hidden) continue;                          // add-ons share the main game's folder: count it once
                        var n = Sizes.Known(g, dir); found.Add(new Item { G = g, Dir = dir, Size = Math.Max(0, n), Waiting = n < 0 && dir != null, Server = Server.IsMatch(g.Name) });
                    }
                    var room = new Dictionary<string, Space>(); foreach (var r in found.Where(i => i.Dir != null).Select(i => Root(i.Dir)).Distinct()) try { var d = new DriveInfo(r); if (d.IsReady) room[r] = new Space { All = d.TotalSize, Free = d.TotalFreeSpace }; } catch { }
                    Dispatcher.BeginInvoke(new Action(() => { if (!closed && mine == run) drives = room; })); Show(mine, found);
                    // Each size is filled in where it stands; the list is put in order once, when all are known.
                    var wait = found.Where(x => x.Waiting).ToList(); foreach (var x in wait) { var i = x; var n = Sizes.Scan(i.Dir, stop); if (stop()) return; i.Size = Math.Max(0, n); i.Waiting = false; Dispatcher.BeginInvoke(new Action(() => { if (closed || mine != run) return; Safe(() => { if (i.Label != null) Say(i); if (line != null) line.Text = Sum(); }); })); }
                    if (wait.Count > 0) Show(mine, found);
                    var roots = new List<string>(); var listed = new List<string>(); Unlisted.Known(games.Select(g => g.InstallDirectory), roots, listed); if (stop()) return; var big = new List<Unlisted.Folder>();
                    Action<Unlisted.Folder> add = f => { big.Add(f); }; Unlisted.Find(roots, listed, Unlisted.Limit, stop, add); if (Unlisted.TestRoot != null) Unlisted.Find(new[] { Unlisted.TestRoot }, listed, Unlisted.TestLimit, stop, add); if (stop()) return;
                    Dispatcher.BeginInvoke(new Action(() => { if (closed || mine != run) return; extra = big.OrderByDescending(f => f.Size).ToList(); Safe(More); }));
                }
                catch (Exception e) { Plugin.Log.Error(e, "sizes"); }
            }) { IsBackground = true }; t.Start();
        }
        void Show(int mine, List<Item> found) { Dispatcher.BeginInvoke(new Action(() => { if (closed || mine != run) return; items = found; Safe(Fill); })); }

        static double Days(Game g) { return g.LastActivity == null ? -1 : (DateTime.Now - g.LastActivity.Value).TotalDays; }
        static readonly Regex Server = new Regex(@"\bdedicated server\b", RegexOptions.IgnoreCase);
        static string Root(string dir) { return Path.GetPathRoot(dir).ToUpperInvariant(); }
        // Big and long untouched first; games with many hours are kept longer. Games without a play record rank lower than ones known to be idle, since some launchers don't share it.
        static double Worth(Item i) { var d = Days(i.G); return i.Size * (d < 0 ? 0.5 : d < 14 ? 0.02 : Math.Min(4, d / 180)) / (1 + Math.Log10(1 + i.G.Playtime / 3600.0)); }

        static void Say(Item i) { i.Label.Text = i.Waiting ? "Measuring\u2026" : i.Size > 0 ? Sizes.Text(i.Size) : "Size unknown"; i.Label.FontSize = i.Size > 0 ? 18 : 13.5; }
        string Sum()
        {
            int servers = items.Count(i => i.Server), real = items.Count - servers;
            return real + (real == 1 ? " installed game" : " installed games") + (servers == 0 ? "" : servers == 1 ? " and a server" : " and " + servers + " servers") + "   \u00B7   " + Sizes.Text(items.Sum(i => i.Size)) + (items.Any(i => i.Waiting) ? "   \u00B7   still measuring\u2026" : "");
        }
        void Fill()
        {
            Built++; top.Children.Clear(); list.Children.Clear(); if (drives.Count > 0 || items.Count > 0) Order();
            var head = new DockPanel { Margin = new Thickness(2, 0, 0, 16), LastChildFill = false }; head.Children.Add(Ui.Text("Storage", "TextBrush", 26, true));
            var sum = line = Ui.Text(Sum(), "TextBrushDarker", 14, false); sum.Margin = new Thickness(18, 0, 0, 4); sum.VerticalAlignment = VerticalAlignment.Bottom; head.Children.Add(sum); top.Children.Add(head);
            if (items.Count == 0) { if (chips != null) chips.Visibility = Visibility.Collapsed; list.Children.Add(Ui.Text("No installed games found.", "TextBrushDarker", 16, false)); return; } if (chips != null) chips.Visibility = Visibility.Visible;

            var bars = new UniformGridRow(); foreach (var d in items.Where(i => i.Dir != null).GroupBy(i => Root(i.Dir)).OrderByDescending(x => x.Sum(i => i.Size))) { var c = Drive(d.Key, d.Sum(i => i.Size)); if (c != null) bars.Children.Add(c); }
            top.Children.Add(bars);
            note = new WrapPanel { Margin = new Thickness(2, 4, 0, 12) }; top.Children.Add(note); if (Plenty) note.Children.Add(Ui.Text("Plenty of room. Nothing needs clearing.", "GlyphBrush", 15, true));
            var idle = items.Where(i => !Plenty && !i.Server && Days(i.G) >= 90 && i.Size > 0).ToList(); if (idle.Count > 0) { var t = Ui.Text(Sizes.Text(idle.Sum(i => i.Size)) + " is in " + idle.Count + (idle.Count == 1 ? " game" : " games") + " you haven't played in 3 months or more", "GlyphBrush", 15, true); t.TextWrapping = TextWrapping.Wrap; note.Children.Add(t); } note.Tag = note.Children.Count; Point();

            var sorted = order == 1 ? items.OrderByDescending(i => i.Size) : order == 2 ? items.OrderByDescending(i => i.G.LastActivity != null).ThenBy(i => i.G.LastActivity).ThenByDescending(i => i.Size) : items.OrderByDescending(i => i.Server).ThenByDescending(Worth);
            long max = Math.Max(1, items.Max(i => i.Size)); foreach (var i in sorted) list.Children.Add(Row(i, max));
        }
        bool Plenty { get { return drives.Count > 0 && drives.Values.All(d => d.Free > d.All / 4); } }
        // With lots of room there is nothing to suggest, so the page starts with the biggest games. A choice lasts until Playnite closes.
        void Order()
        {
            // "Suggested to clear" only shows when a drive is getting full.
            if (chips != null && roomy == Plenty) return; if (chips != null) page.Children.Remove(chips); roomy = Plenty; int skip = roomy ? 1 : 0; if (order < skip) order = skip;
            chips = HomeView.Chips("Show", "AuraStorage", Orders.Skip(skip).ToArray(), order - skip, i => { order = i + skip; Fill(); }); chips.Margin = new Thickness(2, 4, 0, 14); page.Children.Insert(1, chips);
        }
        // Says at the top that there is something at the bottom of the page.
        void Point()
        {
            if (note == null) return; int own = (int)note.Tag; while (note.Children.Count > own) note.Children.RemoveAt(own); var there = extra.Where(f => Directory.Exists(f.Dir)).ToList(); if (there.Count == 0) return;
            var t = Ui.Text((own > 0 ? "   \u00B7   " : "") + there.Count + (there.Count == 1 ? " folder" : " folders") + " no launcher lists, " + Sizes.Text(there.Sum(f => f.Size)) + ".", "TextBrush", 15, false); t.VerticalAlignment = VerticalAlignment.Center; note.Children.Add(t);
            var see = Ui.Quiet(null, there.Count == 1 ? "See it" : "See them", "See the folders no launcher lists", () => { var s = (ScrollViewer)Content; s.ScrollToVerticalOffset(more.TransformToAncestor(page).Transform(new System.Windows.Point()).Y); }); see.SetResourceReference(Control.ForegroundProperty, "GlyphBrush"); see.FontSize = 15; see.Padding = new Thickness(7, 1, 7, 2); see.Margin = new Thickness(3, -3, 0, -3); see.VerticalAlignment = VerticalAlignment.Center; note.Children.Add(see);
        }
        // Known only by a folder's exact name, for games whose servers have closed.
        internal static string Why(string folder) { var c = Aura.Closed.Find(new Game(folder)); return (c != null && c.Gone && c.Checked && !c.MonthOnly ? folder + "'s servers closed on " + Aura.Closing.Day(c.Date) + ". " : "") + "No launcher lists this folder"; }
        void More()
        {
            Point(); more.Children.Clear(); var there = extra.Where(f => Directory.Exists(f.Dir)).ToList(); if (there.Count == 0) return; var h = Ui.Text("Folders no launcher lists", "TextBrush", 19, true); h.Margin = new Thickness(2, 26, 0, 2); more.Children.Add(h);
            var n = Ui.Text("These sit in your launchers' game folders, but no launcher shows them as installed. You may still use them, so have a look first.", "TextBrushDarker", 13, false); n.TextWrapping = TextWrapping.Wrap; n.Margin = new Thickness(2, 0, 0, 12); more.Children.Add(n);
            foreach (var x in there)
            {
                var f = x; var d = new DockPanel(); var open = Ui.Pill("Open folder", false, 13.5, new Thickness(14, 6, 14, 7), () => { if (Directory.Exists(f.Dir)) System.Diagnostics.Process.Start("explorer.exe", "\"" + f.Dir + "\""); }); AutomationProperties.SetName(open, "Open folder " + Path.GetFileName(f.Dir)); open.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(open, Dock.Right); d.Children.Add(open);
                var size = Ui.Text(Sizes.Text(f.Size), "TextBrush", 18, true); size.Width = 118; size.TextAlignment = TextAlignment.Right; size.VerticalAlignment = VerticalAlignment.Center; size.Margin = new Thickness(16, 0, 22, 0); DockPanel.SetDock(size, Dock.Right); d.Children.Add(size);
                var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; mid.Children.Add(Ui.Text(Path.GetFileName(f.Dir), "TextBrush", 15.5, true)); var sub = Ui.Text(Why(Path.GetFileName(f.Dir)) + "   \u00B7   " + (f.Changed > DateTime.MinValue ? "Last changed " + HomeView.Ago(f.Changed) + "   \u00B7   " : "") + f.Dir, "TextBrushDarker", 13, false); sub.ToolTip = f.Dir; sub.Margin = new Thickness(0, 2, 0, 0); mid.Children.Add(sub); d.Children.Add(mid);
                more.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Ui.Rgba(0x12, 255, 255, 255), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 8), Child = d });
            }
        }
        class UniformGridRow : System.Windows.Controls.Primitives.UniformGrid { public UniformGridRow() { Rows = 1; Margin = new Thickness(-8, 0, -8, 14); } }

        FrameworkElement Drive(string root, long games)
        {
            Space sp; if (!drives.TryGetValue(root, out sp)) return null; long all = sp.All, free = sp.Free;
            long used = all - free, other = Math.Max(0, used - games); games = Math.Min(games, used); var s = new StackPanel();
            var h = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 12) }; h.Children.Add(Ui.Text("Drive " + root.TrimEnd('\\'), "TextBrush", 16, true)); var f = Ui.Text(Sizes.Text(free) + " free of " + Sizes.Text(all), "TextBrushDarker", 13.5, false); f.VerticalAlignment = VerticalAlignment.Bottom; DockPanel.SetDock(f, Dock.Right); h.Children.Add(f); s.Children.Add(h);
            var bar = new Grid { Height = 12 }; bar.SizeChanged += (o, e) => bar.Clip = new RectangleGeometry(new Rect(0, 0, bar.ActualWidth, bar.ActualHeight), 6, 6);
            foreach (var part in new[] { games, other, free }) bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, part), GridUnitType.Star) });
            var a = new Border(); Ui.Accent(a, Border.BackgroundProperty); var b = new Border { Background = Ui.Rgba(0x59, 255, 255, 255) }; var c = new Border { Background = Ui.Rgba(0x17, 255, 255, 255) }; Grid.SetColumn(b, 1); Grid.SetColumn(c, 2); bar.Children.Add(a); bar.Children.Add(b); bar.Children.Add(c); s.Children.Add(bar);
            var k = Ui.Text("Games " + Sizes.Text(games) + "   \u00B7   Everything else " + Sizes.Text(other), "TextBrushDarker", 13, false); k.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(k);
            return new Border { CornerRadius = new CornerRadius(16), Background = Ui.Glass, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1), Padding = new Thickness(20, 16, 20, 16), Margin = new Thickness(8, 0, 8, 0), Child = s };
        }

        FrameworkElement Row(Item i, long max)
        {
            var g = i.G; var d = new DockPanel(); var art = HomeView.Art(HomeView.PathOf(api, g.CoverImage), 48, 64, 7); art.Margin = new Thickness(0, 0, 16, 0); d.Children.Add(art);
            var act = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(act, Dock.Right);
            var det = Ui.Pill("Details", false, 13.5, new Thickness(14, 6, 14, 7), () => { api.MainView.SwitchToLibraryView(); api.MainView.SelectGame(g.Id); }); AutomationProperties.SetName(det, "Details for " + g.Name); act.Children.Add(det);
            if (g.PluginId != Guid.Empty) { var un = Ui.Pill("Uninstall", false, 13.5, new Thickness(14, 6, 14, 7), () => Remove(i)); AutomationProperties.SetName(un, "Uninstall " + g.Name); un.Margin = new Thickness(8, 0, 0, 0); act.Children.Add(un); } d.Children.Add(act);
            var size = i.Label = Ui.Text("", "TextBrush", 18, true); Say(i); size.Width = 118; size.TextAlignment = TextAlignment.Right; size.VerticalAlignment = VerticalAlignment.Center; size.Margin = new Thickness(16, 0, 22, 0); DockPanel.SetDock(size, Dock.Right); d.Children.Add(size);
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; mid.Children.Add(Ui.Text(g.Name, "TextBrush", 15.5, true));
            var bits = new List<string>(); if (i.Server) bits.Add("Server, not a game"); if (g.Source != null) bits.Add(g.Source.Name); if (i.Dir != null) bits.Add("Drive " + Root(i.Dir).TrimEnd('\\')); bits.Add(g.LastActivity != null ? "Last played " + HomeView.Ago(g.LastActivity.Value) : g.Playtime > 0 ? HomeView.Played(g.Playtime) : "No play record");
            var sub = Ui.Text(string.Join("   \u00B7   ", bits), "TextBrushDarker", 13, false); sub.Margin = new Thickness(0, 2, 0, 7); mid.Children.Add(sub);
            var bar = new Grid { Height = 5 }; double part = Math.Max(0.004, i.Size / (double)max); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(part, GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 1 - part), GridUnitType.Star) });
            var back = new Border { CornerRadius = new CornerRadius(2.5), Background = Ui.Rgba(0x14, 255, 255, 255) }; Grid.SetColumnSpan(back, 2); bar.Children.Add(back); if (i.Size > 0) { var fill = new Border { CornerRadius = new CornerRadius(2.5) }; Ui.Accent(fill, Border.BackgroundProperty); bar.Children.Add(fill); } mid.Children.Add(bar); d.Children.Add(mid);
            return new Border { CornerRadius = new CornerRadius(14), Background = Ui.Rgba(0x12, 255, 255, 255), Padding = new Thickness(12, 10, 16, 10), Margin = new Thickness(0, 0, 0, 8), Child = d };
        }
        void Remove(Item i)
        {
            var g = api.Database.Games.Get(i.G.Id); if (g == null || !g.IsInstalled) { Safe(Load); return; }
            if (g.IsRunning) { api.Dialogs.ShowMessage(g.Name + " is running. Close it first.", "Storage"); return; }
            var text = "Uninstall " + g.Name + "?" + (i.Size > 0 ? "\n\nThis frees about " + Sizes.Text(i.Size) + "." : "") + "\n\nYou'll still own it and can install it again later. " + (g.Source != null ? g.Source.Name : "Its launcher") + " does the removal. Saves that aren't backed up online could be lost.";
            if (api.Dialogs.ShowMessage(text, "Storage", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes) api.UninstallGame(g.Id);
        }
    }
}
