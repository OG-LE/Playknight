// Writes the finished launch film: 3d/pack.py's pictures with the name drawn on top (Scene.cs).   bake.exe <in film.bin> <out film.bin> [folder for sample pictures]
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Playknight
{
    static class Bake
    {
        [STAThread]
        static void Main(string[] a)
        {
            Film f; using (var s = File.OpenRead(a[0])) f = new Film(s, 0); using (var o = new BinaryWriter(File.Create(a[1])))
            {
                o.Write(f.Count); o.Write(f.Fps); var fill = new SolidColorBrush(Color.FromRgb(0x0B, 0x10, 0x22));
                for (int i = 0; i < f.Count; i++)
                {
                    // The very last picture is the finished one, because it stays up until the app is there.
                    var p = f.Decode(i); double t = i == f.Count - 1 ? Scene.Length : (i + 0.5) / f.Fps, k = p.PixelWidth / Scene.W; var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.PushTransform(new ScaleTransform(k, k)); d.DrawRectangle(fill, null, new Rect(0, 0, Scene.W, Scene.H)); Scene.Draw(d, t, p); }
                    var r = new RenderTargetBitmap(p.PixelWidth, p.PixelHeight, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new JpegBitmapEncoder { QualityLevel = 90 }; e.Frames.Add(BitmapFrame.Create(r)); var m = new MemoryStream(); e.Save(m); o.Write((int)m.Length); o.Write(m.ToArray());
                    if (a.Length > 2 && (i == 60 || i == 125 || i == f.Count - 1)) File.WriteAllBytes(Path.Combine(a[2], "bake" + i + ".jpg"), m.ToArray()); if (i % 10 == 9) GC.Collect();
                    if (i == 0) Console.WriteLine(p.PixelWidth + "x" + p.PixelHeight + ", " + f.Count + " pictures at " + f.Fps);
                }
            }
        }
    }
}
