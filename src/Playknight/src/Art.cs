// The Playknight helmet, drawn as vectors on a 512 x 512 board. The launcher, the add-on and the icon maker all use this one file.
// Every part is described for the right half and mirrored, so the face is always symmetrical.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Playknight
{
    public static class Art
    {
        public static Color C(int x) { return Color.FromRgb((byte)(x >> 16), (byte)(x >> 8), (byte)x); }
        public static Color A(byte a, int x) { var c = C(x); c.A = a; return c; }
        public static T Ice<T>(T f) where T : Freezable { f.Freeze(); return f; }
        public static Brush Flat(int c) { return Ice(new SolidColorBrush(C(c))); }
        // A gradient placed on the board itself, so neighbouring plates share one light.
        public static Brush Lit(double x1, double y1, double x2, double y2, params object[] stops)
        {
            var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(x1, y1), EndPoint = new Point(x2, y2) };
            for (int i = 0; i < stops.Length; i += 2) b.GradientStops.Add(new GradientStop(C((int)stops[i]), Convert.ToDouble(stops[i + 1]))); return Ice(b);
        }
        static Geometry P(string s) { return Ice(Geometry.Parse(s)); }
        static readonly Transform flip = Ice(new MatrixTransform(-1, 0, 0, 1, 512, 0));

        // The controller this all grew from: pink to orange. The helmet keeps those colors in its crest and eyes.
        public static readonly Color Pink = C(0xFF1B54), Orange = C(0xFF7A1F), Gold = C(0xFFB400);
        static readonly Brush fire = Lit(256, 250, 470, 30, 0xFF1B54, 0.0, 0xFF6A26, 0.5, 0xFFC21A, 1.0), fireDark = Lit(256, 250, 470, 30, 0xA80A36, 0.0, 0xC8400F, 0.55, 0xE08A08, 1.0);
        static readonly Brush steel = Lit(256, 80, 420, 330, 0xFFFFFF, 0.0, 0xDCE5F2, 0.45, 0x9AA9C2, 1.0), steelMid = Lit(256, 200, 440, 460, 0xC3CFE1, 0.0, 0x7F8FAC, 1.0), steelDeep = Lit(380, 180, 500, 470, 0x64749A, 0.0, 0x36425F, 1.0);
        static readonly Brush shade = Lit(300, 280, 420, 480, 0x566586, 0.0, 0x2C3650, 1.0), black = Flat(0x0A0E1A), line = Flat(0x141B2D), red = Lit(256, 410, 300, 480, 0xFF2E56, 0.0, 0xB40E38, 1.0);

        static readonly Geometry
            lame3 = P("M392,418 L500,402 L510,470 L442,486 L372,462 Z"), lame2 = P("M398,350 L488,330 L504,396 L438,416 L386,410 Z"), lame1 = P("M404,284 L470,262 L490,324 L432,346 L396,342 Z"),
            wing = P("M398,166 L446,150 L486,176 L480,248 L448,276 L406,262 Z"), wingIn = P("M416,184 L444,174 L466,188 L462,236 L442,254 L418,246 Z"),
            dome = P("M256,84 C334,84 398,132 410,232 L404,262 L256,250 Z"), panel1 = P("M284,88 C330,120 352,170 356,246 L340,246 C336,176 318,124 270,85 Z"), panel2 = P("M338,106 C376,140 392,184 396,250 L382,250 C378,190 362,148 324,99 Z"),
            brow = P("M256,236 L296,232 L420,214 L426,250 L398,280 L304,282 L256,312 Z"), browEdge = P("M256,298 L300,270 L402,266 L398,280 L304,282 L256,312 Z"),
            visor = P("M256,290 L302,270 L410,264 L402,322 L322,340 L256,336 Z"),
            cheek = P("M404,286 L424,306 L412,398 L352,462 L318,474 L330,372 L322,336 L392,320 Z"), cheekFace = P("M396,322 L408,316 L398,390 L346,446 L336,450 L346,374 L340,346 Z"),
            mask = P("M256,318 L294,330 L324,336 L332,372 L320,468 L292,492 L256,500 Z"), nose = P("M256,312 L278,326 L284,362 L256,378 Z"),
            vent1 = P("M290,378 L322,368 L321,381 L289,392 Z"), vent2 = P("M288,402 L319,391 L317,405 L287,416 Z"), vent3 = P("M286,426 L315,414 L313,428 L285,440 Z"),
            chin = P("M256,452 L300,474 L290,490 L256,478 Z"),
            fin = P("M256,226 L276,166 L322,112 L468,14 L430,98 L344,170 L296,206 L270,240 L256,248 Z"), finLow = P("M256,248 L270,240 L296,206 L344,170 L430,98 L410,142 L342,196 L300,232 L272,262 L256,268 Z"),
            finSmall = P("M300,214 L346,190 L446,166 L408,204 L352,218 L304,238 Z"),
            gem = P("M256,132 L280,176 L272,232 L256,256 Z"), gemIn = P("M256,156 L268,180 L264,220 L256,234 Z"),
            eye = P("M292,316 L312,294 L396,280 L388,302 L354,314 L306,322 Z"), eyeHot = P("M306,312 L320,299 L384,288 L378,298 L348,307 L312,315 Z");

        static void Both(DrawingContext d, Brush b, Pen p, Geometry g) { d.DrawGeometry(b, p, g); d.PushTransform(flip); d.DrawGeometry(b, p, g); d.Pop(); }

        // eyes: 0 dark, 1 lit, above 1 flaring. armor and crest: 0 to 1, how far each has formed.
        public static void Helmet(DrawingContext d, double eyes) { Armor(d); Crest(d); Eyes(d, eyes); }
        static readonly Pen rimPen = Ice(new Pen(line, 7) { LineJoin = PenLineJoin.Round });
        static readonly Geometry maw = P("M256,330 L330,330 L420,300 L414,420 L330,480 L256,500 Z");
        public static void Armor(DrawingContext d) { Back(d, 0); Jaw(d, 0); Brow(d, 0); }
        // dark: 1 is a black shape in the shadows, 0 is fully lit. The jaw is separate so the helmet can open its mouth.
        static void Dim(DrawingContext d, double dark, params Geometry[] g) { if (dark <= 0) return; var b = Ice(new SolidColorBrush(A((byte)(255 * Math.Min(1, dark)), 0x0B101E))); foreach (var x in g) Both(d, b, null, x); }
        public static void Back(DrawingContext d, double dark)
        {
            Both(d, steelDeep, rimPen, lame3); Both(d, steelDeep, rimPen, lame2); Both(d, steelDeep, rimPen, lame1);
            Both(d, steelMid, rimPen, wing); Both(d, fireDark, null, wingIn);
            Both(d, steel, rimPen, dome); Both(d, steelMid, null, panel1); Both(d, steelMid, null, panel2);
            Dim(d, dark, lame3, lame2, lame1, wing, dome); Both(d, black, rimPen, visor);
        }
        public static void Maw(DrawingContext d, double open, double heat)
        {
            d.PushTransform(new TranslateTransform(0, open * 0.55)); Both(d, black, null, maw); d.Pop();
            var g = new RadialGradientBrush(A((byte)(235 * heat), 0xFF8A2A), A(0, 0xFF1B54)); g.Freeze(); d.DrawEllipse(g, null, new Point(256, 352 + open * 0.5), 120, 34 + open * 0.55);
        }
        public static void Jaw(DrawingContext d, double dark)
        {
            Both(d, shade, rimPen, cheek); Both(d, steelMid, null, cheekFace);
            Both(d, steelMid, rimPen, mask); Both(d, steel, null, nose);
            Both(d, black, null, vent1); Both(d, black, null, vent2); Both(d, black, null, vent3); Both(d, red, null, chin); Dim(d, dark, cheek, mask);
        }
        public static void Brow(DrawingContext d, double dark) { Both(d, steel, rimPen, brow); Both(d, shade, null, browEdge); Dim(d, dark, brow); }
        public static void Crest(DrawingContext d)
        {
            var rim = Ice(new Pen(line, 7) { LineJoin = PenLineJoin.Round });
            Both(d, fireDark, rim, finSmall); Both(d, fire, rim, fin); Both(d, fireDark, null, finLow); Both(d, steel, rim, gem); Both(d, fire, null, gemIn);
        }
        static readonly Point eyeAt = new Point(344, 302);
        public static void Eyes(DrawingContext d, double k)
        {
            if (k <= 0) return; double one = Math.Min(1, k);
            for (int side = 0; side < 2; side++)
            {
                if (side == 1) d.PushTransform(flip);
                double r = 62 + 40 * k; var halo = new RadialGradientBrush(); byte h = (byte)Math.Min(255, 95 * k); halo.GradientStops.Add(new GradientStop(A(h, 0xFF8A1E), 0)); halo.GradientStops.Add(new GradientStop(A((byte)(h / 3), 0xFF4A2A), 0.45)); halo.GradientStops.Add(new GradientStop(A(0, 0xFF2040), 1)); halo.Freeze();
                d.DrawEllipse(halo, null, eyeAt, r * 1.35, r * 0.72);
                d.PushOpacity(one); d.DrawGeometry(Lit(292, 322, 396, 280, 0xFF3A2E, 0.0, 0xFF9A1E, 0.5, 0xFFD23A, 1.0), null, eye); d.DrawGeometry(Flat(0xFFF6D8), null, eyeHot); d.Pop();
                if (side == 1) d.Pop();
            }
        }

        // For 32 pixels and below: fewer, bigger shapes. Small sizes blur fine lines into mud.
        static readonly Geometry sDome = P("M256,92 C360,92 428,160 436,268 L256,268 Z"), sGuard = P("M414,220 L494,236 L510,436 L416,476 L392,300 Z"), sVisor = P("M256,276 L444,206 L436,350 L330,372 L256,372 Z"),
            sJaw = P("M256,340 L424,330 L400,424 L300,508 L256,508 Z"), sVent = P("M296,404 L366,380 L360,412 L294,438 Z"), sFin = P("M256,276 L256,160 L330,104 L506,2 L450,138 L336,226 Z"), sEye = P("M288,344 L316,298 L430,248 L416,318 Z"),
            sAll = Ice(Geometry.Combine(Geometry.Combine(Geometry.Combine(sDome, sGuard, GeometryCombineMode.Union, null), sJaw, GeometryCombineMode.Union, null), sFin, GeometryCombineMode.Union, null));
        public static void Small(DrawingContext d, bool tiny)
        {
            Both(d, null, Ice(new Pen(line, tiny ? 30 : 26) { LineJoin = PenLineJoin.Round }), sAll);        // a dark edge keeps the pale steel readable on a light taskbar
            Both(d, Flat(0x5A6A90), null, sGuard); Both(d, Flat(0xE6EDF7), null, sDome); Both(d, Flat(0xAEBBD1), null, sJaw); if (!tiny) Both(d, Flat(0x2A344E), null, sVent);
            Both(d, black, null, sVisor); Both(d, Lit(256, 250, 480, 20, 0xFF1B54, 0.0, 0xFF6A26, 0.5, 0xFFC21A, 1.0), null, sFin); Both(d, Flat(0xFFC22E), null, sEye);
        }
        // One flat shape, for places that want a quiet stand-in picture.
        public static void Shape(DrawingContext d, Brush b, Brush hole) { Both(d, b, null, sGuard); Both(d, b, null, sDome); Both(d, b, null, sJaw); Both(d, b, null, sFin); Both(d, hole, null, sVisor); Both(d, b, null, sEye); }

        // Playnite's controller, traced from its MIT-licensed logo, on the same board.
        static readonly Geometry pad = P("M160,128 C196,128 214,142 256,142 C298,142 316,128 352,128 C420,128 446,214 458,306 C466,370 452,400 428,400 C396,400 372,352 352,336 C340,326 328,324 312,324 L200,324 C184,324 172,326 160,336 C140,352 116,400 84,400 C60,400 46,370 54,306 C66,214 92,128 160,128 Z");
        public static readonly Geometry Pad = PadShape();
        static Geometry PadShape()
        {
            var g = new GeometryGroup { FillRule = FillRule.EvenOdd }; g.Children.Add(pad); g.Children.Add(new EllipseGeometry(new Point(168, 232), 34, 34));
            foreach (var p in new[] { new Point(337, 194), new Point(301, 232), new Point(374, 232), new Point(337, 270) }) g.Children.Add(new EllipseGeometry(p, 17, 17)); return Ice(g);
        }
        public static readonly Brush PadFill = Lit(70, 180, 440, 390, 0xFF1B54, 0.0, 0xFF6A2A, 0.5, 0xFFB400, 1.0);
    }
}
