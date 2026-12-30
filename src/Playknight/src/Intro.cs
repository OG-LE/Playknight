// The launch film. It has its own thread and paints its pictures straight to the screen: Playnite's windows all share one drawing engine,
// which is busy while Playnite starts, and the film would stutter with it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace Playknight
{
    public static class Intro
    {
        static volatile bool ready; static bool played;
        // Quiet starts stay quiet: a game from a shortcut or link, in the tray, minimized, or Playnite restarting itself.
        public static bool Quiet(IEnumerable<string> args, bool minimized)
        {
            var calm = new[] { "--start", "--startclosedtotray", "--uridata", "--safestartup", "--masterinstance", "--installext", "--backup", "--restorebackup", "--shutdown" };
            return minimized || args.Skip(1).Any(a => calm.Contains(a.Split('=')[0].ToLowerInvariant()));
        }
        public static void Ready() { ready = true; }
        // The film is decoration: whatever goes wrong in it ends it, and never reaches Playnite.
        public static void Play(string folder)
        {
            var file = Path.Combine(folder, "film.bin"); if (played || !File.Exists(file)) return; played = true;
            var t = new Thread(() => { try { using (var s = new Screen()) s.Run(file); } catch (Exception e) { Plugin.Log.Error(e, "launch film"); } }) { IsBackground = true, Name = "Launch film", Priority = ThreadPriority.AboveNormal };
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // film.bin: picture count, pictures per second, then for each picture its length and a JPEG. Unpacked a few ahead, into buffers that are used again.
        class Film
        {
            public readonly int Count, Fps; readonly byte[] data; readonly int[] at, size; readonly byte[][] done; readonly Stack<byte[]> free = new Stack<byte[]>(); readonly object gate = new object(); readonly int w, h; int now, next, shown = -1; bool over;
            public Film(string file, int w, int h)
            {
                this.w = w; this.h = h; data = File.ReadAllBytes(file); Count = BitConverter.ToInt32(data, 0); Fps = BitConverter.ToInt32(data, 4); at = new int[Count]; size = new int[Count]; done = new byte[Count][]; int p = 8;
                for (int i = 0; i < Count; i++) { size[i] = BitConverter.ToInt32(data, p); at[i] = p + 4; p += 4 + size[i]; }
            }
            public void Start(int threads) { for (int i = 0; i < 14; i++) free.Push(new byte[w * h * 4]); for (int i = 0; i < threads; i++) new Thread(Work) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start(); }
            public byte[] Decode(int i, byte[] into)
            {
                var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = w; b.DecodePixelHeight = h; b.StreamSource = new MemoryStream(data, at[i], size[i]); b.EndInit(); b.Freeze();
                new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0).CopyPixels(into, w * 4, 0); return into;
            }
            void Work()
            {
                while (true)
                {
                    int i; byte[] b; lock (gate) { while (!over && next < Count && free.Count == 0) Monitor.Wait(gate, 50); if (over || next >= Count) return; if (next < now) next = now; i = next++; b = free.Pop(); }
                    try { Decode(i, b); lock (gate) { if (i > shown) done[i] = b; else free.Push(b); } } catch { lock (gate) free.Push(b); }
                }
            }
            // The newest picture that is due, or null when there is none newer than the last. If the PC is busy it skips ahead instead of slowing down.
            public byte[] Take(double t)
            {
                int want = Math.Max(0, Math.Min(Count - 1, (int)(t * Fps))); byte[] r = null;
                lock (gate) { now = want; for (int i = want; i > shown; i--) if (done[i] != null) { r = done[i]; for (int k = shown + 1; k < i; k++) if (done[k] != null) { free.Push(done[k]); done[k] = null; } done[i] = null; shown = i; break; } Monitor.PulseAll(gate); } return r;
            }
            public void Back(byte[] b) { lock (gate) { free.Push(b); Monitor.PulseAll(gate); } }
            public void Stop() { lock (gate) { over = true; Monitor.PulseAll(gate); } }
        }

        class Screen : Forms.Form
        {
            [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; public P(int x, int y) { X = x; Y = y; } }
            [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
            [StructLayout(LayoutKind.Sequential)] struct Info { public int Size, W, H; public short Planes, Bits; public int Compression, Image, X, Y, Used, Important, Colors; }
            [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr w, IntPtr dst, ref P at, ref P size, IntPtr src, ref P from, int key, ref Blend b, int flags);
            [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
            [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref Info i, uint use, out IntPtr bits, IntPtr s, uint off);
            [DllImport("dwmapi.dll")] static extern int DwmFlush();
            const double Width0 = 720, Height0 = 480, Corner = 22; bool leave;

            public Screen() { FormBorderStyle = Forms.FormBorderStyle.None; ShowInTaskbar = false; StartPosition = Forms.FormStartPosition.Manual; Text = "Playknight"; Cursor = Forms.Cursors.Hand; AutoScaleMode = Forms.AutoScaleMode.None; }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override Forms.CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x8000000; return c; } }      // see-through, on top, no taskbar button, never takes the keyboard
            protected override void OnMouseDown(Forms.MouseEventArgs e) { leave = true; }
            protected override void OnFormClosing(Forms.FormClosingEventArgs e) { leave = true; base.OnFormClosing(e); }

            public void Run(string file)
            {
                var up = Stopwatch.StartNew(); double scale; using (var g = CreateGraphics()) scale = g.DpiX / 96.0; int w = (int)(Width0 * scale), h = (int)(Height0 * scale); var area = Forms.Screen.PrimaryScreen.Bounds; var at = new P(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2);
                var film = new Film(file, w, h); double length = film.Count / (double)film.Fps; bool still = !System.Windows.SystemParameters.ClientAreaAnimation; var mask = Mask((int)Math.Ceiling(Corner * scale), Corner * scale);      // still: Windows' "animation effects" switch is off
                IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bits; var info = new Info { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; var dib = CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0); if (dib == IntPtr.Zero) { DeleteDC(dc); return; } var old = SelectObject(dc, dib);
                try
                {
                    Action<byte[]> put = b => { Round(b, w, h, mask); Marshal.Copy(b, 0, bits, w * h * 4); };
                    Action<byte> show = alpha => { var size = new P(w, h); var zero = new P(0, 0); var blend = new Blend { Alpha = alpha, Format = 1 }; UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref size, dc, ref zero, 0, ref blend, 2); };
                    put(film.Decode(still ? film.Count - 1 : 0, new byte[w * h * 4])); show(255); Show(); show(255); double seen = up.Elapsed.TotalSeconds, there = 0, last = 0, worst = 0; int drawn = 0, slow = 0; if (!still) film.Start(3);
                    var clock = Stopwatch.StartNew();
                    while (true)
                    {
                        Forms.Application.DoEvents(); double t = clock.Elapsed.TotalSeconds; if (ready && there == 0) there = up.Elapsed.TotalSeconds;
                        // Leave once the app is there and the name has been read; never hang around for more than 30 seconds.
                        if (leave || t > 30 || ready && t > (still ? 0.5 : length + 0.15)) break;
                        var b = still ? null : film.Take(t); if (b != null) { put(b); film.Back(b); show(255); drawn++; worst = Math.Max(worst, t - last); if (t - last > 0.034) slow++; last = t; }
                        if (t > length || DwmFlush() != 0) Thread.Sleep(4);
                    }
                    film.Stop(); for (var c = Stopwatch.StartNew(); c.ElapsedMilliseconds < 220; Thread.Sleep(8)) show((byte)(255 - 255 * c.ElapsedMilliseconds / 220));
                    Plugin.Log.Info(string.Format(CultureInfo.InvariantCulture, "launch film: on screen {0:0.00} s after the add-on, {1} of {2} pictures, longest gap {3:0} ms, {4} over 34 ms, app ready after {5:0.00} s", seen, drawn, film.Count, worst * 1000, slow, there));
                }
                finally { film.Stop(); SelectObject(dc, old); DeleteObject(dib); DeleteDC(dc); }
            }
            // How much of each pixel in a corner is inside the round edge.
            static double[] Mask(int n, double r) { var m = new double[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double dx = r - x - 0.5, dy = r - y - 0.5; m[y * n + x] = Math.Max(0, Math.Min(1, r - Math.Sqrt(dx * dx + dy * dy) + 0.5)); } return m; }
            static void Round(byte[] b, int w, int h, double[] m)
            {
                int n = (int)Math.Sqrt(m.Length); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double k = m[y * n + x]; if (k >= 1) continue; foreach (int p in new[] { y * w + x, y * w + w - 1 - x, (h - 1 - y) * w + x, (h - 1 - y) * w + w - 1 - x }) for (int c = 0; c < 4; c++) b[p * 4 + c] = (byte)(b[p * 4 + c] * k); }
            }
        }
    }
}
