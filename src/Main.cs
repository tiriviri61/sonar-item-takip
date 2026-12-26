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
 PartyReader partyReader;
 Optics.StreamReader stream;
 string[] lastLines;
 string roster="";
 bool fine;
 int lastSample=-1, gapUntil;
 Run live;
 QuickPeek peek;
 LocalPanel panel;
 RectI? area;
 // The rectangle is stored relative to the frame, not to whatever covers the desktop.
 WindowCapture capture;
 bool windowMode=true;
 RectI? crop,meterCrop;
 System.Drawing.Size sourceSize;
 long nextRetry;
 string captureWarning="";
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
 bool PartyLog {get{return String.Equals(pattern.Trim(),"{player} got {item}",StringComparison.OrdinalIgnoreCase);}}
 string lastPickup="";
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
  book.PartyRoster=PartyList();
  PartyHistory.Resolve(book.Runs,roster);
  live=book.Runs.LastOrDefault(x=>x.End==null);
  if(live!=null){offset=live.Seconds;hint="Yarım kalan oturum duraklatıldı. Devam edebilir veya bitirebilirsin.";}
  Width=Math.Min(666,SystemParameters.WorkArea.Width-16);Height=Math.Min(436,SystemParameters.WorkArea.Height-16);
  work.Width=664;work.Height=400;work.Background=B(Bg);
  Frame(new Viewbox{Child=work,Stretch=Stretch.Uniform},"Sonar Item Takip    /    SONARTECH",false,true);
  timer.Tick+=async delegate{await Step();};
  Loaded+=delegate{
   if(peek==null && IsVisible)peek=new QuickPeek(()=>live,State,()=>book.PartyRoster,null);
  };
  Closing+=delegate(object o,System.ComponentModel.CancelEventArgs a){
   if(closing)return;
   if(live!=null){
    if(!Confirm("Takibi bitirip kapat","Oturum geçmişe kaydedilecek. Uygulama kapalıyken yeni kayıt alınmaz.","Kaydet ve kapat")){a.Cancel=true;return;}
    try{Pause();book.Finish(live,Seconds());}catch(Exception ex){a.Cancel=true;Error(ex);return;}
   }
   closing=true;timer.Stop();epoch++;if(panel!=null)panel.Dispose();
   if(peek!=null)peek.Dispose();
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
   windowMode=a.Length<5 || a[4]!="visible";
   if(windowMode && a.Length>=6 && a[5]!="" && area.HasValue){
    var v=a[5].Split(',').Select(Int32.Parse).ToArray();
    sourceSize=new System.Drawing.Size(v[0],v[1]);
    crop=WindowCapture.Relative(new RectI(0,0,v[0],v[1]),new RectI(v[2],v[3],area.Value.Width,area.Value.Height));
   }
   new Reader(pattern,roster);
  }catch{area=null;pattern=roster="";fine=false;hint="Ayarlar okunamadı. Ekran alanını tekrar seç.";}
 }
 string[] PartyList(){return PartyLog?new PartyNames(roster).Roster.ToArray():new string[0];}
 void WriteConfig(){
  RectI r=area.GetValueOrDefault();
  string spec=area.HasValue?String.Join(",",new[]{r.X,r.Y,r.Width,r.Height}):"";
  var binding=crop.HasValue?String.Join(",",new[]{sourceSize.Width,sourceSize.Height,crop.Value.X,crop.Value.Y}):"";
  File.WriteAllLines(ConfigFile,new[]{spec,pattern,roster,fine?"fine":"fast",windowMode?"window":"visible",binding});
  book.PartyRoster=PartyList();
 }
 void StopCapture(){
  var old=capture;capture=null;
  if(old!=null)old.Dispose();
 }
 void BindGame(IntPtr owner,RectI selection){
  if(!WindowCapture.IsGame(owner))throw new InvalidOperationException("Knight Online penceresi bulunamadı. Oyun günlüğünü seç.");
  var bounds=WindowCapture.BoundsOf(owner);
  if(bounds.IsEmpty)throw new InvalidOperationException("Oyunu görev çubuğundan geri getir.");
  var selectionInWindow=WindowCapture.Relative(bounds,selection);
  if(screenOwner!=owner||sourceSize!=bounds.Size)ClearMeter();
  crop=selectionInWindow;sourceSize=bounds.Size;
  screenOwner=owner;area=selection;
 }
 void PrepareGame(){
  var game=WindowCapture.IsGame(screenOwner)?screenOwner:WindowCapture.FindGame();
  if(game==IntPtr.Zero)throw new InvalidOperationException("Tek bir Knight Online penceresi bulunamadı. Alanı yeniden seç.");
  var bounds=WindowCapture.BoundsOf(game);
  if(bounds.IsEmpty)throw new InvalidOperationException("Başlatmak için oyunu görev çubuğundan geri getir.");
  var selected=area.Value;
  if(crop.HasValue){
   if(sourceSize!=bounds.Size)throw new InvalidOperationException("Oyun boyutu değişti. Günlüğü yeniden seç.");
   selected=crop.Value;selected.Offset(bounds.Location);
  }
  BindGame(game,selected);
  WriteConfig();
 }
 void WaitForWindow(string reason){
  if(!covered){BreakMeter();ResetFrames();}
  covered=true;warning=reason;
  Title="Okuma bekliyor  •  Sonar Item Takip";
  if(signal!=null){signal.Text=reason;signal.ToolTip=reason;signal.Foreground=B(Gold);}
 }
 void ResumeWindow(){
  if(!covered)return;
  ResetFrames();covered=false;warning="";
  Title=(windowMode?"Pencere takibi açık":"Takip açık")+"  •  Sonar Item Takip";
 }
 void ResetFrames(){
  if(partyReader!=null && live!=null)
   foreach(var d in partyReader.Collect(watch.ElapsedMilliseconds,true))book.Save(live,d);
  partyReader=active && PartyLog?new PartyReader(roster):null;
  stream=active?new Optics.StreamReader(fine,PartyLog):null;
  lastPickup="";
  lastLines=null;lastSample=-1;emptyFrames=gapUntil=0;
  if(reader!=null)reader.Reset();
 }
 int Seconds(){return offset+(int)watch.Elapsed.TotalSeconds;}
 void Pause(){
  epoch++;active=false;timer.Stop();watch.Stop();
  StopCapture();
  ResetFrames();
  if(live!=null){book.Tick(live,Seconds());book.FlushCoverage(live);}
  BreakMeter();
 }
 void Go(){
  if(active){Pause();warning="";hint="";Render();return;}
  if(!area.HasValue){SelectArea();return;}
  if(windowMode){
   try{PrepareGame();}catch(Exception ex){hint=ex.Message;warning="";Render();return;}
  }
  reader=new Reader(pattern,roster);
  var prompt=new FarmPrompt(book,live){Owner=this};
  prompt.ShowDialog();
  if(prompt.Result==null){
   if(live!=null&&live.End.HasValue){live=null;Render();}
   return;
  }
  if(prompt.Result!=live){live=prompt.Result;watch.Reset();offset=0;}
  StartReader();
 }
 internal void ContinueAfterUpgrade(string id,string end){
  long ticks;
  var last=book.Runs.LastOrDefault();
  if(active||live!=null||last==null||last.Id!=id||!last.End.HasValue||
     !long.TryParse(end,NumberStyles.None,CultureInfo.InvariantCulture,out ticks)||last.End.Value.Ticks!=ticks||
     !windowMode||!crop.HasValue||!area.HasValue||!PartyLog)
   throw new InvalidOperationException("Devam için kayıtlı parti alanı veya kapanış kaydı eşleşmedi.");
  PrepareGame();
  reader=new Reader(pattern,roster);
  live=book.ResumeLast(id,ticks);
  offset=live.Seconds;
  watch.Reset();
  StartReader();
 }
 void StartReader(){
  if(live.Costs==null)book.Configure(live,new FarmCosts());
  BreakMeter();
  epoch++;active=true;covered=false;hint=warning="";ResetFrames();
  nextRetry=0;captureWarning="";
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
   if(windowMode){
    var owner=screenOwner;
    var bounds=WindowCapture.BoundsOf(owner);
    if(bounds.IsEmpty || bounds.Size!=sourceSize || (capture!=null&&capture.Closed)){
     StopCapture();
     WaitForWindow(WindowCapture.IsIconic(owner)?"Oyun küçültüldü. Geri getirdiğinde okuma devam eder.":
      "Oyun penceresi kapandı veya boyutu değişti. Alanı yeniden seç.");return;
    }
    if(capture==null){
     if(watch.ElapsedMilliseconds<nextRetry){WaitForWindow(captureWarning);return;}
     if(!WindowCapture.IsGame(owner)){WaitForWindow("Oyun değişti. Alanı yeniden seç.");return;}
     try{capture=new WindowCapture(owner,sourceSize);}
     catch(Exception ex){
      captureWarning="Pencere okuma açılamadı ("+ex.HResult.ToString("X")+"). "+ex.Message;
      nextRetry=watch.ElapsedMilliseconds+8000;WaitForWindow(captureWarning);return;
     }
    }
    var source=capture;
    WindowCapture.Regions snapshot;
    try{snapshot=await source.Next(crop.Value,lastSample==now?null:meterCrop);}
    catch(Exception ex){
     if(generation!=epoch)return;
     StopCapture();captureWarning="Görüntü kesildi ("+ex.HResult.ToString("X")+"). Yeniden bağlanılıyor.";
     nextRetry=watch.ElapsedMilliseconds+2500;WaitForWindow(captureWarning);return;
    }
    using(snapshot){
     if(generation!=epoch||!active||closing)return;
     if(snapshot==null){
      if(source.Stalled){
       StopCapture();captureWarning="Güncel görüntü alınamadı. Yeniden bağlanılıyor.";
       nextRetry=watch.ElapsedMilliseconds+2000;WaitForWindow(captureWarning);
      }
      return;
     }
     ResumeWindow();
     var lines=await Optics.ReadDropsAsync(snapshot.Log,stream);
     if(generation!=epoch||!active||closing)return;
     if(!source.Valid){WaitForWindow("Oyun görüntüsü bekleniyor.");return;}
     await ProcessRows(lines,generation,owner,now,snapshot.Meter);
    }
   }else{
    var owner=SourceFor(area.Value);
    if(owner==IntPtr.Zero||owner==new System.Windows.Interop.WindowInteropHelper(this).Handle||(screenOwner!=IntPtr.Zero&&owner!=screenOwner)){
     WaitForWindow("Alan kapalı veya pencere değişti. Gerekirse alanı tekrar seç.");return;
    }
    ResumeWindow();screenOwner=owner;
    var lines=await Optics.ReadDropsAsync(area.Value,stream);
    if(generation!=epoch||!active||closing)return;
    if(SourceFor(area.Value)!=owner){WaitForWindow("Alan kapalı. Okuma bekliyor.");return;}
    await ProcessRows(lines,generation,owner,now,null);
   }
  }catch(Exception ex){
   if(generation!=epoch)return;
   try{Pause();}catch{}
   hint="Takip duraklatıldı. "+ex.Message;Render();
   Title="Takip duraklatıldı  •  Sonar Item Takip";
  }finally{busy=false;}
 }
 async Task ProcessRows(string[] lines,int generation,IntPtr owner,int now,System.Drawing.Bitmap meterBitmap){
   if(generation!=epoch||!active||closing)return;
   bool changed=!Object.ReferenceEquals(lastLines,lines);
   if(changed||partyReader!=null){
    lastLines=lines;
    var drops=partyReader==null?reader.Feed(lines):partyReader.Feed(lines,stream.RowY,watch.ElapsedMilliseconds);
    if(reader.LostOverlap&&!PartyLog)gapUntil=now+10;
    if(PartyLog){
     var marker=lines.LastOrDefault(x=>x.StartsWith("Picked up ",StringComparison.OrdinalIgnoreCase));
     if(marker!=null)lastPickup=marker;
    }
    foreach(var d in drops)book.Save(live,d);
    if(drops.Count>0)UpdateAmount();
   }
   if(lastSample==now)return;
   lastSample=now;
   emptyFrames=lines.Length==0?emptyFrames+1:0;
   warning=PartyLog?(emptyFrames>=60?"Parti mesajı görünmüyor. Günlük alanını kontrol et.":""):
    (emptyFrames>=3?"Yazı okunamıyor. Seçili alanı kontrol et.":"");
   await SampleMeter(generation,owner,meterBitmap);
   if(generation!=epoch||!active||closing)return;
   if(signal!=null){
    bool gap=now<gapUntil && warning=="";
    signal.Text=gap?"Satırlar eşleşmedi. Drop kaçmış olabilir. Daha fazla satırı görünür tut.":
     (warning==""?"Son okuma  "+DateTime.Now.ToString("HH:mm:ss"):warning)+(meterStatus==""?"":"    ·    "+meterStatus);
    if(PartyLog && warning==""){
     signal.Text=DateTime.Now.ToString("HH:mm:ss")+"   ·   Parti   ·   "+live.Drops.Count(x=>x.Excluded)+" ayrıldı   ·   "+
       (lastPickup==""?"İlk alım satırı bekleniyor":lastPickup);
    }
    if(windowMode && warning=="" && !gap)signal.Text="Pencere   ·   "+signal.Text;
    signal.ToolTip=signal.Text;
    signal.Foreground=B(warning==""&&!gap?Sub:Gold);
   }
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
    string[] lines;
    if(windowMode){
     BindGame(target,selection.Value);
     using(var preview=new WindowCapture(target,sourceSize)){
      WindowCapture.Regions snap=null;
      for(int i=0;i<30 && snap==null;i++){await Task.Delay(70);snap=await preview.Next(crop.Value,null);}
      if(snap==null)throw new InvalidOperationException("Oyundan görüntü gelmedi. Pencere durumunu kontrol et.");
      using(snap)lines=await Optics.ReadDropsAsync(snap.Log,new Optics.StreamReader(fine,PartyLog));
     }
    }else{
     if(screenOwner!=target)ClearMeter();
     screenOwner=target;area=selection;crop=null;
     lines=await Optics.ReadDropsAsync(area.Value,new Optics.StreamReader(fine,PartyLog));
    }
    WriteConfig();
    Show();Activate();Preview(lines);
    hint=windowMode?"Oyun penceresi bağlandı. Başka pencereler üstünü kapatabilir.":"Alan kaydedildi. Günlük görünür kalsın.";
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
 [STAThread] static void Main(string[] args){
  var home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sonartech","ItemTakip","Data");
  if(args.Length==1&&args[0]=="--current-farm"){QuickPeek.Follow(home);return;}
  bool created;
  using(var one=new Mutex(true,@"Local\Sonartech.ItemTakip.0",out created)){
   if(!created){
    if(!QuickPeek.Follow(home))MessageBox.Show("Sonar Item Takip zaten açık. Anlık droplar için saatin yanındaki Sonar simgesine gel.","SONARTECH");
    return;
   }
   try{
    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
    var window=new Dashboard(home);
    if(args.Length==3 && args[0]=="--continue-session"){
     window.ShowActivated=false;
     window.Loaded+=delegate{
      try{window.ContinueAfterUpgrade(args[1],args[2]);}
      catch(Exception ex){MessageBox.Show(ex.Message,"Sonar Item Takip  •  Devam edilemedi");}
     };
    }
    app.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs e){
     if(e.Exception is IOException||e.Exception is UnauthorizedAccessException){MessageBox.Show(e.Exception.Message,"Kayıt hatası");e.Handled=true;}
    };
    app.Run(window);
   }catch(Exception ex){MessageBox.Show(ex.Message,"Sonar Item Takip  •  Başlatılamadı");}
  }
 }
}
}
