using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Globalization;
using RectI=System.Drawing.Rectangle;

namespace Sonar {
internal partial class Dashboard: Ui {
 readonly string home;
 Book book;
 Reader reader;
 Optics.StreamReader stream;
 string[] lastLines;
 string roster="";
 bool fine;
 int lastSample=-1, gapUntil;
 Run live;
 LocalPanel panel;
 RectI? area;
 // Bind only to the visible window under the chosen rectangle. No process reads or hooks.
 IntPtr screenOwner;
 bool covered;
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr hwnd,uint kind);
 static IntPtr SourceFor(RectI a){
  IntPtr owner=IntPtr.Zero;
  foreach(var p in new[]{new System.Drawing.Point(a.Left+3,a.Top+3),new System.Drawing.Point(a.Right-4,a.Top+3),new System.Drawing.Point(a.Left+3,a.Bottom-4),new System.Drawing.Point(a.Right-4,a.Bottom-4),new System.Drawing.Point(a.Left+a.Width/2,a.Top+a.Height/2)}){
   IntPtr hwnd=GetAncestor(WindowFromPoint(p),2);
   if(hwnd==IntPtr.Zero||(owner!=IntPtr.Zero&&owner!=hwnd))return IntPtr.Zero;
   owner=hwnd;
  }
  return owner;
 }
 string pattern="", warning="", hint="";
 bool active,busy,closing;
 int epoch,emptyFrames,offset;
 readonly Stopwatch watch=new Stopwatch();
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
 readonly Grid work=GridOf();
 TextBlock duration,amount,signal;
 static string Num(decimal n){return n.ToString("N0",TR);}
 static string Hours(int n){return (n/3600).ToString("00")+":"+((n/60)%60).ToString("00")+":"+(n%60).ToString("00");}
 static string AreaString(RectI? v){return !v.HasValue?"Alan seçilmedi":v.Value.Width+" × "+v.Value.Height+" px";}
 public Dashboard(string folder){
  home=folder;book=new Book(home);LoadConfig();
  live=book.Runs.LastOrDefault(x=>x.End==null);
  if(live!=null){offset=live.Seconds;hint="Yarım kalan oturum duraklatıldı. Devam edebilir veya bitirebilirsin.";}
  Width=Math.Min(666,SystemParameters.WorkArea.Width-16);Height=Math.Min(436,SystemParameters.WorkArea.Height-16);
  work.Width=664;work.Height=400;work.Background=B(Bg);
  Frame(new Viewbox{Child=work,Stretch=Stretch.Uniform},"Sonar Item Takip    /    SONARTECH",false,true);
  timer.Tick+=async delegate{await Step();};
  Closing+=delegate(object o,System.ComponentModel.CancelEventArgs a){
   if(closing)return;
   if(live!=null){
    if(!Confirm("Takibi bitirip kapat","Oturum geçmişe kaydedilecek. Uygulama kapalıyken yeni kayıt alınmaz.","Kaydet ve kapat")){a.Cancel=true;return;}
    try{Pause();book.Finish(live,Seconds());}catch(Exception ex){a.Cancel=true;Error(ex);return;}
   }
   closing=true;timer.Stop();epoch++;if(panel!=null)panel.Dispose();
  };
  StateChanged+=delegate{if(WindowState!=WindowState.Minimized&&active)Render();};
  Render();
 }
 string ConfigFile{get{return Path.Combine(home,"area.ini");}}
 void LoadConfig(){
  if(!File.Exists(ConfigFile))return;
  try{
   var a=File.ReadAllLines(ConfigFile);
   if(a.Length>0&&a[0]!=""){int[] p=a[0].Split(',').Select(Int32.Parse).ToArray();area=new RectI(p[0],p[1],p[2],p[3]);}
   if(a.Length>1)pattern=a[1];
   if(a.Length>2)roster=a[2];
   fine=a.Length>3 && a[3]=="fine";
   new Reader(pattern,roster);
  }catch{area=null;pattern=roster="";fine=false;hint="Ayarlar okunamadı. Ekran alanını tekrar seç.";}
 }
 void WriteConfig(){
  RectI r=area.GetValueOrDefault();
  string spec=area.HasValue?String.Join(",",new[]{r.X,r.Y,r.Width,r.Height}):"";
  File.WriteAllLines(ConfigFile,new[]{spec,pattern,roster,fine?"fine":"fast"});
 }
 void ResetFrames(){
  stream=active?new Optics.StreamReader(fine):null;
  lastLines=null;lastSample=-1;emptyFrames=gapUntil=0;
  if(reader!=null)reader.Reset();
 }
 int Seconds(){return offset+(int)watch.Elapsed.TotalSeconds;}
 void Pause(){
  epoch++;active=false;timer.Stop();watch.Stop();
  ResetFrames();
  if(live!=null){book.Tick(live,Seconds());book.FlushCoverage(live);}
  BreakMeter();
 }
 void Go(){
  if(active){Pause();warning="";hint="";Render();return;}
  if(!area.HasValue){SelectArea();return;}
  reader=new Reader(pattern,roster);
  var prompt=new FarmPrompt(book,live){Owner=this};
  prompt.ShowDialog();
  if(prompt.Result==null){
   if(live!=null&&live.End.HasValue){live=null;Render();}
   return;
  }
  if(prompt.Result!=live){live=prompt.Result;watch.Reset();offset=0;}
  if(live.Costs==null)book.Configure(live,new FarmCosts());
  BreakMeter();
  epoch++;active=true;covered=false;hint=warning="";ResetFrames();
  watch.Start();timer.Start();Render();
  WindowState=WindowState.Minimized;
 }
 void Finish(){
  if(live==null)return;
  if(!Confirm("Oturumu bitir","Bu oturum geçmişe taşınacak. Sonradan kayıtları düzenleyebilir ve CSV olarak alabilirsin.","Oturumu bitir"))return;
  Pause();book.Finish(live,Seconds());live=null;hint="Oturum kaydedildi. Raporları tarayıcıdan açabilirsin.";warning="";covered=false;Render();
 }
 async Task Step(){
  if(!active||busy||closing)return;
  busy=true;
  int generation=epoch;
  try{
   int now=Seconds();
   if(now!=live.Seconds){
    book.Tick(live,now);
    if(duration!=null)duration.Text=Hours(live.Seconds);
   }
   var owner=SourceFor(area.Value);
   if(owner==IntPtr.Zero||owner==new System.Windows.Interop.WindowInteropHelper(this).Handle||(screenOwner!=IntPtr.Zero&&owner!=screenOwner)){
    if(!covered){BreakMeter();ResetFrames();}
    covered=true;warning="Alan kapalı veya pencere değişti. Gerekirse alanı tekrar seç.";
    Title="Okuma bekliyor  •  Sonar Item Takip";
    if(signal!=null){signal.Text=warning;signal.Foreground=B(Gold);}return;
   }
   if(covered){ResetFrames();covered=false;Title="Takip açık  •  Sonar Item Takip";}
   screenOwner=owner;
   var lines=await Optics.ReadDropsAsync(area.Value,stream);
   if(generation!=epoch||!active||closing)return;
   if(SourceFor(area.Value)!=owner){covered=true;BreakMeter();ResetFrames();return;}
   bool changed=!Object.ReferenceEquals(lastLines,lines);
   if(changed){
    lastLines=lines;
    var drops=reader.Feed(lines);
    if(reader.LostOverlap)gapUntil=now+10;
    foreach(var d in drops)book.Save(live,d);
    if(drops.Count>0)UpdateAmount();
   }
   if(lastSample==now)return;
   lastSample=now;
   emptyFrames=lines.Length==0?emptyFrames+1:0;
   warning=emptyFrames>=3?"Yazı okunamıyor. Seçili alanı kontrol et.":"";
   await SampleMeter(generation,owner);
   if(generation!=epoch||!active||closing)return;
   if(signal!=null){
    bool gap=now<gapUntil && warning=="";
    signal.Text=gap?"Satırlar eşleşmedi. Drop kaçmış olabilir. Daha fazla satırı görünür tut.":
     (warning==""?"Son okuma  "+DateTime.Now.ToString("HH:mm:ss"):warning)+(meterStatus==""?"":"    ·    "+meterStatus);
    signal.ToolTip=signal.Text;
    signal.Foreground=B(warning==""&&!gap?Sub:Gold);
   }
  }catch(Exception ex){
   if(generation!=epoch)return;
   try{Pause();}catch{}
   hint="Takip duraklatıldı. "+ex.Message;Render();
   if(WindowState==WindowState.Minimized)Title="Takip duraklatıldı  •  Sonar Item Takip";
  }finally{busy=false;}
 }
 async void SelectArea(){
  if(active){Pause();warning="";Render();}
  try{
   Hide();await Task.Delay(280);
   var selection=Optics.SelectRegion();
   if(selection.HasValue){
    await Task.Delay(280);
    var target=SourceFor(selection.Value);
    if(target==IntPtr.Zero)throw new InvalidOperationException("Alanı tek bir pencerenin içinde seç.");
    if(screenOwner!=target)ClearMeter();
    screenOwner=target;area=selection;WriteConfig();
    var lines=await Optics.ReadDropsAsync(area.Value,new Optics.StreamReader(fine));
    Show();Activate();Preview(lines);
    hint="Alan kaydedildi. Oyunda aynı konumun görünür kalması gerekiyor.";
   }
  }catch(Exception e){Show();Error(e);}
  finally{Show();Activate();Render();}
 }
 void Preview(string[] lines){
  var list=Stack();int found=0;
  foreach(string s in lines){
   var d=Reader.Parse(s,pattern,roster);
   if(d!=null)found++;
   list.Children.Add(Pad(Wrap(s,13,d==null?Sub:d.Review?Gold:Mint),0,4,0,4));
  }
  if(lines.Length==0)list.Children.Add(Wrap("Yazı okunamadı. Mesajlar görünürken alanı tekrar seç."));
  var pane=Stack(Wrap("Görüntü kaydedilmedi. Yeşil satırlar eşleşti, sarı satırlar inceleme gerektiriyor. Bu önizleme oturuma eklenmez."),Pad(Box(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=180},Bg,9,12),0,14,0,10),T(found+" eşleşme  /  "+lines.Length+" satır",14,Mint,true));
  var w=Dialog("Okuma önizlemesi",pane);
  var controls=Row(Btn("Mesaj kalıbı",delegate{w.Close();Settings();},"settings","soft"),Pad(Btn("Tamam",w.Close,"check","primary"),10));
  controls.HorizontalAlignment=HorizontalAlignment.Right;pane.Children.Add(Pad(controls,0,20));w.ShowDialog();
 }

}
internal static class Program {
 [STAThread] static void Main(){
  bool created;
  using(var one=new Mutex(true,@"Local\Sonartech.ItemTakip.0",out created)){
   if(!created){MessageBox.Show("Sonar Item Takip zaten açık.","SONARTECH");return;}
   try{
    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
    var home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sonartech","ItemTakip","Data");
    var window=new Dashboard(home);
    app.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs e){
     if(e.Exception is IOException||e.Exception is UnauthorizedAccessException){MessageBox.Show(e.Exception.Message,"Kayıt hatası");e.Handled=true;}
    };
    app.Run(window);
   }catch(Exception ex){MessageBox.Show(ex.Message,"Sonar Item Takip  •  Başlatılamadı");}
  }
 }
}
}
