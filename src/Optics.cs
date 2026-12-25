using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Bitmap = System.Drawing.Bitmap;
using Area = System.Drawing.Rectangle;
using Drawing = System.Drawing;
using Image = System.Drawing.Imaging;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Sonar
{
    // Physical pixels are used for selection and capture. The app is PerMonitorV2.
    public static class Optics
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Box { public int Left, Top, Right, Bottom; }
        delegate bool DisplayProc(IntPtr monitor, IntPtr dc, ref Box bounds, IntPtr data);

        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, DisplayProc proc, IntPtr data);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

        static List<Area> Monitors()
        {
            var screens = new List<Area>();
            if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
                delegate(IntPtr h, IntPtr dc, ref Box b, IntPtr data)
                {
                    screens.Add(Area.FromLTRB(b.Left, b.Top, b.Right, b.Bottom));
                    return true;
                }, IntPtr.Zero) || screens.Count == 0)
                throw new InvalidOperationException("Ekran sınırları okunamadı. Ekran bağlantısını kontrol et.");
            return screens;
        }

        static string Invalid(Area a)
        {
            if (a.Width < 80 || a.Height < 20) return "En az 80 × 20 piksel seç.";
            if (a.Width > 2560 || a.Height > 1440 || (long)a.Width * a.Height > 2100000)
                return "Alan çok büyük. Yalnızca drop satırlarını seç.";
            return null;
        }

        public static Area? SelectRegion()
        {
            var frame = new DispatcherFrame();
            var windows = new List<Window>();
            Area? result = null;
            try
            {
                // One overlay per monitor avoids mixing DIP coordinates across different DPIs.
                foreach (var screen in Monitors())
                {
                    var overlay = new Picker(screen, delegate(Area? selection)
                    {
                        if (!frame.Continue) return;
                        result = selection;
                        frame.Continue = false;
                    });
                    windows.Add(overlay);
                    overlay.Show();
                    overlay.Fit();
                }
                Dispatcher.PushFrame(frame);
            }
            finally
            {
                foreach (Window w in windows) if (w.IsVisible) w.Close();
            }
            return result;
        }

        sealed class Picker : Window
        {
            readonly Area screen;
            readonly Action<Area?> done;
            readonly Grid root = new Grid();
            readonly System.Windows.Shapes.Path mask = new System.Windows.Shapes.Path();
            readonly Canvas layer = new Canvas();
            readonly Border edges = new Border();
            readonly Border guide = new Border();
            readonly TextBlock message = new TextBlock();
            readonly TextBlock measure = new TextBlock();
            readonly SolidColorBrush teal = new SolidColorBrush(Color.FromRgb(80, 231, 195));
            readonly SolidColorBrush ink = new SolidColorBrush(Color.FromRgb(17, 27, 41));
            Point? anchor;

            internal Picker(Area bounds, Action<Area?> finish)
            {
                screen = bounds;
                done = finish;
                Title = "Sonar Item Takip · Alan seç";
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowStartupLocation = WindowStartupLocation.Manual;
                ShowInTaskbar = false;
                AllowsTransparency = true;
                Topmost = true;
                Width = Height = 1;
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
                FontFamily = new FontFamily("Segoe UI");
                Cursor = Cursors.Cross;
                Content = root;
                mask.Fill = new SolidColorBrush(Color.FromArgb(145, 3, 8, 20));
                root.Children.Add(mask);
                root.Children.Add(layer);
                layer.IsHitTestVisible = false;
                edges.BorderThickness = new Thickness(2);
                edges.BorderBrush = teal;
                edges.Visibility = Visibility.Collapsed;
                layer.Children.Add(edges);
                measure.Visibility = Visibility.Collapsed;
                measure.Background = ink;
                measure.Foreground = teal;
                measure.FontWeight = FontWeights.SemiBold;
                measure.Padding = new Thickness(10, 5, 10, 5);
                layer.Children.Add(measure);
                guide.HorizontalAlignment = HorizontalAlignment.Center;
                guide.VerticalAlignment = VerticalAlignment.Top;
                guide.Margin = new Thickness(14, 30, 14, 0);
                guide.Background = ink;
                guide.BorderBrush = new SolidColorBrush(Color.FromRgb(47, 79, 92));
                guide.BorderThickness = new Thickness(1);
                guide.Padding = new Thickness(22, 15, 22, 17);
                guide.CornerRadius = new CornerRadius(14);
                var labels = new StackPanel();
                labels.Children.Add(new TextBlock
                {
                    Text = "SONARTECH    /    ALAN SEÇİMİ", Foreground = teal,
                    FontWeight = FontWeights.Bold, FontSize = 11
                });
                labels.Children.Add(new TextBlock
                {
                    Text = "Drop satırlarını çevrele", FontSize = 20,
                    FontWeight = FontWeights.SemiBold, Foreground = Brushes.White,
                    Margin = new Thickness(0, 3, 0, 5)
                });
                message.Foreground = new SolidColorBrush(Color.FromRgb(192, 209, 226));
                message.TextWrapping = TextWrapping.Wrap;
                message.Text = "Tek ekranda sürükleyip bırak. İptal etmek için Esc tuşuna bas.";
                labels.Children.Add(message);
                guide.Child = labels;
                root.Children.Add(guide);
                SizeChanged += delegate { Draw(Rect.Empty); };
                Closed += delegate { done(null); };
                LostMouseCapture += delegate
                {
                    if (!anchor.HasValue) return;
                    anchor = null;
                    guide.Visibility = Visibility.Visible;
                    Draw(Rect.Empty);
                };
                PreviewKeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.Key == Key.Escape) { e.Handled = true; done(null); }
                };
                PreviewMouseRightButtonDown += delegate { done(null); };
                PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
                {
                    if (!CaptureMouse()) return;
                    anchor = e.GetPosition(root);
                    guide.Visibility = Visibility.Collapsed;
                };
                PreviewMouseMove += delegate(object sender, MouseEventArgs e)
                {
                    if (anchor.HasValue) Draw(Region(e.GetPosition(root)));
                };
                PreviewMouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    if (!anchor.HasValue) return;
                    var area = Pixels(Region(e.GetPosition(root)));
                    anchor = null;
                    ReleaseMouseCapture();
                    var why = Invalid(area);
                    if (why == null) { done(area); return; }
                    message.Text = why + "   ·   Esc ile vazgeç.";
                    guide.Visibility = Visibility.Visible;
                    Draw(Rect.Empty);
                };
            }

            internal void Fit()
            {
                // Reapply after the destination monitor has supplied its final DPI.
                Action place = delegate
                {
                    if (IsVisible && !SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1),
                        screen.X, screen.Y, screen.Width, screen.Height, 0x10))
                        throw new InvalidOperationException("Alan seçici bu ekrana yerleştirilemedi.");
                };
                place();
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
                {
                    try { place(); } catch (InvalidOperationException) { done(null); }
                });
            }

            Rect Region(Point end)
            {
                return new Rect(anchor.Value, new Point(
                    Math.Min(root.ActualWidth, Math.Max(0, end.X)),
                    Math.Min(root.ActualHeight, Math.Max(0, end.Y))));
            }

            Area Pixels(Rect r)
            {
                Point a = root.PointToScreen(r.TopLeft), b = root.PointToScreen(r.BottomRight);
                return Area.Intersect(screen, Area.FromLTRB((int)Math.Round(a.X), (int)Math.Round(a.Y),
                    (int)Math.Round(b.X), (int)Math.Round(b.Y)));
            }

            void Draw(Rect hole)
            {
                var dim = new RectangleGeometry(new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                if (hole.IsEmpty)
                {
                    mask.Data = dim;
                    edges.Visibility = measure.Visibility = Visibility.Collapsed;
                    return;
                }
                mask.Data = new CombinedGeometry(GeometryCombineMode.Exclude, dim, new RectangleGeometry(hole));
                edges.Visibility = measure.Visibility = Visibility.Visible;
                edges.Width = hole.Width;
                edges.Height = hole.Height;
                Canvas.SetLeft(edges, hole.Left);
                Canvas.SetTop(edges, hole.Top);
                var pixels = Pixels(hole);
                measure.Text = pixels.Width + " × " + pixels.Height + " px";
                Canvas.SetLeft(measure, Math.Max(0, Math.Min(hole.Left, root.ActualWidth - 140)));
                Canvas.SetTop(measure, hole.Top >= 32 ? hole.Top - 30 : hole.Top + 3);
            }
        }

        public static Task<string[]> ReadAsync(Area area)
        {
            return Task.Run(async delegate
            {
                var error = Invalid(area);
                if (error != null) throw new ArgumentOutOfRangeException("area", error);
                if (!Monitors().Any(m => m.Left <= area.X && m.Top <= area.Y &&
                    (long)area.X + area.Width <= m.Right && (long)area.Y + area.Height <= m.Bottom))
                    throw new InvalidOperationException("Seçilen alan ekranda değil. Alanı yeniden seç.");
                using (var image = new Bitmap(area.Width, area.Height, Image.PixelFormat.Format32bppRgb))
                {
                    try
                    {
                        using (var g = Drawing.Graphics.FromImage(image))
                            g.CopyFromScreen(area.Location, Drawing.Point.Empty, area.Size, Drawing.CopyPixelOperation.SourceCopy);
                    }
                    catch (System.ComponentModel.Win32Exception ex)
                    {
                        throw new InvalidOperationException("Alan okunamadı. Oyun penceresinin görünür olduğunu kontrol et.", ex);
                    }
                    return await Recognize(image).ConfigureAwait(false);
                }
            });
        }

        public static Task<string[]> RecognizeAsync(Bitmap image)
        {
            if (image == null) throw new ArgumentNullException("image");
            return Task.Run(() => Recognize(image));
        }

        static async Task<string[]> Recognize(Bitmap image)
        {
            string error = Invalid(new Area(0, 0, image.Width, image.Height));
            if (error != null) throw new ArgumentException(error, "image");
            OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
                foreach (var language in OcrEngine.AvailableRecognizerLanguages)
                {
                    engine = OcrEngine.TryCreateFromLanguage(language);
                    if (engine != null) break;
                }
            if (engine == null)
                throw new InvalidOperationException("Windows metin tanıma dili eksik. Dil seçeneklerinde OCR desteğini yükle.");

            int w, h;
            byte[] pixels = Prepare(image, (int)OcrEngine.MaxImageDimension, out w, out h);
            if (pixels == null) return new string[0];
            try
            {
                using (var writer = new DataWriter())
                {
                    writer.WriteBytes(pixels);
                    using (var bitmap = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),
                        BitmapPixelFormat.Gray8, w, h, BitmapAlphaMode.Ignore))
                    {
                        // Use WinRT directly, without requiring the Windows SDK reference assembly.
                        var operation = engine.RecognizeAsync(bitmap);
                        var completion = new TaskCompletionSource<OcrResult>(TaskCreationOptions.RunContinuationsAsynchronously);
                        operation.Completed = delegate(IAsyncOperation<OcrResult> op, AsyncStatus status)
                        {
                            try { completion.TrySetResult(op.GetResults()); }
                            catch (Exception ex) { completion.TrySetException(ex); }
                        };
                        var result = await completion.Task.ConfigureAwait(false);
                        return GroupRows(result);
                    }
                }
            }
            catch (COMException ex)
            {
                throw new InvalidOperationException("Windows metin tanıma işlemi başarısız. Alanı ve dil paketini kontrol et.", ex);
            }
        }

        // Increase the contrast of small, coloured text over a dark or translucent game panel.
        static byte[] Prepare(Bitmap input, int max, out int width, out int height)
        {
            int w = input.Width, h = input.Height;
            int scale = 1;
            if (w * 2 + 24 <= max && h * 2 + 24 <= max && w * h < 800000) scale = 2;
            if (w * 3 + 24 <= max && h * 3 + 24 <= max && w * h < 220000) scale = 3;
            width = scale * w + 24;
            height = scale * h + 24;
            if (width > max || height > max) throw new InvalidOperationException("Daha küçük bir alan seç.");
            var histogram = new int[256];
            var gray = new byte[w * h];
            var row = new byte[w * 4];
            var data = input.LockBits(new Area(0, 0, w, h), Image.ImageLockMode.ReadOnly, Image.PixelFormat.Format32bppRgb);
            try
            {
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    for (int x = 0; x < w; x++)
                    {
                        int b = row[x*4], g = row[x*4+1], r = row[x*4+2];
                        byte light = (byte)((Math.Max(b, Math.Max(g, r))*5 + r + g + b) / 8);
                        gray[y*w+x] = light;
                        histogram[light]++;
                    }
                }
            }
            finally { input.UnlockBits(data); }
            int lo = 0, hi = 255, total = gray.Length;
            for (int n = 0; lo < 255 && (n += histogram[lo]) < total / 2; lo++) { }
            // A single drop can cover less than one percent of a mostly empty panel.
            int glyphPixels = Math.Min(120, Math.Max(12, total / 1200));
            for (int n = 0; hi > 0 && (n += histogram[hi]) < glyphPixels; hi--) { }
            if (hi - lo < 12) return null;
            lo += (hi - lo) / 5;
            int delta = Math.Max(35, hi - lo);
            var map = new byte[256];
            for (int i=0; i<256; i++) map[i] = (byte)(255 - Math.Min(255, Math.Max(0, i - lo) * 255 / delta));
            var output = new byte[width * height];
            for (int i=0; i<output.Length; i++) output[i] = 255;
            for (int y=0; y<h; y++)
            {
                int offset = (12 + y * scale) * width + 12;
                for (int x=0; x<w; x++)
                {
                    byte value = map[gray[y*w+x]];
                    for (int k=0; k<scale; k++) output[offset++] = value;
                }
                int begin = offset - w * scale;
                for (int k=1; k<scale; k++) System.Buffer.BlockCopy(output, begin, output, begin + k * width, scale * w);
            }
            return output;
        }

        // OCR sometimes returns the item and its count in separate columns.
        static string[] GroupRows(OcrResult result)
        {
            var groups = new List<List<OcrWord>>();
            foreach (var word in result.Lines.SelectMany(l => l.Words).OrderBy(x => x.BoundingRect.Y + x.BoundingRect.Height * .5))
            {
                if (string.IsNullOrWhiteSpace(word.Text)) continue;
                var box = word.BoundingRect;
                if (groups.Count != 0)
                {
                    var group = groups[groups.Count - 1];
                    var prev = group[0].BoundingRect;
                    double dy = Math.Abs((box.Y + box.Height * .5) - (prev.Y + prev.Height * .5));
                    if (dy < Math.Max(box.Height, prev.Height) * .57) { group.Add(word); continue; }
                }
                groups.Add(new List<OcrWord> { word });
            }
            return groups.Select(row => string.Join(" ", row.OrderBy(w => w.BoundingRect.X).Select(w => w.Text))).ToArray();
        }
    }
}
