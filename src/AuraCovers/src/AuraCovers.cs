// Aura Covers: gives visible games with a missing, unreadable or odd-shaped cover one that matches the rest.
// Official Steam art when the title matches exactly, otherwise a card made from the game's own artwork.
// The original is kept, and one menu item puts everything back.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace AuraCovers
{
    public class Fix { public string Name { get; set; } public string Set { get; set; } public string Old { get; set; } public string From { get; set; } public bool Retry { get; set; } }
    public class State { public bool Enabled { get; set; } public Dictionary<Guid, Fix> Fixed { get; set; } public State() { Enabled = true; Fixed = new Dictionary<Guid, Fix>(); } }
    public class Hit { public int id { get; set; } public string name { get; set; } public string type { get; set; } }
    public class Hits { public List<Hit> items { get; set; } }

    public class Plugin : GenericPlugin
    {
        static readonly ILogger Log = LogManager.GetLogger();
        static readonly Guid Steam = new Guid("cb91dfc9-b977-43bf-8e70-55f46e410fab");
        // Steam ids whose stored cover belongs to another game: "Call of Duty" came with the art of Black Ops: Declassified.
        // Changed once, only for Steam's own cover, and never again after the player picks another picture.
        static readonly HashSet<string> WrongArt = new HashSet<string> { "1938090" };
        const int W = 600, H = 800;
        public override Guid Id { get { return new Guid("c7f4b2d8-0a6e-4c35-9d12-5b8e7a41f360"); } }
        readonly string dir, file; State st; bool broken; int busy; volatile bool closing;

        public Plugin(IPlayniteAPI api) : base(api)
        {
            Properties = new GenericPluginProperties { HasSettings = false }; dir = GetPluginUserDataPath(); file = Path.Combine(dir, "state.json");
            if (!File.Exists(file) && !File.Exists(file + ".bak")) { st = new State(); return; }
            foreach (var f in new[] { file, file + ".bak" })
                try { var s = Serialization.FromJsonFile<State>(f); if (s == null || s.Fixed == null) throw new Exception("empty state"); st = s; return; } catch (Exception e) { Log.Error(e, Path.GetFileName(f) + " unreadable"); }
            Log.Error("no readable list of changed covers, paused"); st = new State { Enabled = false }; broken = true;
        }
        void Save() { if (broken) return; Directory.CreateDirectory(dir); var t = file + ".tmp"; var b = Encoding.UTF8.GetBytes(Serialization.ToJson(st, true)); using (var f = File.Create(t)) { f.Write(b, 0, b.Length); f.Flush(true); } if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); File.Copy(file, file + ".bak", true); }
        public override void OnApplicationStarted(OnApplicationStartedEventArgs a) { Start(false); }
        public override void OnApplicationStopped(OnApplicationStoppedEventArgs a) { closing = true; }
        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs a) { Start(false); }
        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs a)
        {
            const string s = "@Aura Covers";
            yield return new MainMenuItem { MenuSection = s, Description = "Fix covers now", Action = x => { if (!broken) { st.Enabled = true; Start(true); } else PlayniteApi.Dialogs.ShowMessage("The saved list of changed covers can't be read, so Aura Covers is paused to protect your originals.", "Aura Covers"); } };
            yield return new MainMenuItem { MenuSection = s, Description = "Which covers were changed?", Action = x => PlayniteApi.Dialogs.ShowMessage(st.Fixed.Count == 0 ? "No covers have been changed." : string.Join("\n", st.Fixed.Values.OrderBy(f => f.Name).Select(f => f.Name + "  \u2013  " + f.From)), "Aura Covers") };
            yield return new MainMenuItem { MenuSection = s, Description = "Put the original covers back and pause", Action = x => Undo() };
        }

        void Start(bool tell)
        {
            if (!st.Enabled || broken) return; if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            var t = new Thread(() => { int n = 0; try { n = Run(tell); } catch (Exception e) { Log.Error(e, "covers"); } finally { busy = 0; } if (tell && !closing) try { Ui(() => PlayniteApi.Dialogs.ShowMessage(n == 0 ? "Every cover already matches." : n + (n == 1 ? " cover" : " covers") + " fixed.", "Aura Covers")); } catch (Exception e) { Log.Error(e, "covers message"); } });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();   // pictures need an STA thread
        }
        static void Ui(Action a) { var app = Application.Current; if (app != null) app.Dispatcher.Invoke(a); }

        int Run(bool asked)
        {
            Thread.Sleep(1500);                                                                  // let the other add-ons finish hiding extras first
            var games = PlayniteApi.Database.Games.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name)).ToList(); int done = 0;
            foreach (var g in games)
            {
                if (!st.Enabled || closing || !asked && Playing()) break;                                    // a game comes first: the rest waits for the next start or library update
                try
                {
                    Fix was; st.Fixed.TryGetValue(g.Id, out was); bool ours = was != null && was.Set == g.CoverImage && FileOf(g.CoverImage) != null;
                    if (ours && !was.Retry) continue; bool wrong = was == null && g.PluginId == Steam && WrongArt.Contains(g.GameId ?? "") && !Needs(g); if (!ours && !wrong && !Needs(g)) continue;
                    bool offline; var img = Official(g, out offline); if (wrong && img == null) continue; if (ours && img == null) { if (!offline) Ui(() => { was.Retry = false; Save(); }); continue; }
                    var from = img != null ? "official art from Steam" : "card made to match"; Save(g, was, ours, img ?? Card(g), from, img == null && offline); done++;
                }
                catch (Exception e) { if (closing) break; Log.Error(e, "cover for " + g.Name); }
            }
            Remember(new HashSet<string>(PlayniteApi.Database.Games.Where(g => g.CoverImage != null).Select(g => g.CoverImage)));
            Log.Info("covers: " + done + " fixed, " + games.Count + " checked"); return done;
        }
        bool Playing() { return PlayniteApi.Database.Games.Any(g => g.IsRunning || g.IsLaunching); }
        string FileOf(string id) { if (string.IsNullOrEmpty(id) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null; var p = PlayniteApi.Database.GetFullFilePath(id); return File.Exists(p) ? p : null; }
        static BitmapSource Read(string path, int width)
        {
            if (path == null) return null;
            try { using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return Read(f, width); } catch { return null; }
        }
        static BitmapSource Read(Stream s, int width)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (width > 0) b.DecodePixelWidth = width; b.StreamSource = s; b.EndInit(); b.Freeze(); return b;
        }
        // Opening every cover costs about a second, so the good ones are remembered by name, size and date.
        Dictionary<string, string> good; bool learned; string GoodFile { get { return Path.Combine(dir, "checked.json"); } }
        void Learn() { if (good != null) return; try { if (File.Exists(GoodFile)) good = Serialization.FromJsonFile<Dictionary<string, string>>(GoodFile); } catch (Exception e) { Log.Warn("checked covers unreadable, looking again: " + e.Message); } if (good == null) good = new Dictionary<string, string>(); }
        void Remember(HashSet<string> used)
        {
            if (!learned) return; learned = false; try { foreach (var k in good.Keys.Where(k => !used.Contains(k)).ToList()) good.Remove(k); Directory.CreateDirectory(dir); File.WriteAllText(GoodFile, Serialization.ToJson(good, false), Encoding.UTF8); } catch (Exception e) { Log.Warn("checked covers not saved: " + e.Message); }
        }
        bool Needs(Game g)
        {
            if (!string.IsNullOrEmpty(g.CoverImage) && g.CoverImage.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return false;
            var path = FileOf(g.CoverImage); if (path == null) return true; Learn(); var f = new FileInfo(path); var mark = f.Length + "|" + f.LastWriteTimeUtc.Ticks; string was; if (good.TryGetValue(g.CoverImage, out was) && was == mark) return false;
            var b = Read(path, 0); if (b == null) return true; var r = (double)b.PixelWidth / b.PixelHeight; if (r < 0.6 || r > 0.85) return true; good[g.CoverImage] = mark; learned = true; return false;
        }

        // ---- official art
        static string Norm(string s)
        {
            s = Regex.Replace(s, @"[\u2122\u00AE\u00A9]", ""); s = Regex.Replace(s, @"(\s+for windows( 10)?|\s*-?\s*windows( 10)? edition|\s{2,}edition|\s*\((pc|windows)\))\s*$", "", RegexOptions.IgnoreCase);
            var o = new StringBuilder(); foreach (var c in s.Normalize(NormalizationForm.FormD)) if (char.IsLetterOrDigit(c)) o.Append(char.ToLowerInvariant(c)); return o.ToString();
        }
        static string Ask(string name) { return Regex.Replace(Regex.Replace(name, @"[\u2122\u00AE\u00A9]", ""), @"(\s+for windows( 10)?|\s*-?\s*windows( 10)? edition|\s{2,}edition)\s*$", "", RegexOptions.IgnoreCase).Trim(); }
        class Web : WebClient { protected override WebRequest GetWebRequest(Uri u) { var r = base.GetWebRequest(u); r.Timeout = 12000; return r; } }
        static byte[] Get(string url, out bool offline)
        {
            offline = false; ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            try { using (var w = new Web()) return w.DownloadData(url); }
            catch (WebException e) { var r = e.Response as HttpWebResponse; offline = r == null || (int)r.StatusCode == 429 || (int)r.StatusCode >= 500; return null; }
        }
        BitmapSource Official(Game g, out bool offline)
        {
            int id = 0; offline = false;
            if (g.PluginId == Steam) int.TryParse(g.GameId, out id);
            else
            {
                Thread.Sleep(1200); var raw = Get("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(Ask(g.Name)), out offline); if (raw == null) return null;
                Hits h; try { h = Serialization.FromJson<Hits>(Encoding.UTF8.GetString(raw)); } catch { return null; }
                var want = Norm(g.Name); var m = h == null || h.items == null ? null : h.items.FirstOrDefault(i => i.name != null && Norm(i.name) == want); if (m != null) id = m.id;
            }
            if (id == 0) return null;
            var pic = Get("https://shared.steamstatic.com/store_item_assets/steam/apps/" + id.ToString(CultureInfo.InvariantCulture) + "/library_600x900_2x.jpg", out offline); if (pic == null) return null;
            try { using (var s = new MemoryStream(pic)) { var b = Read(s, 0); if (b.PixelHeight < b.PixelWidth) return null; return Draw(new Image { Source = b, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); } } catch { return null; }
        }

        // ---- made-to-match card
        static BitmapSource Draw(UIElement child)
        {
            var root = new Grid { Width = W, Height = H, ClipToBounds = true }; RenderOptions.SetBitmapScalingMode(root, BitmapScalingMode.HighQuality); root.Children.Add(child);
            root.Measure(new Size(W, H)); root.Arrange(new Rect(0, 0, W, H)); root.UpdateLayout(); var b = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); b.Render(root); b.Freeze(); return b;
        }
        static Color Hue(double h, double s, double v)
        {
            Func<double, byte> f = n => { var k = (n + h / 60) % 6; return (byte)(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); }; return Color.FromRgb(f(5), f(3), f(1));
        }
        BitmapSource Card(Game g)
        {
            var root = new Grid(); int seed = 17; foreach (var c in g.Name) seed = unchecked(seed * 31 + c); double hue = 190 + Math.Abs(seed % 120);       // blues to violets, like the theme
            root.Children.Add(new Border { Background = new LinearGradientBrush(Hue(hue, 0.62, 0.46), Hue(hue + 40, 0.7, 0.13), 62) });
            var glow = new RadialGradientBrush(Color.FromArgb(0x70, 0x8E, 0xD0, 0xFF), Color.FromArgb(0, 0x8E, 0xD0, 0xFF)) { Center = new Point(0.85, 0.08), GradientOrigin = new Point(0.85, 0.08), RadiusX = 0.9, RadiusY = 0.6 }; root.Children.Add(new Border { Background = glow });
            var art = Read(FileOf(g.BackgroundImage), 1600);
            if (art != null && art.PixelWidth > 700) root.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            else { var old = Read(FileOf(g.CoverImage), 0); if (old != null) root.Children.Add(new Image { Source = old, Stretch = Stretch.Uniform, MaxWidth = 420, MaxHeight = 380, Margin = new Thickness(0, 0, 0, 170), Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 8, Opacity = 0.5 } }); }
            var fade = new LinearGradientBrush { StartPoint = new Point(0, 1), EndPoint = new Point(0, 0) }; fade.GradientStops.Add(new GradientStop(Color.FromArgb(0xF2, 0x0B, 0x0F, 0x17), 0)); fade.GradientStops.Add(new GradientStop(Color.FromArgb(0xB0, 0x0B, 0x0F, 0x17), 0.3)); fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0x0B, 0x0F, 0x17), 0.7)); root.Children.Add(new Border { Background = fade });
            var t = new TextBlock { Text = Ask(g.Name), FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"), FontWeight = FontWeights.Bold, Foreground = Brushes.White, FontSize = 66, LineHeight = 72, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextWrapping = TextWrapping.Wrap };
            for (; ; ) { double longest = t.Text.Split(' ').Max(w => { var x = new TextBlock { Text = w, FontFamily = t.FontFamily, FontWeight = t.FontWeight, FontSize = t.FontSize }; x.Measure(new Size(9999, 9999)); return x.DesiredSize.Width; }); t.Measure(new Size(504, 9999)); if ((longest <= 504 && t.DesiredSize.Height <= 300) || t.FontSize <= 30) break; t.FontSize -= 4; t.LineHeight = t.FontSize * 1.1; }
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(48, 0, 48, 52) }; s.Children.Add(new Border { Width = 72, Height = 7, CornerRadius = new CornerRadius(3.5), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 22), Background = new LinearGradientBrush(Color.FromRgb(0x8E, 0xD0, 0xFF), Color.FromRgb(0xB9, 0xA5, 0xFF), 0) }); s.Children.Add(t); root.Children.Add(s);
            return Draw(root);
        }

        // ---- saving and undo. Playnite deletes the old picture when a cover changes, so copy it first.
        void Save(Game g, Fix was, bool ours, BitmapSource img, string from, bool retry)
        {
            Directory.CreateDirectory(dir); bool mine = was != null && was.Set == g.CoverImage; string old = mine ? was.Old : null; var cur = FileOf(g.CoverImage);       // still our picture, even if its file is gone: the first original stays the original
            if (!mine && cur != null) { var keep = Path.Combine(dir, "originals"); Directory.CreateDirectory(keep); old = Path.Combine(keep, g.Id + Path.GetExtension(cur)); File.Copy(cur, old, true); }
            var tmp = Path.Combine(dir, "new-" + g.Id + ".jpg"); var enc = new JpegBitmapEncoder { QualityLevel = 92 }; enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(img, PixelFormats.Bgr24, null, 0))); using (var f = File.Create(tmp)) enc.Save(f);
            try
            {
                Ui(() =>
                {
                    if (closing || !st.Enabled) return;                                       // undo may have been chosen while this was drawn
                    var live = PlayniteApi.Database.Games.Get(g.Id); if (live == null) return; var id = PlayniteApi.Database.AddFile(tmp, live.Id); if (string.IsNullOrEmpty(id)) throw new Exception("picture not stored");
                    st.Fixed[live.Id] = new Fix { Name = live.Name, Set = id, Old = old, From = from, Retry = retry }; Save(); live.CoverImage = id; PlayniteApi.Database.Games.Update(live);
                });
            }
            finally { File.Delete(tmp); }
        }
        void Undo()
        {
            if (broken) return; st.Enabled = false; int n = 0; try { Save(); } catch (Exception e) { Log.Error(e, "save"); }
            foreach (var p in st.Fixed.ToList())
            {
                try
                {
                    var g = PlayniteApi.Database.Games.Get(p.Key);
                    if (g != null && g.CoverImage == p.Value.Set) { if (p.Value.Old != null && !File.Exists(p.Value.Old)) { Log.Warn("original missing for " + g.Name); continue; } g.CoverImage = p.Value.Old == null ? null : PlayniteApi.Database.AddFile(p.Value.Old, g.Id); PlayniteApi.Database.Games.Update(g); n++; }
                    st.Fixed.Remove(p.Key);
                }
                catch (Exception e) { Log.Error(e, "restore " + p.Value.Name); }
            }
            try { Save(); } catch (Exception e) { Log.Error(e, "save"); } Log.Info("restored " + n); PlayniteApi.Dialogs.ShowMessage(n + " covers put back. Aura Covers is paused until you choose \u201CFix covers now\u201D.", "Aura Covers");
        }
    }
}
