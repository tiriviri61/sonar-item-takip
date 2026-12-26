using System;
using System.Drawing;
using Size=System.Drawing.Size;
using Point=System.Drawing.Point;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using Windows.Foundation;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

namespace Sonar
{
    // Only one top-level HWND. The desktop is never used for this path.
    internal sealed class WindowCapture : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Bounds { public int L,T,R,B; }
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Bounds b, int size);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int length);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        delegate bool WindowCallback(IntPtr hwnd,IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr arg);

        [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IWindowFactory { IntPtr CreateForWindow(IntPtr hwnd,ref Guid iid); }
        [ComImport, Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMemoryBufferByteAccess { void GetBuffer(out IntPtr data,out uint capacity); }

        [DllImport("d3d11.dll",ExactSpelling=true)]
        static extern int D3D11CreateDevice(IntPtr adapter,int driverType,IntPtr software,uint flags,
             IntPtr levels,uint count,uint sdk,out IntPtr device,out int level,out IntPtr context);
        [DllImport("d3d11.dll",ExactSpelling=true)]
        static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr result);

        static IDirect3DDevice Device()
        {
            IntPtr native=IntPtr.Zero,context=IntPtr.Zero,dxgi=IntPtr.Zero,device=IntPtr.Zero;
            try
            {
                int level;
                Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out native,out level,out context));
                var iid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(native,ref iid,out dxgi));
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out device));
                return (IDirect3DDevice)Marshal.GetObjectForIUnknown(device);
            }
            finally
            {
                foreach(IntPtr p in new[]{device,dxgi,context,native})if(p!=IntPtr.Zero)Marshal.Release(p);
            }
        }

        internal static bool IsGame(IntPtr hwnd)
        {
            if(hwnd==IntPtr.Zero || !IsWindowVisible(hwnd))return false;
            var text=new StringBuilder(64);
            GetWindowText(hwnd,text,text.Capacity);
            if(!String.Equals(text.ToString(),"Knight OnLine Client",StringComparison.OrdinalIgnoreCase))return false;
            uint pid;
            GetWindowThreadProcessId(hwnd,out pid);
            try
            {
                using(var p=Process.GetProcessById((int)pid))
                    return String.Equals(p.ProcessName,"KnightOnLine",StringComparison.OrdinalIgnoreCase);
            }
            catch(Exception){return false;}
        }
        internal static IntPtr FindGame()
        {
            IntPtr match=IntPtr.Zero;
            int n=0;
            EnumWindows(delegate(IntPtr h,IntPtr arg){
                if(IsGame(h)){match=h;n++;}
                return true;
            },IntPtr.Zero);
            return n==1?match:IntPtr.Zero;
        }
        internal static Rectangle BoundsOf(IntPtr h)
        {
            Bounds b;
            if(h==IntPtr.Zero || IsIconic(h) || !IsWindowVisible(h) || DwmGetWindowAttribute(h,9,out b,16)!=0)
                return Rectangle.Empty;
            return Rectangle.FromLTRB(b.L,b.T,b.R,b.B);
        }
        internal static Rectangle Relative(Rectangle box,Rectangle screen)
        {
            if(box.IsEmpty || screen.Width<=0 || screen.Height<=0 || !box.Contains(screen))
                throw new InvalidOperationException("Alan oyun penceresinin içinde olmalı. Günlüğü yeniden seç.");
            screen.Offset(-box.X,-box.Y);
            return screen;
        }

        readonly object sync=new object();
        readonly IntPtr owner;
        readonly Size size;
        GraphicsCaptureItem item;
        IDirect3DDevice device;
        Direct3D11CaptureFramePool pool;
        GraphicsCaptureSession session;
        Direct3D11CaptureFrame pending;
        volatile bool closed,failed,disposed;
        readonly Stopwatch last=Stopwatch.StartNew();
        public bool Closed {get{return closed;}}
        public bool Stalled {get{return failed||last.ElapsedMilliseconds>2500;}}
        public bool Valid {get{return !closed&&!disposed&&!failed&&BoundsOf(owner).Size==size;}}
        static void SetOptional(GraphicsCaptureSession s,string name,object value)
        {
            // Optional settings only exist on newer Windows releases. Windows
            // owns the capture indicator and the user's permission decisions.
            var member=typeof(GraphicsCaptureSession).GetProperty(name);
            if(member==null||!member.CanWrite)return;
            try{member.SetValue(s,value,null);}
            catch(System.Reflection.TargetInvocationException){}
            catch(ArgumentException){}
            catch(COMException){}
        }
        public WindowCapture(IntPtr h,Size expected)
        {
            owner=h;size=expected;
            try
            {
                if(!Valid || size.IsEmpty)throw new InvalidOperationException("Pencere boyutu değişti veya oyun küçültüldü.");
                if(!GraphicsCaptureSession.IsSupported())throw new NotSupportedException("Windows pencere yakalamayı desteklemiyor.");
                var factory=(IWindowFactory)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
                var iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
                IntPtr ptr=factory.CreateForWindow(h,ref iid);
                try{item=(GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr);}
                finally{if(ptr!=IntPtr.Zero)Marshal.Release(ptr);}
                var s=item.Size;
                if(s.Width!=size.Width||s.Height!=size.Height)
                    throw new InvalidOperationException("Yakalama boyutu değişti. Oyun alanını yeniden seç.");
                device=Device();
                pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,3,s);
                item.Closed+=OnClosed;
                pool.FrameArrived+=OnFrame;
                session=pool.CreateCaptureSession(item);
                SetOptional(session,"MinUpdateInterval",TimeSpan.FromMilliseconds(160));
                SetOptional(session,"IsCursorCaptureEnabled",false);
                session.StartCapture();
            }
            catch {Dispose();throw;}
        }
        void OnClosed(GraphicsCaptureItem sender,object args){closed=true;}
        void OnFrame(Direct3D11CaptureFramePool sender,object args)
        {
            try
            {
                lock(sync)
                {
                    if(disposed||closed||failed)return;
                    var f=sender.TryGetNextFrame();
                    if(f==null)return;
                    if(pending!=null)pending.Dispose();
                    pending=f;
                }
            }
            catch(Exception){failed=true;}
        }
        // Dequeue the latest frame once, asynchronously copy at OCR cadence, then
        // keep just the selected regions. Never save a game image or read another app.
        internal async Task<Regions> Next(Rectangle log,Rectangle? meter)
        {
            Direct3D11CaptureFrame frame;
            lock(sync){frame=pending;pending=null;}
            if(frame==null)return null;
            using(frame)
            {
                if(!Valid || frame.ContentSize.Width!=size.Width || frame.ContentSize.Height!=size.Height)return null;
                var operation=SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
                var ready=new TaskCompletionSource<SoftwareBitmap>(TaskCreationOptions.RunContinuationsAsynchronously);
                operation.Completed=delegate(IAsyncOperation<SoftwareBitmap> op,AsyncStatus status){
                    try{ready.TrySetResult(op.GetResults());}catch(Exception e){ready.TrySetException(e);}
                };
                using(var bitmap=await ready.Task.ConfigureAwait(false))
                {
                    if(!Valid || bitmap.PixelWidth!=size.Width || bitmap.PixelHeight!=size.Height)return null;
                    if(bitmap.BitmapPixelFormat!=BitmapPixelFormat.Bgra8)throw new InvalidOperationException("Pencere piksel biçimi desteklenmiyor.");
                    using(var source=bitmap.LockBuffer(BitmapBufferAccessMode.Read))
                    using(var reference=source.CreateReference())
                    {
                        var layout=source.GetPlaneDescription(0);
                        IntPtr start;uint length;
                        ((IMemoryBufferByteAccess)(object)reference).GetBuffer(out start,out length);
                        var result=new Regions();
                        try
                        {
                            result.Log=Crop(start,length,layout,log);
                            if(result.Log==null)return null;
                            if(meter.HasValue)result.Meter=Crop(start,length,layout,meter.Value);
                            last.Restart();return result;
                        }
                        catch{result.Dispose();throw;}
                    }
                }
            }
        }
        internal sealed class Regions:IDisposable
        {
            internal Bitmap Log,Meter;
            public void Dispose(){if(Log!=null)Log.Dispose();if(Meter!=null)Meter.Dispose();}
        }
        internal static Bitmap Crop(IntPtr start,uint length,BitmapPlaneDescription plane,Rectangle box)
        {
            if(start==IntPtr.Zero || box.Width<=0||box.Height<=0||box.X<0||box.Y<0 ||
               (long)box.X+box.Width>plane.Width || (long)box.Y+box.Height>plane.Height ||
               plane.StartIndex<0 || plane.Stride<plane.Width*4L ||
               (long)plane.StartIndex+(long)(box.Bottom-1)*plane.Stride+4L*box.Right>Math.Min((long)length,Int32.MaxValue))
                throw new InvalidOperationException("Seçim pencerenin dışında kaldı.");
            var row=new byte[box.Width*4];
            var part=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppRgb);
            try
            {
                var pixels=part.LockBits(new Rectangle(Point.Empty,box.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
                bool visible=false;
                try
                {
                    for(int y=0;y<box.Height;y++)
                    {
                        Marshal.Copy(IntPtr.Add(start,plane.StartIndex+(box.Y+y)*plane.Stride+4*box.X),row,0,row.Length);
                        if(!visible)for(int x=0;x<row.Length;x+=4){
                            if(row[x]>8||row[x+1]>8||row[x+2]>8){visible=true;break;}
                        }
                        Marshal.Copy(row,0,IntPtr.Add(pixels.Scan0,y*pixels.Stride),row.Length);
                    }
                }
                finally{part.UnlockBits(pixels);}
                if(!visible){part.Dispose();return null;}
                return part;
            }
            catch{part.Dispose();throw;}
        }
        public void Dispose()
        {
            lock(sync)
            {
                if(disposed)return;
                disposed=true;
                if(pending!=null){pending.Dispose();pending=null;}
            }
            if(item!=null)item.Closed-=OnClosed;
            if(pool!=null)pool.FrameArrived-=OnFrame;
            if(session!=null)session.Dispose();
            if(pool!=null)pool.Dispose();
            if(device!=null)device.Dispose();
            item=null;
        }
    }
}
