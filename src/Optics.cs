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

        static string Invalid(Area a, bool meter = false)
        {
            if (meter) return a.Width < 10 || a.Height < 10 || a.Width > 600 || a.Height > 110
                ? "Sadece sayaç satırını seç. En az 10 × 10, en fazla 600 × 110 piksel." : null;
            if (a.Width < 80 || a.Height < 20) return "En az 80 × 20 piksel seç.";
            if (a.Width > 2560 || a.Height > 1440 || (long)a.Width * a.Height > 2100000)
                return "Alan çok büyük. Yalnızca drop satırlarını seç.";
            return null;
        }

        public static Area? SelectRegion(string meterLabel = null)
        {
            var frame = new DispatcherFrame();
            var windows = new List<Window>();
            Area? result = null;
            try
            {
                // One overlay per monitor avoids mixing DIP coordinates across different DPIs.
                foreach (var screen in Monitors())
                {
                    var overlay = new Picker(screen, meterLabel, delegate(Area? selection)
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

            internal Picker(Area bounds, string meterLabel, Action<Area?> finish)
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
                    Text = meterLabel ?? "Drop satırlarını çevrele", FontSize = 20,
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
                    var why = Invalid(area, meterLabel != null);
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

        // One in-memory frame per stream. Only isolated party ink may tolerate
        // small changes in brightness. Compare against the last OCR pass so
        // that consecutive changes cannot accumulate unnoticed.
        internal sealed class StreamReader
        {
            internal byte[] Gray;
            internal string[] Lines;
            internal int Reads, PartyPitch;
            internal readonly bool Fine;
            internal readonly bool Party;
            internal int[] RowY=new int[0], CompactY=new int[0], Centers=new int[0];
            internal void LocateRows()
            {
                RowY=Centers.Select(y=>y>=0 && y<CompactY.Length ? CompactY[y] : -1).ToArray();
            }
            internal StreamReader(bool fine = false, bool party = false) { Fine = fine; Party = party; }
            internal bool Same(byte[] gray)
            {
                if (Lines == null || Gray == null || Gray.Length != gray.Length) return false;
                for (int i=0;i<gray.Length;i++)
                    if (gray[i]!=Gray[i] && (!Party || Math.Abs(gray[i]-Gray[i])>14)) return false;
                return true;
            }
        }

        public static Task<string[]> ReadAsync(Area area, bool meter = false)
        {
            return CaptureAsync(area, meter, null);
        }
        internal static Task<string[]> ReadDropsAsync(Area area, StreamReader stream)
        {
            return CaptureAsync(area, false, stream);
        }
        static Task<string[]> CaptureAsync(Area area, bool meter, StreamReader stream)
        {
            return Task.Run(async delegate
            {
                var error = Invalid(area, meter);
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
                    return await Recognize(image, meter, stream).ConfigureAwait(false);
                }
            });
        }

        public static Task<string[]> RecognizeAsync(Bitmap image, bool meter = false)
        {
            if (image == null) throw new ArgumentNullException("image");
            return Task.Run(() => Recognize(image, meter));
        }

        internal static Task<string[]> ReadDropsAsync(Bitmap image, StreamReader stream)
        {
            return Task.Run(() => Recognize(image, false, stream));
        }

        static async Task<string[]> Recognize(Bitmap image, bool meter, StreamReader stream = null)
        {
            string error = Invalid(new Area(0, 0, image.Width, image.Height), meter);
            if (error != null) throw new ArgumentException(error, "image");
            int w, h;
            byte[] pixels = Prepare(image, (int)OcrEngine.MaxImageDimension, out w, out h, stream);
            if (pixels == null)
            {
                if (stream != null && stream.Lines != null) return stream.Lines;
                var empty = new string[0];
                if (stream != null) stream.Lines = empty;
                return empty;
            }
            OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
                foreach (var language in OcrEngine.AvailableRecognizerLanguages)
                {
                    engine = OcrEngine.TryCreateFromLanguage(language);
                    if (engine != null) break;
                }
            if (engine == null)
                throw new InvalidOperationException("Windows metin tanıma dili eksik. Dil seçeneklerinde OCR desteğini yükle.");

            if (meter)
            {
                // A narrow slash often comes back as the digit 1. Only split
                // on a visually verified diagonal between two groups of ink.
                int l, r;
                if (FindSlash(pixels,w,h,out l,out r))
                {
                    var a = new byte[l*h];
                    var b = new byte[(w-r)*h];
                    for (int y=0;y<h;y++)
                    {
                        System.Buffer.BlockCopy(pixels,y*w,a,y*l,l);
                        System.Buffer.BlockCopy(pixels,y*w+r,b,y*(w-r),w-r);
                    }
                    var left = await ReadPixels(engine,a,l,h,l<300).ConfigureAwait(false);
                    var right = await ReadPixels(engine,b,w-r,h,w-r<300).ConfigureAwait(false);
                    if (left.Length!=1 || right.Length!=1) return new string[0];
                    return new[]{left[0]+" / "+right[0]};
                }
            }
            var lines = await ReadPixels(engine,pixels,w,h,meter && w<=264,stream).ConfigureAwait(false);
            if (stream != null) { stream.Lines = lines; stream.Reads++; }
            return lines;
        }

        static bool FindSlash(byte[] src,int w,int h,out int left,out int right)
        {
            left=right=0;
            var ink=new bool[w];
            for(int i=0;i<src.Length;i++) if(src[i]<140) ink[i%w]=true;
            var spans=new List<int[]>();
            for(int x=0;x<w;)
            {
                if(!ink[x]) {x++;continue;}
                int start=x;
                while(x<w && ink[x]) x++;
                spans.Add(new[]{start,x});
            }
            for(int i=1;i<spans.Count-1;i++)
            {
                int a=spans[i][0], b=spans[i][1], top=h, bottom=0;
                for(int y=0;y<h;y++)
                    for(int x=a;x<b;x++) if(src[y*w+x]<140) {top=Math.Min(top,y);bottom=y;}
                int height=bottom-top+1;
                if(height<12 || (b-a)>.64*height || b-a<.18*height) continue;
                double first=0,last=0; bool straight=true;
                for(int y=top;y<=bottom;y++)
                {
                    int n=0,sum=0;
                    for(int x=a;x<b;x++) if(src[y*w+x]<140) {n++;sum+=x;}
                    if(n==0 || n>height*.36) {straight=false;break;}
                    double center=sum/(double)n;
                    if(y==top) first=center;
                    else if(center>last+height*.07) {straight=false;break;}
                    last=center;
                }
                if(!straight || first-last<height*.16 || first-last>height*.55) continue;
                if(left!=0) return false;
                left=a;right=b;
            }
            return left!=0;
        }

        static async Task<string[]> ReadPixels(OcrEngine engine, byte[] pixels, int w, int h, bool framed, StreamReader stream=null)
        {
            if (framed) pixels = FrameDigits(pixels,ref w,h);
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
                        if (framed)
                        {
                            var rows = GroupRows(result);
                            if(rows.Length!=1) return new string[0];
                            string text = rows[0].Trim();
                            if (text.Length <= 4 || !text.StartsWith("88") || !text.EndsWith("88")) return new string[0];
                            return new[]{text.Substring(2,text.Length-4).Trim()};
                        }
                        return GroupRows(result,stream);
                    }
                }
            }
            catch (COMException ex)
            {
                throw new InvalidOperationException("Windows metin tanıma işlemi başarısız. Alanı ve dil paketini kontrol et.", ex);
            }
        }

        // Windows OCR suppresses isolated digits. Add known sentinels outside
        // the selected pixels and reject the reading unless both are intact.
        static byte[] FrameDigits(byte[] src, ref int w, int h)
        {
            int left=w, top=h, right=0, bottom=0;
            for(int y=0; y<h; y++)
                for(int x=0; x<w; x++)
                    if(src[y*w+x]<140)
                    {
                        left=Math.Min(left,x); right=Math.Max(right,x);
                        top=Math.Min(top,y); bottom=Math.Max(bottom,y);
                    }
            if (left>right || top>=bottom) return src;
            int height=bottom-top+1, cap=Math.Max(6,height*3/5), gap=Math.Max(3,height/4);
            int advance=cap+gap, offset=12+2*advance, inner=right-left+1, width=inner+2*offset;
            var positions=new[]{12,12+advance,offset+inner+gap,offset+inner+gap+advance};
            var dst=new byte[width*h];
            for (int i=0;i<dst.Length;i++) dst[i]=255;
            for(int y=top;y<=bottom;y++)
            {
                System.Buffer.BlockCopy(src,y*w+left,dst,y*width+offset,inner);
                double dy=(y-top+.5)/height;
                for(int x=0;x<cap;x++)
                {
                    double a=((x+.5)/cap-.5)*2, b=(dy-(dy<.48?.245:.735))*(dy<.48?4.1:3.8);
                    double d=a*a+b*b;
                    if(d<.2 || d>1) continue;
                    foreach(int pos in positions)
                        dst[y*width+pos+x]=0;
                }
            }
            w=width;
            return dst;
        }

        // Increase the contrast of small, coloured text over a dark or translucent game panel.
        // The party channel and the local pickup line share lavender ink. Keep
        // the latter as a scrolling anchor, but only the named line is a drop.
        struct PartyBand
        {
            internal int Top, Bottom, Left, Right, Peak;
        }

        static byte[] PartyPixels(Bitmap input, int max, out int width, out int height, StreamReader stream)
        {
            int w=input.Width,h=input.Height;
            width=height=0;
            var ink=new byte[w*h];
            var used=new int[h];
            var row=new byte[w*4];
            var data=input.LockBits(new Area(0,0,w,h),Image.ImageLockMode.ReadOnly,Image.PixelFormat.Format32bppRgb);
            try
            {
                for(int y=0;y<h;y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                    for(int x=0;x<w;x++)
                    {
                        int b=row[4*x],g=row[4*x+1],r=row[4*x+2];
                        // Lavender has nearly equal red and green components.
                        // Its blue excess scales with alpha on a dark outline.
                        // Cold textures and pale UI highlights often fail one of these tests.
                        int v=Math.Min(r,g), blue=b-v;
                        // Live lavender (#9B9BFF) has 100 levels of blue excess.
                        // Keep antialiased strokes of this hue and the muted
                        // palette, while rejecting the more saturated SP rows.
                        if(v<27 || v>208 || Math.Abs(r-g)>9 || b-Math.Max(r,g)<13 ||
                           blue*4<v || blue*4>v*3+28) continue;
                        ink[y*w+x]=(byte)v;
                        if(v>=85 && b>=109)used[y]++;
                    }
                }
            }
            finally { input.UnlockBits(data); }
            var bands=new List<PartyBand>();
            for(int y=0;y<h;)
            {
                if(used[y]<3){y++;continue;}
                int first=y,last=y,total=0;
                while(y<h && y-last<=2)
                {
                    if(used[y]>=3){last=y;total+=used[y];}
                    y++;
                }
                // Discard rows cut by the selection edge. Never complete their text.
                if(total<40 || last-first<5 || last-first>=46 || first==0 || last==h-1)continue;
                int left=w,right=-1,peak=0,edges=0;
                for(int yy=first;yy<=last;yy++) for(int x=0;x<w;x++)
                {
                    int v=ink[yy*w+x];
                    if(v<64)continue;
                    if(x==0||x==w-1)edges++;
                    left=Math.Min(x,left);right=Math.Max(x,right);peak=Math.Max(peak,v);
                }
                if(edges>=2 || right-left<15)continue;
                bands.Add(new PartyBand {
                    Top=Math.Max(0,first-2), Bottom=Math.Min(h,last+3),
                    Left=Math.Max(0,left-2), Right=Math.Min(w,right+3), Peak=peak
                });
            }
            int rows=bands.Sum(a=>a.Bottom-a.Top+9);
            if(rows==0)
            {
                stream.Gray=null;
                stream.RowY=stream.Centers=stream.CompactY=new int[0];
                stream.Lines=new string[0];
                return null;
            }
            // Align each row to its first stroke and normalize the contrast
            // independently. Scrolling can then reuse text while updating RowY.
            int pitch=Math.Min(w,((bands.Max(a=>a.Right-a.Left)+15)/16)*16);
            int scale=Math.Min(stream.Fine?3:2,(max-24)/Math.Max(pitch,rows));
            if(scale<1) throw new InvalidOperationException("Daha küçük bir alan seç.");
            width=pitch*scale+24; height=rows*scale+24;
            stream.CompactY=Enumerable.Repeat(-1,height).ToArray();
            var compact=new byte[rows*pitch]; int target=0;
            foreach(var band in bands)
            {
                int count=band.Bottom-band.Top;
                for(int y=0;y<count*scale;y++)stream.CompactY[12+target*scale+y]=(band.Top+band.Bottom)/2;

                for(int y=0;y<count;y++)
                {
                    int dst=(target+y)*pitch,src=(band.Top+y)*w;
                    for(int x=band.Left;x<band.Right;x++)
                        compact[dst++]=(byte)Math.Min(255,Math.Max(0,(ink[src+x]-15)*255/(band.Peak-15)));
                }
                target+=count+9;
            }
            if(stream.PartyPitch==pitch && stream.Same(compact))
            {
                stream.LocateRows();
                return null;
            }
            stream.PartyPitch=pitch;
            stream.Gray=compact;stream.Lines=null;
            var output=new byte[width*height];
            for(int i=0;i<output.Length;i++)output[i]=255;
            for(int y=0;y<rows;y++)
            {
                int start=(12+y*scale)*width+12,pos=start;
                for(int x=0;x<pitch;x++)
                    for(int k=0;k<scale;k++)output[pos++]=(byte)(255-compact[y*pitch+x]);
                for(int k=1;k<scale;k++)System.Buffer.BlockCopy(output,start,output,start+k*width,pitch*scale);
            }
            // A one-pixel edge on the game font would otherwise be a large
            // staircase after enlargement. Smooth only this isolated ink.
            var filtered=(byte[])output.Clone();
            for(int i=width+1;i<filtered.Length-width-1;i++)
            {
                int v=output[i-width-1]+output[i-width+1]+output[i+width-1]+output[i+width+1]+
                    2*(output[i-1]+output[i+1]+output[i-width]+output[i+width])+4*output[i];
                filtered[i]=(byte)(v/16);
            }
            return filtered;
        }

        static byte[] Prepare(Bitmap input, int max, out int width, out int height, StreamReader stream)
        {
            if(stream!=null && stream.Party) return PartyPixels(input,max,out width,out height,stream);
            int w = input.Width, h = input.Height;
            int scale = 1;
            if (w * 2 + 24 <= max && h * 2 + 24 <= max && w * h < 800000) scale = 2;
            if ((stream==null || stream.Fine) && w * 3 + 24 <= max && h * 3 + 24 <= max && w * h < 220000) scale = 3;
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
            if (stream != null)
            {
                if (stream.Same(gray)) return null;
                stream.Gray = gray;
                stream.Lines = null;
            }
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
        static string[] GroupRows(OcrResult result,StreamReader stream=null)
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
            if(stream!=null && stream.Party)
            {
                stream.Centers=groups.Select(row=>(int)row.Average(w=>w.BoundingRect.Y+w.BoundingRect.Height*.5)).ToArray();
                stream.LocateRows();
            }
            return groups.Select(row => string.Join(" ", row.OrderBy(w => w.BoundingRect.X).Select(w => w.Text))).ToArray();
        }
    }
}
