using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Sonar {
internal class Art {
 [STAThread]static void Main(){
  using(var stream=new FileStream("build/Sonar.ico",FileMode.Create))
  using(var f=new BinaryWriter(stream)){
   int[] sizes={16,24,32,48,64,128,256};
   f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
   int start=6+16*sizes.Length;
   foreach(int size in sizes){
    var element=Ui.Box(new Jewel{Compact=true},Ui.Bg,size/4,Math.Max(1,size/14),Ui.Bg);
    element.Measure(new Size(size,size));element.Arrange(new Rect(0,0,size,size));element.UpdateLayout();
    var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(element);
    var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
    using(var mem=new MemoryStream()){
     enc.Save(mem);f.Write((byte)size);f.Write((byte)size);f.Write((short)0);f.Write((short)1);f.Write((short)32);f.Write((int)mem.Length);f.Write(start);
     long pos=f.BaseStream.Position;f.BaseStream.Position=start;f.Write(mem.ToArray());f.BaseStream.Position=pos;start+=(int)mem.Length;
    }
   }
  }
 }
}
}
