using System;using System.Globalization;using System.IO;using System.Windows;using System.Windows.Media;using System.Windows.Media.Imaging;using Playknight;
// Frames.exe <out.png> <columns> <t0> <t1> ...   draws chosen moments of the launch animation side by side.  Frames.exe speed   times 160 frames
static class Frames{ [STAThread] static void Main(string[] a){
 var film=new Film(File.OpenRead(a[a.Length-1]),0); Array.Resize(ref a,a.Length-1); Func<double,ImageSource> pic=x=>film.Decode(Math.Max(0,Math.Min(film.Count-1,(int)(x*film.Fps))));
 if(a[0]=="speed"){ var b=new RenderTargetBitmap(720,480,96,96,PixelFormats.Pbgra32); double worst=0,sum=0; for(int i=0;i<160;i++){ var c=System.Diagnostics.Stopwatch.StartNew(); var q=new DrawingVisual(); using(var d=q.RenderOpen()) Scene.Draw(d,i/50.0,pic(i/50.0)); double ms=c.Elapsed.TotalMilliseconds; b.Clear(); b.Render(q); if(i>2)worst=Math.Max(worst,ms); sum+=ms; } Console.WriteLine("building a frame: average {0:0.0} ms, worst {1:0.0} ms",sum/160,worst); return; }
 int col=int.Parse(a[1]),n=a.Length-2; double s=col==1?1:0.62; int w=(int)(720*s)+8,h=(int)(480*s)+8; var v=new DrawingVisual(); using(var d=v.RenderOpen()){ d.DrawRectangle(Brushes.Gray,null,new Rect(0,0,w*col,h*((n+col-1)/col)));
  for(int i=0;i<n;i++){ double t=double.Parse(a[i+2],CultureInfo.InvariantCulture); d.PushTransform(new TranslateTransform(4+w*(i%col),4+h*(i/col))); d.PushTransform(new ScaleTransform(s,s)); Scene.Draw(d,t,pic(t)); 
#pragma warning disable 618
   if(col>1) d.DrawText(new FormattedText(t.ToString("0.00"),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Consolas"),18,Brushes.Gray),new Point(12,10)); d.Pop(); d.Pop(); } }
 var r=new RenderTargetBitmap(w*col,h*((n+col-1)/col),96,96,PixelFormats.Pbgra32); r.Render(v); var e=new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using(var f=File.Create(a[0])) e.Save(f); } }
