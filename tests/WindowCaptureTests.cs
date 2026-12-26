using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;

namespace Sonar
{
    // Offline geometry and pixel-copy fixtures. No game or graphics device required.
    static class WindowCaptureTests
    {
        static void Expect(bool condition) { if (!condition) throw new Exception("Window crop mismatch"); }
        static void Reject(Action action)
        {
            try { action(); }
            catch (InvalidOperationException) { return; }
            throw new Exception("Invalid crop accepted");
        }
        static void Main()
        {
            var monitor=new Rectangle(-1440,100,1440,810);
            var selected=new Rectangle(-520,450,500,300);
            var relative=WindowCapture.Relative(monitor,selected);
            Expect(relative==new Rectangle(920,350,500,300));
            selected.Offset(1760,-100);monitor.Offset(1760,-100);
            Expect(relative==WindowCapture.Relative(monitor,selected));
            Reject(()=>WindowCapture.Relative(Rectangle.Empty,selected));
            Reject(()=>WindowCapture.Relative(new Rectangle(0,0,800,600),selected));
            Reject(()=>WindowCapture.Relative(monitor,new Rectangle(350,150,0,90)));
            var p=new BitmapPlaneDescription{Width=6,Height=5,Stride=32,StartIndex=12};
            var pixels=new byte[172];
            var ptr=Marshal.AllocHGlobal(pixels.Length);
            var box=new Rectangle(2,1,3,2);
            try
            {
                pixels[12]=255; // Off-region pixels must not make a black crop look readable.
                Marshal.Copy(pixels,0,ptr,pixels.Length);
                Expect(WindowCapture.Crop(ptr,172,p,box)==null);
                pixels[12+32+8+2]=221;
                pixels[12+64+16]=174;
                Marshal.Copy(pixels,0,ptr,pixels.Length);
                using(var part=WindowCapture.Crop(ptr,172,p,box))
                {
                    Expect(part.Size==box.Size);
                    Expect(part.GetPixel(0,0).R==221 && part.GetPixel(2,1).B==174);
                }
                Reject(()=>WindowCapture.Crop(ptr,45,p,box));
                Reject(()=>WindowCapture.Crop(ptr,172,p,new Rectangle(4,0,3,2)));
                Reject(()=>WindowCapture.Crop(ptr,172,p,new Rectangle(-1,0,3,2)));
            }
            finally{Marshal.FreeHGlobal(ptr);}
            Console.WriteLine("Window-relative coordinates, shifted monitor, padded BGRA crop, black frames and bounds passed.");
        }
    }
}
