// Draws every picture and icon from Art.cs. MakeArt.exe <out folder>
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Windows;using System.Windows.Media;using System.Windows.Media.Imaging;using Playknight;
static class MakeArt{
 static RenderTargetBitmap Draw(int px,Action<DrawingContext> a){ int k=px<=64?8:px<=256?4:2; var v=new DrawingVisual(); using(var d=v.RenderOpen()){ d.PushTransform(new ScaleTransform(px*k/512.0,px*k/512.0)); a(d); d.Pop(); }
  var big=new RenderTargetBitmap(px*k,px*k,96,96,PixelFormats.Pbgra32); big.Render(v); int w=px*k; var s=new byte[w*w*4]; big.CopyPixels(s,w*4,0); var o=new byte[px*px*4];
  for(int y=0;y<px;y++)for(int x=0;x<px;x++)for(int c=0;c<4;c++){ int t=0; for(int j=0;j<k;j++)for(int i=0;i<k;i++)t+=s[((y*k+j)*w+x*k+i)*4+c]; o[(y*px+x)*4+c]=(byte)((t+k*k/2)/(k*k)); }
  var r=BitmapSource.Create(px,px,96,96,PixelFormats.Pbgra32,null,o,px*4); var dv=new DrawingVisual(); using(var d=dv.RenderOpen()) d.DrawImage(r,new Rect(0,0,px,px)); var f=new RenderTargetBitmap(px,px,96,96,PixelFormats.Pbgra32); f.Render(dv); return f; }
 static byte[] Png(BitmapSource b){ var e=new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); var m=new MemoryStream(); e.Save(m); return m.ToArray(); }
 static void Ico(string path,Func<int,BitmapSource> f){ var z=new[]{16,20,24,32,40,48,64,128,256}; var p=z.Select(s=>Png(f(s))).ToArray(); using(var w=new BinaryWriter(File.Create(path))){ w.Write((short)0);w.Write((short)1);w.Write((short)z.Length); int at=6+16*z.Length; for(int i=0;i<z.Length;i++){ w.Write((byte)(z[i]&255));w.Write((byte)(z[i]&255));w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(p[i].Length);w.Write(at);at+=p[i].Length;} foreach(var b in p)w.Write(b);} }
 static BitmapSource Logo(int s){ return Draw(s,d=>{ if(s<=32)Art.Small(d,s<=20); else Art.Helmet(d,s<=64?0.55:0.9); }); }
 [STAThread] static void Main(string[] a){ var o=a[0]; Directory.CreateDirectory(o);
  Ico(o+"\\applogo.ico",Logo); Func<Color,Func<int,BitmapSource>> mono=c=>s=>Draw(s,d=>{ var g=new DrawingGroup(); using(var q=g.Open())Art.Shape(q,new SolidColorBrush(c),null); d.DrawDrawing(g); });
  File.WriteAllBytes(o+"\\applogo.png",Png(Draw(256,d=>Art.Helmet(d,0.9)))); File.WriteAllBytes(o+"\\logo-1024.png",Png(Draw(1024,d=>Art.Helmet(d,0.9))));
  File.WriteAllBytes(o+"\\applogo_dark.png",Png(Draw(256,d=>Art.Shape(d,Art.Flat(0x4A5670),Art.Flat(0x1A2133)))));
  foreach(var n in new[]{16,20,24,32}) File.WriteAllBytes(o+"\\small-"+n+".png",Png(Logo(n)));
  // contact sheet
  var v=new DrawingVisual(); using(var d=v.RenderOpen()){ d.DrawRectangle(Art.Flat(0x0F1626),null,new Rect(0,0,1300,760)); d.DrawRectangle(Art.Flat(0xF2F2F2),null,new Rect(0,640,1300,120));
   d.PushTransform(new TranslateTransform(20,60)); Art.Helmet(d,0.9); d.Pop(); d.PushTransform(new TranslateTransform(560,60)); d.PushTransform(new ScaleTransform(.5,.5)); d.DrawGeometry(Art.PadFill,null,Art.Pad); d.Pop();d.Pop();
   double x=560; foreach(var s in new[]{16,20,24,32,48,64,128}){ var b=Logo(s); foreach(var y in new[]{340.0,660.0}) if(s<100||y<600) d.DrawImage(b,new Rect(x,y,s,s)); x+=s+20; }
   x=560; foreach(var s in new[]{16,24,32}){ d.DrawImage(new CroppedBitmap(Logo(s),new Int32Rect(0,0,s,s)),new Rect(x+0,480,s,s)); var big=new TransformedBitmap(Logo(s),new ScaleTransform(1,1)); var g=new DrawingGroup(); RenderOptions.SetBitmapScalingMode(g,BitmapScalingMode.NearestNeighbor); g.Children.Add(new ImageDrawing(big,new Rect(850+(s==16?0:s==24?150:300),60,140,140))); d.DrawDrawing(g); x+=60; }
   d.DrawImage(Draw(128,q=>Art.Shape(q,Art.Flat(0x4A5670),Art.Flat(0x1A2133))),new Rect(860,480,128,128)); }
  var r=new RenderTargetBitmap(1300,760,96,96,PixelFormats.Pbgra32); r.Render(v); File.WriteAllBytes(o+"\\sheet.png",Png(r)); } }
