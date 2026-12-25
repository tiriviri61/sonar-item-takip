using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;
namespace Sonar{
internal static class Preview{
 static void Render(FrameworkElement root,string file,double scale=2){
  TextOptions.SetTextFormattingMode(root,TextFormattingMode.Ideal);
  TextOptions.SetTextRenderingMode(root,TextRenderingMode.Grayscale);
  var size=new Size(root.Width,root.Height);
  root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
  var bmp=new RenderTargetBitmap((int)(size.Width*scale),(int)(size.Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
  bmp.Render(root);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var f=new FileStream(file,FileMode.Create))enc.Save(f);
 }
 [STAThread]static void Main(){
  try{
   var app=new Application();
   string root=Path.Combine(Path.GetFullPath("build"),Guid.NewGuid().ToString("N"));
   string tmp=Path.Combine(root,"setup");
   string link=Path.Combine(root,"Test.lnk");
   var main=new Dashboard(root);
   Render(main.Artboard,"docs/start.png");
   Render(main.Artboard,"build/scaled.png",1.5);
   var fixture=new Book(root);
   var live=fixture.Begin("Apostle","Linate · 2. slot","Örnek parti");
   fixture.Save(live,new Drop{Player="Aster",Item="Magic Stone",Qty=23,Price=2340000});
   fixture.Tick(live,5025);
   var resumed=new Dashboard(root);
   // Preview-only state. No timer, screen reading or game access.
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   typeof(Dashboard).GetField("active",flags).SetValue(resumed,true);
   typeof(Dashboard).GetField("area",flags).SetValue(resumed,new System.Drawing.Rectangle(0,0,640,180));
   typeof(Dashboard).GetField("hint",flags).SetValue(resumed,"");
   typeof(Dashboard).GetMethod("Render",flags|System.Reflection.BindingFlags.DeclaredOnly).Invoke(resumed,null);
   Render(resumed.Artboard,"docs/dashboard.png");
   var banner=Ui.Scene(false,"Apostle");
   var first=((ImageBrush)banner.Background).ImageSource;
   Ui.SetScene(banner,"Troll");
   var second=((ImageBrush)banner.Background).ImageSource;
   Ui.SetScene(banner,"Harpy");
   var third=((ImageBrush)banner.Background).ImageSource;
   if(first==second||second==third||third==first)throw new Exception("Farm scenes did not change");
   Ui.SetScene(banner,"Unlisted");
   if(((ImageBrush)banner.Background).Viewbox.Width>=1)throw new Exception("Missing neutral background");
   Console.WriteLine("Three farm illustrations and neutral fallback checked.");
   var prompt=new FarmPrompt(fixture,live);
   var sheet=prompt.Artboard;sheet.Measure(new Size(sheet.Width,double.PositiveInfinity));sheet.Height=sheet.DesiredSize.Height;
   Render(sheet,"docs/farm.png");
   Run same=FarmPrompt.Start(fixture,live,"  APOSTLE ","Linate  ·  2. slot","2. tur",false);
   if(same!=live||live.Seconds!=5025||live.Drops.Count!=1||live.Note!="2. tur")throw new Exception("Resume mismatch");
   Run other=FarmPrompt.Start(fixture,live,"Troll","El Morad","",false);
   if(other==live||other.Seconds!=0||other.Drops.Count!=0||!live.End.HasValue)throw new Exception("New farm mismatch");
   Run next=FarmPrompt.Start(fixture,other,"Troll","El Morad","",true);
   if(next==other||!other.End.HasValue||next.End.HasValue)throw new Exception("Split mismatch");
   try{FarmPrompt.Start(fixture,next," ","  ","",false);throw new Exception("Empty accepted");}catch(ArgumentException){}
   if(next.End.HasValue||new Book(root).Runs.Count!=3)throw new Exception("Unexpected history");
   Console.WriteLine("Farm resume, change, explicit split, blank and recovery tests passed.");
   var setup=new Setup(true);
   Render(setup.Artboard,"docs/setup.png",2);
   if(!Package.Install(tmp,link)||!Package.Match(tmp)||!File.Exists(link))throw new Exception("Package or shortcut error");
   string expected=Package.Release+".0.0";
   if(typeof(Setup).Assembly.GetName().Version.ToString()!=expected||
      System.Reflection.AssemblyName.GetAssemblyName(Package.Exe(tmp)).Version.ToString()!=expected||
      System.Diagnostics.FileVersionInfo.GetVersionInfo(Package.Exe(tmp)).FileVersion!=expected)
    throw new Exception("The setup label and packaged application versions do not match.");
   if(!Package.Install(tmp,link))throw new Exception("Second installation error");
   var sentinel=Path.Combine(tmp,"personal.txt");File.WriteAllText(sentinel,"keep");
   Package.Remove(tmp,link);
   if(File.Exists(Package.Exe(tmp))||File.Exists(link)||File.ReadAllText(sentinel)!="keep")throw new Exception("Removal error");
   File.WriteAllText(Package.Exe(tmp),"other");
   try{Package.Install(tmp,null);throw new Exception("Overwrite protection failed");}catch(IOException){}
   if(File.ReadAllText(Package.Exe(tmp))!="other")throw new Exception("Changed file");
   Console.WriteLine("Rendered previews, verified install + reinstall + Start link in isolated folder, preserved foreign files.");
   app.Shutdown();
  }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
 }
}
}
