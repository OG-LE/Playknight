using Playnite.SDK;
using Playnite.SDK.Controls;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AuraTidy
{
    // Holds the picture in a row of the Details list. The theme hides the grey picture while Tag is true.
    public class IconView : PluginUserControl
    {
        public IconView() { Focusable = false; IsTabStop = false; IsHitTestVisible = false; var c = new CoverIcon(); Content = c; SetBinding(TagProperty, new Binding("Shown") { Source = c }); }
    }

    // A small rounded square cut from the game's cover, for games without an icon. Draws nothing for the others. Nothing is written to the library.
    public class CoverIcon : FrameworkElement
    {
        // One small copy per cover file, read once in the background: about 16 KB each.
        const int Side = 64; static readonly Dictionary<string, BitmapSource> made = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase); static readonly HashSet<string> asked = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static event Action<string> Ready;
        internal static IPlayniteAPI Api;
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register("Icon", typeof(string), typeof(CoverIcon), new PropertyMetadata(null, Fresh));
        public static readonly DependencyProperty CoverProperty = DependencyProperty.Register("Cover", typeof(string), typeof(CoverIcon), new PropertyMetadata(null, Fresh));
        public static readonly DependencyProperty ShownProperty = DependencyProperty.Register("Shown", typeof(bool), typeof(CoverIcon), new PropertyMetadata(false));
        public bool Shown { get { return (bool)GetValue(ShownProperty); } }
        string want; ImageBrush art;

        public CoverIcon()
        {
            IsHitTestVisible = false; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            SetBinding(IconProperty, new Binding("Icon") { Mode = BindingMode.OneWay, FallbackValue = null }); SetBinding(CoverProperty, new Binding("CoverImage") { Mode = BindingMode.OneWay, FallbackValue = null });
            Loaded += (s, e) => { Ready -= Came; Ready += Came; Look(); }; Unloaded += (s, e) => { Ready -= Came; };
        }
        static void Fresh(DependencyObject o, DependencyPropertyChangedEventArgs e) { ((CoverIcon)o).Look(); }
        void Came(string key) { if (key == want) Look(); }
        void Look()
        {
            try
            {
                var cover = (string)GetValue(CoverProperty); want = !string.IsNullOrEmpty((string)GetValue(IconProperty)) || string.IsNullOrEmpty(cover) || cover.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? null : cover;
                BitmapSource b = null; if (want != null && !made.TryGetValue(want, out b) && asked.Add(want)) Read(want);
                art = b == null ? null : new ImageBrush(b) { Stretch = Stretch.UniformToFill }; if (art != null) art.Freeze();
                SetValue(ShownProperty, art != null); InvalidateVisual();
            }
            catch (Exception e) { Plugin.Log.Error(e, "cover icon"); }
        }
        // One quiet reader, newest request first, so the rows on screen come before those already scrolled past.
        // Covers get a new file name when they change, so the name is enough to remember them by.
        static readonly Stack<string> todo = new Stack<string>(); static bool reading;
        void Read(string key)
        {
            lock (todo) { todo.Push(key); if (reading) return; reading = true; } var ui = Dispatcher;
            new Thread(() => Work(ui)) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "Aura cover icons" }.Start();
        }
        static void Work(System.Windows.Threading.Dispatcher ui)
        {
            while (true)
            {
                string key; lock (todo) { if (todo.Count == 0) { reading = false; return; } key = todo.Pop(); }
                try { var small = Cut(Api.Database.GetFullFilePath(key)); if (small != null) ui.BeginInvoke(new Action(() => Plugin.Try("cover icon", () => { made[key] = small; if (Ready != null) Ready(key); })), System.Windows.Threading.DispatcherPriority.Background); }
                catch (Exception e) { Plugin.Log.Warn("cover icon " + key + ": " + e.Message); }
            }
        }
        static BitmapSource Cut(string path)
        {
            if (!File.Exists(path)) return null;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))       // never in Playnite's way when it replaces a cover
            {
                var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = Side; b.StreamSource = f; b.EndInit(); b.Freeze();
                int w = Math.Min(b.PixelWidth, b.PixelHeight), top = (b.PixelHeight - w) / 3;       // a little above the middle, where faces and names tend to be
                var c = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0); var px = new byte[w * w * 4]; c.CopyPixels(new Int32Rect((b.PixelWidth - w) / 2, top, w, w), px, w * 4, 0);
                var small = BitmapSource.Create(w, w, 96, 96, PixelFormats.Bgr32, null, px, w * 4); small.Freeze(); return small;       // plain pixels, nothing left of the decoder
            }
        }
        protected override Size MeasureOverride(Size a) { return new Size(0, 0); }
        protected override void OnRender(DrawingContext d)
        {
            if (art == null) return; var s = Math.Min(ActualWidth, ActualHeight); if (s <= 0) return;
            d.DrawRoundedRectangle(art, null, new Rect((ActualWidth - s) / 2, (ActualHeight - s) / 2, s, s), s * 0.2, s * 0.2);
        }

        // ---- List view: its icon column belongs to Playnite, so the picture is laid over the column's own one.
        public static void Start(IPlayniteAPI api) { Api = api; EventManager.RegisterClassHandler(typeof(ListView), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) => Plugin.Try("list icons", () => Watch((ListView)s)))); }
        static readonly DependencyProperty WatchedProperty = DependencyProperty.RegisterAttached("Watched", typeof(bool), typeof(CoverIcon), new PropertyMetadata(false));
        static void Watch(ListView l)
        {
            var v = l.View as GridView; if (l.Name != "GridGames" || v == null || (bool)v.GetValue(WatchedProperty)) return; v.SetValue(WatchedProperty, true);
            v.Columns.CollectionChanged += (s, e) => { if (e.Action != NotifyCollectionChangedAction.Move) Plugin.Try("list icons", () => Cover(l, v)); }; Cover(l, v);
        }
        static void Cover(ListView l, GridView v)
        {
            var icon = l.TryFindResource("CellTemplateIcon") as DataTemplate; var date = l.TryFindResource("CellTemplateReleaseDate") as DataTemplate;
            foreach (var c in v.Columns.Where(c => c.CellTemplate != null).ToList()) if (c.CellTemplate == icon) { ListIcon.Real = icon; c.CellTemplate = Made(typeof(ListIcon)); } else if (c.CellTemplate == date) { ListDate.Real = date; c.CellTemplate = Made(typeof(ListDate)); }
        }
        static DataTemplate Made(Type t) { var d = new DataTemplate { VisualTree = new FrameworkElementFactory(t) }; d.Seal(); return d; }
    }

    // One cell of List view's icon column: Playnite's own picture, or the piece of the cover instead of the grey one.
    public class ListIcon : Grid
    {
        internal static DataTemplate Real;
        public ListIcon()
        {
            var real = new ContentPresenter { ContentTemplate = Real }; real.SetBinding(ContentPresenter.ContentProperty, new Binding()); var mine = new CoverIcon();
            real.SetBinding(OpacityProperty, new Binding("Shown") { Source = mine, Converter = Hide.One }); Children.Add(real); Children.Add(mine);
        }
        class Hide : IValueConverter
        {
            public static readonly Hide One = new Hide();
            public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { return v is bool && (bool)v ? 0.0 : 1.0; }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return Binding.DoNothing; }
        }
    }

    // One cell of the release date column. Xbox uses the year 9998 for "not known"; that shows as nothing.
    public class ListDate : ContentPresenter
    {
        internal static DataTemplate Real;
        public ListDate() { ContentTemplate = Real; SetBinding(ContentProperty, new Binding()); SetBinding(OpacityProperty, new Binding("ReleaseDate.Year") { Mode = BindingMode.OneWay, Converter = Known.One, FallbackValue = 1.0, TargetNullValue = 1.0 }); }
        class Known : IValueConverter
        {
            public static readonly Known One = new Known();
            public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { return v is int && (int)v >= 9998 ? 0.0 : 1.0; }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return Binding.DoNothing; }
        }
    }
}
