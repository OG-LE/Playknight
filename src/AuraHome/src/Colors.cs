// Colors that follow the game: takes two hues from the cover and fades the Aura Glass accents and background glow to them.
// Everything is set on the main window only, so removing it brings the theme's own colors straight back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace AuraHome
{
    public class Palette
    {
        public Color Glyph, AccentA, AccentB, GlowA, GlowB, GlowC;
        public static readonly Color Ink = Color.FromRgb(0x07, 0x10, 0x1C);           // text on accent buttons
        public static readonly Palette Default = new Palette { Glyph = C(0x7CC4FF), AccentA = C(0x8FD0FF), AccentB = C(0xB9A6FF), GlowA = C(0x306FB0), GlowB = C(0x7A4FC0), GlowC = C(0x319A86) };
        static Color C(int x) { return Color.FromRgb((byte)(x >> 16), (byte)(x >> 8), (byte)x); }
        static double Lin(byte b) { var c = b / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        public static double Lum(Color c) { return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B); }
        public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
        static Color Hsl(double h, double s, double l)
        {
            h = ((h % 360) + 360) % 360; double a = s * Math.Min(l, 1 - l); Func<double, byte> f = n => { double k = (n + h / 30) % 12; return (byte)Math.Round(255 * (l - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); };
            return Color.FromRgb(f(0), f(8), f(4));
        }
        static Color Light(double h, double s) { double l = 0.66; var c = Hsl(h, s, l); while (Contrast(c, Ink) < 8.5 && l < 0.92) { l += 0.01; c = Hsl(h, s, l); } return c; }   // readable as text and under dark text
        static Color Deep(double h, double s) { double l = 0.46; var c = Hsl(h, s, l); while (Lum(c) > 0.17 && l > 0.1) { l -= 0.01; c = Hsl(h, s, l); } return c; }                // never bright enough to wash out text
        static double Gap(double a, double b) { var d = Math.Abs(a - b) % 360; return d > 180 ? 360 - d : d; }

        public static Palette From(string path)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = 60;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b.StreamSource = f; b.EndInit(); }
            var img = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0); int w = img.PixelWidth, h = img.PixelHeight; var px = new byte[w * h * 4]; img.CopyPixels(px, w * 4, 0);
            var bins = new double[36]; double colour = 0; int n = w * h;
            for (int i = 0; i < px.Length; i += 4)
            {
                double bl = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0, mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl)), d = mx - mn; if (d < 0.08) continue;
                double hue = mx == r ? 60 * (((g - bl) / d) % 6) : mx == g ? 60 * ((bl - r) / d + 2) : 60 * ((r - g) / d + 4); if (hue < 0) hue += 360;
                bins[(int)(hue / 10) % 36] += d * d; colour += d;                          // vivid areas count most
            }
            colour /= n; if (colour < 0.035) return new Palette { Glyph = Light(212, 0.28), AccentA = Light(212, 0.3), AccentB = Light(230, 0.18), GlowA = Deep(212, 0.2), GlowB = Deep(230, 0.18), GlowC = Deep(200, 0.15) };   // black-and-white cover: cool silver
            Func<int, double> near = i => bins[i] + 0.6 * (bins[(i + 1) % 36] + bins[(i + 35) % 36]);
            int one = Enumerable.Range(0, 36).OrderByDescending(near).First(); double h1 = Centre(bins, one), h2 = h1 + 32;
            var other = Enumerable.Range(0, 36).Where(i => Gap(i * 10 + 5, h1) >= 40).OrderByDescending(near).First(); if (near(other) > 0.18 * near(one)) h2 = Centre(bins, other);
            double s = Math.Min(0.92, 0.55 + colour * 1.4), gs = Math.Min(0.72, 0.4 + colour);
            return new Palette { Glyph = Light(h1, s), AccentA = Light(h1, s), AccentB = Light(h2, s * 0.9), GlowA = Deep(h1, gs), GlowB = Deep(h2, gs), GlowC = Deep(h1 - 18, gs * 0.8) };
        }
        static double Centre(double[] b, int i) { double l = b[(i + 35) % 36], m = b[i], r = b[(i + 1) % 36], t = l + m + r; return t <= 0 ? i * 10 + 5 : i * 10 + 5 + 10 * (r - l) / t; }
    }

    public static class Colors
    {
        static Window win; static SolidColorBrush glyph, high, hover; static GradientStop a, b; static readonly GradientStop[] glow = new GradientStop[6]; static readonly Dictionary<string, Palette> cache = new Dictionary<string, Palette>(); static volatile string want; static System.Windows.Threading.DispatcherTimer settle; static Color link;
        const string GlyphKey = "GlyphBrush", HighKey = "HighlightGlyphBrush", HoverKey = "HoverBrush", AccentKey = "AuraAccentBrush", BackKey = "WindowBackgourndBrush", LinkKey = "GlyphColor";      // Playnite spells it that way
        public static bool Supported { get { return Application.Current.TryFindResource(AccentKey) != null; } }

        public static void Show(string cover)
        {
            if (!Supported) return; want = cover ?? ""; Palette p; if (cover == null) { Apply(Palette.Default); return; } if (cache.TryGetValue(cover, out p)) { Apply(p); return; }
            var ui = Application.Current.Dispatcher;
            Task.Factory.StartNew(() => { if (want != cover) return; Palette q; try { q = Palette.From(cover); } catch (Exception e) { Plugin.Log.Warn("colors skipped: " + e.Message); q = Palette.Default; } ui.BeginInvoke(new Action(() => { cache[cover] = q; if (want == cover) Apply(q); })); });
        }
        public static void Off()
        {
            want = null; if (settle != null) settle.Stop(); if (win == null) return; foreach (var k in new[] { GlyphKey, HighKey, HoverKey, AccentKey, BackKey, LinkKey }) win.Resources.Remove(k); win = null;
        }
        static Color With(Color c, byte alpha) { return Color.FromArgb(alpha, c.R, c.G, c.B); }
        static bool Ready()
        {
            if (win != null) return true; var w = Application.Current.MainWindow; if (w == null) return false; var d = Palette.Default;
            glyph = new SolidColorBrush(d.Glyph); high = new SolidColorBrush(With(d.Glyph, 0x38)); hover = new SolidColorBrush(With(d.Glyph, 0x38)); a = new GradientStop(d.AccentA, 0); b = new GradientStop(d.AccentB, 1);
            var accent = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; accent.GradientStops.Add(a); accent.GradientStops.Add(b);
            var g = new DrawingGroup(); var all = new RectangleGeometry(new Rect(0, 0, 100, 100)); g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x17)), null, all));
            Glow(g, all, 0, d.GlowA, 0x66, 0.1, -0.05, 0.65, 0.75); Glow(g, all, 2, d.GlowB, 0x4D, 0.95, 0, 0.55, 0.7); Glow(g, all, 4, d.GlowC, 0x33, 0.55, 1.1, 0.6, 0.5);      // same shapes as the theme
            foreach (var x in new[] { glyph, high, hover }) Hold(x, SolidColorBrush.ColorProperty); foreach (var x in glow.Concat(new[] { a, b })) Hold(x, GradientStop.ColorProperty);
            var r = w.Resources; r[GlyphKey] = glyph; r[HighKey] = high; r[HoverKey] = hover; r[AccentKey] = accent; r[BackKey] = new DrawingBrush(g) { Stretch = Stretch.Fill }; win = w; return true;
        }
        static void Glow(DrawingGroup g, Geometry all, int i, Color c, byte alpha, double x, double y, double rx, double ry)
        {
            glow[i] = new GradientStop(With(c, alpha), 0); glow[i + 1] = new GradientStop(With(c, 0), 1); var q = new RadialGradientBrush { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = rx, RadiusY = ry }; q.GradientStops.Add(glow[i]); q.GradientStops.Add(glow[i + 1]); g.Children.Add(new GeometryDrawing(q, null, all));
        }
        static bool failed;
        // Runs from Playnite's own message loop, so an error here must never escape.
        static void Apply(Palette p)
        {
            if (failed) return; try { Set(p); } catch (Exception e) { failed = true; Plugin.Log.Error(e, "colors switched off until restart"); try { Off(); } catch { } }
        }
        static void Set(Palette p)
        {
            if (!Ready()) return; link = p.Glyph; if (settle == null) { settle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; settle.Tick += (s, e) => { settle.Stop(); Links(); }; } settle.Stop(); settle.Start();
            Fade(glyph, SolidColorBrush.ColorProperty, p.Glyph); Fade(high, SolidColorBrush.ColorProperty, With(p.Glyph, 0x38)); Fade(hover, SolidColorBrush.ColorProperty, With(p.Glyph, 0x38)); Fade(a, GradientStop.ColorProperty, p.AccentA); Fade(b, GradientStop.ColorProperty, p.AccentB);
            var c = new[] { p.GlowA, p.GlowB, p.GlowC }; var al = new byte[] { 0x66, 0x4D, 0x33 }; for (int i = 0; i < 3; i++) { Fade(glow[2 * i], GradientStop.ColorProperty, With(c[i], al[i])); Fade(glow[2 * i + 1], GradientStop.ColorProperty, With(c[i], 0)); }
        }
        // A new link color makes Playnite lay out the whole game description again, so wait until browsing stops.
        static void Links() { try { if (win != null && !link.Equals(win.Resources[LinkKey])) win.Resources[LinkKey] = link; } catch (Exception e) { Plugin.Log.Error(e, "link color"); } }
        // Styles lock ("freeze") any plain brush they use. One holding an animation can't be locked, so give each one before it is shared.
        static void Hold(Animatable x, DependencyProperty p) { x.BeginAnimation(p, new ColorAnimation((Color)x.GetValue(p), TimeSpan.Zero)); }
        static void Fade(Animatable x, DependencyProperty p, Color to)
        {
            // Follows Windows' "animation effects" switch
            var t = new ColorAnimation(to, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 450 : 0)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; Timeline.SetDesiredFrameRate(t, 30); x.BeginAnimation(p, t);
        }
    }
}
