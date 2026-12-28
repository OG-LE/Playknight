// Plays the 3D launch film (3d/render.py) and writes the name on top in real type, so it stays sharp on any screen.
// Pictures are unpacked a few frames ahead on other threads and thrown away once shown, so memory stays small.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Playknight
{
    // film.bin: frame count, frames per second, then for each frame its length and a JPEG.
    public class Film
    {
        public readonly int Count, Fps; readonly byte[] data; readonly int[] at, size; readonly BitmapSource[] ready; readonly object gate = new object(); int now, next; bool over;
        public Film(Stream s, int threads)
        {
            using (var m = new MemoryStream()) { s.CopyTo(m); data = m.ToArray(); }
            Count = BitConverter.ToInt32(data, 0); Fps = BitConverter.ToInt32(data, 4); at = new int[Count]; size = new int[Count]; ready = new BitmapSource[Count]; int p = 8;
            for (int i = 0; i < Count; i++) { size[i] = BitConverter.ToInt32(data, p); at[i] = p + 4; p += 4 + size[i]; }
            for (int i = 0; i < threads; i++) new Thread(Work) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start();
        }
        public static Film Open(int threads) { return new Film(Assembly.GetExecutingAssembly().GetManifestResourceStream("film.bin"), threads); }
        public BitmapSource Decode(int i) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.StreamSource = new MemoryStream(data, at[i], size[i]); b.EndInit(); b.Freeze(); return b; }
        void Work()
        {
            while (true)
            {
                int i; lock (gate) { while (!over && next < Count && next > now + 14) Monitor.Wait(gate, 50); if (over || next >= Count) return; if (next < now) next = now; i = next++; }
                try { var b = Decode(i); lock (gate) ready[i] = b; } catch { }
                if (i % 20 == 19) GC.Collect(2, GCCollectionMode.Forced, false);      // shown pictures are large: hand their memory back as we go
            }
        }
        BitmapSource shown; int shownAt = -1;
        // The newest picture that is due. If the PC is busy it skips ahead instead of slowing down.
        public BitmapSource At(double t)
        {
            int want = Math.Max(0, Math.Min(Count - 1, (int)(t * Fps)));
            lock (gate) { now = want; for (int i = want; i > shownAt; i--) if (ready[i] != null) { shown = ready[i]; for (int k = 0; k < i; k++) ready[k] = null; shownAt = i; break; } Monitor.PulseAll(gate); } return shown;
        }
        public void Stop() { lock (gate) { over = true; Monitor.PulseAll(gate); } }
    }

    public static class Scene
    {
        public const double W = 720, H = 480, Length = 2.7; const double CX = W / 2;
        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static double At(double t, double a, double b) { return Clamp((t - a) / (b - a)); }
        static double Out(double x) { return 1 - Math.Pow(1 - x, 3); }
        static readonly Geometry panel = Art.Ice(new RectangleGeometry(new Rect(0, 0, W, H), 22, 22)); static readonly Brush back = Art.Lit(0, 0, W, H, 0x0B1022, 0.0, 0x1E2A52, 1.0); static readonly Pen edge = Art.Ice(new Pen(Art.Ice(new SolidColorBrush(Color.FromArgb(38, 255, 255, 255))), 1));
        static readonly Geometry[] letters = Word("PLAYKNIGHT", 54, 9, FontWeights.Bold), small = Word("BUILT ON PLAYNITE", 12.5, 3.4, FontWeights.SemiBold);
        static readonly double wide = letters.Max(g => g.Bounds.Right), smallWide = small.Where(g => !g.Bounds.IsEmpty).Max(g => g.Bounds.Right);
        static Geometry[] Word(string s, double size, double gap, FontWeight w)
        {
            var face = new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, w, FontStretches.Normal); double x = 0; var l = new List<Geometry>();
#pragma warning disable 618
            foreach (var c in s) { var t = new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White); l.Add(Art.Ice(t.BuildGeometry(new Point(x, 0)))); x += t.WidthIncludingTrailingWhitespace + gap; }
#pragma warning restore 618
            return l.ToArray();
        }
        static readonly Brush heat = Art.Lit(0, 0, 0, 54, 0xFFC21A, 0.0, 0xFF5A1E, 0.6, 0xFF1B54, 1.0), steel = Art.Lit(0, 6, 0, 52, 0xFFFFFF, 0.0, 0xDDE4F0, 0.48, 0xA9B4C9, 0.52, 0xF1F4FA, 1.0);

        // t in seconds. After Length the picture holds and the eyes breathe until the app is ready.
        public static void Draw(DrawingContext d, double t, ImageSource picture)
        {
            d.PushClip(panel); d.DrawRectangle(back, null, new Rect(0, 0, W, H)); if (picture != null) d.DrawImage(picture, new Rect(0, 0, W, H));
            if (t > Length) { double k = 0.5 - 0.5 * Math.Cos((t - Length) * 3); foreach (var x in new[] { CX - 51, CX + 51 }) { var g = new RadialGradientBrush(Art.A((byte)(95 * k), 0xFF9A30), Art.A(0, 0xFF5A1E)); g.Freeze(); d.DrawEllipse(g, null, new Point(x, 226), 58, 34); } }
            double x0 = CX - wide / 2, y0 = 388;
            for (int i = 0; i < letters.Length; i++)
            {
                double p = At(t, 1.86 + 0.035 * i, 2.16 + 0.035 * i); if (p <= 0) continue; d.PushOpacity(Clamp(p * 1.6)); d.PushTransform(new TranslateTransform(x0, y0 + 26 * (1 - Out(p)))); d.DrawGeometry(steel, null, letters[i]);
                double hot = 1 - At(t, 2.0 + 0.035 * i, 2.45 + 0.035 * i); if (hot > 0) { d.PushOpacity(hot); d.DrawGeometry(heat, null, letters[i]); d.Pop(); } d.Pop(); d.Pop();
            }
            double q = At(t, 2.3, 2.65); if (q > 0) { d.PushOpacity(0.62 * q * q * (3 - 2 * q)); d.PushTransform(new TranslateTransform(CX - smallWide / 2, 449)); foreach (var g in small) d.DrawGeometry(Brushes.White, null, g); d.Pop(); d.Pop(); }
            d.Pop(); d.DrawGeometry(null, edge, panel);
        }
    }
}
