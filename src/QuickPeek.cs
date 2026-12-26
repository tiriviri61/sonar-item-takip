using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Sonar {
 // A read-only projection shared by the live counter and the tray preview.
 internal sealed class PeekModel {
  internal class Entry {
   internal string Item;
   internal Drop[] Hits;
   internal string Last {get{return Hits[0].At.ToString("HH:mm:ss",CultureInfo.InvariantCulture);}}
  }
  internal string Id,Name,Location,State;
  internal int Excluded,Count;
  internal Entry[] Items;
  internal string[] Members;
  internal Entry[] For(string member){
   if(String.IsNullOrEmpty(member))return Items;
   return Items.Select(t=>new Entry{Item=t.Item,Hits=t.Hits.Where(d=>
      String.Equals(d.Player,member,StringComparison.OrdinalIgnoreCase)).ToArray()})
     .Where(t=>t.Hits.Length!=0).OrderByDescending(t=>t.Hits[0].At).ToArray();
  }
  internal static PeekModel Build(Run run,string state,string[] roster=null){
   if(run==null||run.End.HasValue)return null;
   var names=roster??new string[0];
   var current=run.Drops.Where(d=>!d.Excluded && (!d.Review||d.Alert=="fixed"||d.Alert=="party") &&
      (names.Length==0||names.Contains(d.Player,StringComparer.OrdinalIgnoreCase))).OrderByDescending(d=>d.At).ToArray();
   return new PeekModel{
    Id=run.Id,Name=String.IsNullOrWhiteSpace(run.Monster)?"Aktif farm":run.Monster,
    Location=run.Location,State=state,Excluded=run.Drops.Count-current.Length,Count=current.Length,
    Members=names.Concat(current.Select(d=>d.Player)).Where(n=>!String.IsNullOrWhiteSpace(n))
      .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
    Items=current.GroupBy(d=>d.Item,StringComparer.OrdinalIgnoreCase)
      .Select(g=>new Entry{Item=g.Key,Hits=g.ToArray()}).ToArray()
   };
  }
 }
 internal sealed class PeekCard: Ui {
  readonly StackPanel rows=Stack(),details=Stack();
  readonly TextBlock title=Serif("",23), zone=T("",12,Sub),liveText=T("",11,Mint,true);
  readonly TextBlock tally=T("",12,Gold,true), hint=T("",11.5,Sub);
  readonly Grid scene;
  readonly ScrollViewer scroll;
  readonly Border pin;
  readonly Dictionary<string,Border> buttons=new Dictionary<string,Border>(StringComparer.OrdinalIgnoreCase);
  readonly Action dismiss,pinChanged;
  PeekModel model;
  string chosen,member="";
  readonly WrapPanel members=new WrapPanel();
  PeekModel.Entry[] visible=new PeekModel.Entry[0];
  bool locked;
  internal Grid Sheet {get;private set;}
  internal bool Locked{
   get{return locked;}
   set{locked=value;pin.Background=B(value?"#36524B":"#1B2430");pin.Child=Glyph("tack",value?Mint:Sub,14);
     System.Windows.Automation.AutomationProperties.SetName(pin,value?"Sabitlemeyi kaldır":"Listeyi sabitle");}
  }
  internal PeekCard(Action close,Action toggle){
   dismiss=close;pinChanged=toggle;
   WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
   WindowStartupLocation=WindowStartupLocation.Manual;Topmost=true;ShowActivated=false;Focusable=false;
   Title="Anlık droplar • Sonar Item Takip";
   Width=400;SizeToContent=SizeToContent.Height;
   var page=Stack();
   scene=Scene(false,null);scene.Height=93;
   var head=GridOf("* 28 6 28");
   Put(head,Row(Gem(8),Pad(Caps("ANLIK DROPLAR",11),7,0,10),liveText));
   pin=Put(head,ControlBox("tack","Listeyi sabitle",pinChanged),1);
   Put(head,ControlBox("close","Listeyi kapat",dismiss),3);
   title.MaxWidth=331; title.HorizontalAlignment=HorizontalAlignment.Left;
   Put(scene,Pad(Stack(head,Pad(title,0,2,0,1),zone),16,9,15,6));
   page.Children.Add(scene);
   page.Children.Add(Pad(new ScrollViewer{Content=members,MaxHeight=99,Focusable=false,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},12,7,6));
   var hdr=GridOf("* 69 70");
   Put(hdr,Label("Eşya"));Put(hdr,Label("Son geliş"),1);
   Put(hdr,Right(Label("Bildirim")),2);
   page.Children.Add(Pad(hdr,18,9,18,6));
   scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=246,Focusable=false};
   page.Children.Add(Pad(scroll,9,0,9,7));
   var detailView=new ScrollViewer{Content=details,MaxHeight=129,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
   page.Children.Add(Pad(Box(detailView,"#121E29",7,10,"#263B46"),12,0,12,8));
   var foot=GridOf("Auto *");
   Put(foot,tally);Put(foot,Right(hint),1);
   page.Children.Add(Pad(foot,16,0,16,13));
   var panel=GridOf();panel.Background=B(Bg);Put(panel,page);
   Sheet=Ornament(panel);Content=Sheet;
   SourceInitialized+=delegate{
    var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
    if(source!=null)source.AddHook(NoActivation);
   };
  }
  static IntPtr NoActivation(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
   if(msg==0x21){handled=true;return new IntPtr(3);} // WM_MOUSEACTIVATE / MA_NOACTIVATE
   return IntPtr.Zero;
  }
  static TextBlock Right(TextBlock text){text.TextAlignment=TextAlignment.Right;return text;}
  static Border ControlBox(string icon,string name,Action action){
   var b=Box(Glyph(icon,Sub,14),"#1B2430",5,0,"#3D4651");
   b.Height=26;b.Cursor=Cursors.Hand;
   System.Windows.Automation.AutomationProperties.SetName(b,name);
   b.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;action();};
   return b;
  }
  // Use the same embedded name-to-art index as the browser. Never fetch art at runtime.
  static readonly Dictionary<string,string> art=ReadIndex();
  static readonly Dictionary<string,BitmapSource> images=new Dictionary<string,BitmapSource>();
  static Dictionary<string,string> ReadIndex(){
   var index=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   using(var data=typeof(PeekCard).Assembly.GetManifestResourceStream("Panel.html")){
    if(data==null)return index;
    using(var reader=new StreamReader(data)){
     var blob=Regex.Match(reader.ReadToEnd(),@"const itemImages=.*?\{(.*?)\}\)\);",RegexOptions.Singleline);
     foreach(Match m in Regex.Matches(blob.Groups[1].Value,@"""([^""]+)"":\s*""(assets/\d{8}\.(?:png|webp))"""))
      index[m.Groups[1].Value]=m.Groups[2].Value;
    }
   }
   return index;
  }
  internal static BitmapSource Artwork(string name){
   string file;
   if(!art.TryGetValue(Regex.Replace(name.Trim(),@"\s*(?:\(\+\d{1,2}\)|\+\d{1,2})$",""),out file))return null;
   BitmapSource result;
   if(images.TryGetValue(file,out result))return result;
   using(var data=typeof(PeekCard).Assembly.GetManifestResourceStream(file)){
    if(data==null)return null;
    try{
     result=BitmapFrame.Create(data,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
     result.Freeze();
    }catch(NotSupportedException){result=null;}
     catch(FileFormatException){result=null;}
     catch(COMException){result=null;}
    images[file]=result;return result;
   }
  }
  static FrameworkElement Token(string name){
   var artImage=Artwork(name);
   if(artImage==null)return Box(Right(T("—   ",12,Sub)),"#10161F",4,0,"#384455");
   var image=new Image{Source=artImage,Width=31,Height=31,HorizontalAlignment=HorizontalAlignment.Left};
   RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
   return image;
  }
  internal void Choose(string value){
   if(model==null||value==member||value!=""&&!model.Members.Contains(value))return;
   member=value;chosen=null;buttons.Clear();scroll.ScrollToHome();Bind(model,false);
  }
  void Tab(string value,int count){
   bool on=value==member;
   string label=value==""?"Toplam":value;
   var title=T(label,11.5,on?Gold:Fg,true);title.MaxWidth=117;
   var tab=Box(Pad(Row(title,Pad(T(count.ToString(),11.5,on?Gold:Mint,true),5)),7,4,7,4),
        on?"#302920":"#172331",5,0,on?"#9F804A":"#2B3C4E");
   tab.Cursor=Cursors.Hand;
   System.Windows.Automation.AutomationProperties.SetName(tab,label+" · "+count+" bildirim");
   tab.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;Choose(value);};
   members.Children.Add(Pad(tab,0,0,4,4));
  }
  internal void SelectEntry(string item){
   if(model==null)return;
   var group=visible.FirstOrDefault(e=>String.Equals(e.Item,item,StringComparison.OrdinalIgnoreCase));
   if(group==null)return;
   chosen=group.Item;
   foreach(var p in buttons) p.Value.Background=B(p.Key==chosen?"#263846":"#101720");
   details.Children.Clear();
   var header=GridOf("* Auto");
   Put(header,T(chosen,14,Gold,true));Put(header,T(group.Hits.Length+" bildirim",12,Sub),1);
   details.Children.Add(header);
   foreach(var player in group.Hits.GroupBy(d=>d.Player,StringComparer.OrdinalIgnoreCase)){
    var r=GridOf("* Auto 36");
    Put(r,T(player.Key,13,Fg,true));
    Put(r,T(player.First().At.ToString("HH:mm:ss"),12,Sub),1);
    Put(r,Right(T(player.Count().ToString(),13,Mint,true)),2);
    details.Children.Add(Pad(r,0,5));
   }
  }
  internal void Bind(PeekModel next,bool reset){
   reset=reset||model==null||next==null||next.Id!=model.Id;
   string name=next==null?"Açık farm yok":next.Name;
   if(title.Text!=name)SetScene(scene,name);
   title.Text=name;zone.Text=next==null?"Sonar Item Takip":next.Location;
   details.MinHeight=next==null?0:Math.Min(4,next.Members.Length)*22+17;
   model=next;
   if(reset||!next.Members.Contains(member))member="";
   if(reset){chosen=null;buttons.Clear();scroll.ScrollToHome();}
   bool ok=next!=null&&next.State=="active";
   liveText.Text=next==null?"":ok?"●  CANLI":next.State=="paused"?"DURAKLATILDI":"BEKLİYOR";
   liveText.Foreground=B(ok?Mint:Gold);
   members.Children.Clear();
   visible=next==null?new PeekModel.Entry[0]:next.For(member);
   if(next!=null){
    Tab("",next.Count);
    foreach(string person in next.Members)Tab(person,next.For(person).Sum(t=>t.Hits.Length));
   }
   tally.Text=next==null?"SONARTECH":visible.Sum(t=>t.Hits.Length)+" bildirim  ·  "+visible.Length+" çeşit";
   hint.Text=next!=null&&next.Excluded>0?next.Excluded+" satır ayrı  ·  Adet belirsiz":"Eşya ayrıntıları için üzerine gel";
   rows.Children.Clear();details.Children.Clear();
   if(visible.Length==0){
    buttons.Clear();
    rows.Children.Add(Pad(Wrap(next==null?"Takibi başlattığında bu alanda yalnızca aktif farmın eşyaları görünür.":member!=""?member+" için henüz drop görülmedi.":"İlk okunabilen drop bildirimi bekleniyor.",13,Sub),10,12,10,12));
    details.Children.Add(Wrap("Bildirimler envanter adedinden ayrı tutulur.",12,Sub));return;
   }
   var order=buttons.Keys.ToList();
   buttons.Clear();
   foreach(var e in visible.OrderBy(v=>order.Contains(v.Item)?order.IndexOf(v.Item):int.MaxValue)){
    var line=GridOf("37 * 73 64");
    Put(line,Token(e.Item));Put(line,T(e.Item,13.5,Fg,true),1);
    Put(line,T(e.Last,12,Sub),2);Put(line,Right(T(e.Hits.Length.ToString(),15,Mint,true)),3);
    var btn=Box(Pad(line,8,4,10,4),"#101720",5,0,"#101720");
    string pick=e.Item;
    btn.Cursor=Cursors.Hand;
    btn.MouseEnter+=delegate{SelectEntry(pick);};
    System.Windows.Automation.AutomationProperties.SetName(btn,pick+" · "+e.Hits.Length+" bildirim");
    buttons.Add(pick,btn);rows.Children.Add(Pad(btn,0,0,0,2));
   }
   SelectEntry(chosen!=null&&buttons.ContainsKey(chosen)?chosen:visible[0].Item);
  }
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
  internal void Position(Drawing.Point at) {
   var wa=Forms.Screen.FromPoint(at).WorkingArea;
   if(!IsVisible){Left=wa.Left;Top=wa.Top;Opacity=0;Show();}
   for(int pass=0;pass<2;pass++){
    UpdateLayout();
    var src=PresentationSource.FromVisual(this);
    if(src==null)break;
    var scale=src.CompositionTarget.TransformToDevice;
    MaxHeight=Math.Max(185,wa.Height/scale.M22-12);
    int w=(int)Math.Ceiling(ActualWidth*scale.M11),h=(int)Math.Ceiling(ActualHeight*scale.M22);
    int x=Math.Max(wa.Left+5,Math.Min(wa.Right-w-5,at.X-w/2));
    int y=at.Y-h-9>=wa.Top?at.Y-h-9:at.Y+10;
    y=Math.Max(wa.Top+5,Math.Min(wa.Bottom-h-5,y));
    SetWindowPos(new WindowInteropHelper(this).Handle,IntPtr.Zero,x,y,0,0,0x15);
   }
   Opacity=1;
  }
 }

 internal sealed class QuickPeek: IDisposable {
  readonly Func<Run> current;
  readonly Func<string> status;
  readonly Func<string[]> team;
  readonly Forms.NotifyIcon tray;
  readonly Forms.ContextMenuStrip menu;
  readonly Drawing.Icon icon;
  readonly DispatcherTimer poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
  readonly Stopwatch clock=Stopwatch.StartNew();
  PeekCard card;
  FrameworkElement counter;
  Drawing.Point anchor;
  long entered,refresh;
  string signature;
  bool ended;
  internal QuickPeek(Func<Run> get,Func<string> state,Func<string[]> roster,Action exit){
   current=get;status=state;team=roster;
   icon=Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)??Drawing.SystemIcons.Application;
   menu=new Forms.ContextMenuStrip();
   menu.Items.Add("Anlık dropları göster",null,delegate{Open(null);if(card!=null)card.Locked=true;});
   menu.Items.Add("Listeyi gizle",null,delegate{Dismiss();});
   if(exit!=null)menu.Items.Add("Hızlı bakışı kapat",null,delegate{exit();});
   tray=new Forms.NotifyIcon{Icon=icon,ContextMenuStrip=menu,Text="Sonar  •  Anlık droplar",Visible=true};
   tray.MouseMove+=delegate{if(!menu.Visible)Open(null);};
   tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){
    if(e.Button==Forms.MouseButtons.Left)Toggle(null);
    else if(e.Button==Forms.MouseButtons.Right)Dismiss();
   };
   poll.Tick+=delegate{Pulse();};
  }
  void Dismiss(){
   poll.Stop();counter=null;signature=null;
   if(card!=null){card.Locked=false;card.Hide();}
  }
  void Lock(){
   if(card==null)return;
   card.Locked=!card.Locked;entered=clock.ElapsedMilliseconds;
  }
  internal void FromCounter(FrameworkElement el){Open(el);}
  internal void Toggle(FrameworkElement el){Open(el);Lock();}
  void Open(FrameworkElement el){
   if(ended)return;
   entered=clock.ElapsedMilliseconds;
   if(card!=null&&card.IsVisible)return;
   counter=el;anchor=Forms.Cursor.Position;
   if(card==null)card=new PeekCard(Dismiss,Lock);
   Change(true);poll.Start();
  }
  void Change(bool first) {
   var r=current();
   string state=status();
   var names=team();
   var stamp=r==null?"":r.Id+"|"+r.Drops.Count+"|"+state+"|"+r.Monster+"|"+r.Location+"|"+String.Join(",",names)
    +"|"+r.Drops.Aggregate(0,(v,d)=>unchecked(v*31+d.GetHashCode()));
   if(!first&&signature==stamp)return;
   signature=stamp;
   card.Bind(PeekModel.Build(r,state,names),first);
   if(first || !card.IsMouseOver)card.Position(anchor);
  }
  void Pulse(){
   long ms=clock.ElapsedMilliseconds;
   bool inside=card.IsMouseOver || (counter!=null&&counter.IsMouseOver);
   if(!inside && counter==null){
    var p=Forms.Cursor.Position;
    inside=Math.Abs(p.X-anchor.X)<17&&Math.Abs(p.Y-anchor.Y)<17;
   }
   if(inside)entered=ms;
   if(!card.Locked&&ms-entered>700){Dismiss();return;}
   if(ms>=refresh){Change(false);refresh=ms+800;}
  }
  public void Dispose(){
   if(ended)return;ended=true;
   poll.Stop();tray.Visible=false;tray.Dispose();menu.Dispose();
   if(icon!=Drawing.SystemIcons.Application)icon.Dispose();
   if(card!=null)card.Close();
  }
  // Temporary compatibility mode for an already running tracker. No game
  // capture, second writer, web server, or start-up registration is created.
  static bool Legacy(Process other,Process me){
   try{
    if(other.Id==me.Id||other.SessionId!=me.SessionId||!other.MainWindowTitle.Contains("Sonar Item Takip"))return false;
    var version=other.MainModule.FileVersionInfo;
    return version.FileMajorPart==0 && version.FileMinorPart==15;
   }catch(InvalidOperationException){return false;}
    catch(System.ComponentModel.Win32Exception){return false;}
  }
  internal static bool Follow(string home){
   bool created;
   using(var single=new Mutex(true,@"Local\Sonartech.ItemTakip.Peek",out created)){
    if(!created)return false;
    using(var me=Process.GetCurrentProcess())
    using(var host=Process.GetProcessesByName("SonarItemTakip").FirstOrDefault(p=>Legacy(p,me))){
     if(host==null||host.HasExited)return false;
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     Run latest=null;
     string[] names=new string[0];
     string signal="paused";
     long revision=-1;
     var watch=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
     using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\Sonartech.ItemTakip.Peek.Ready"))
     using(var viewer=new QuickPeek(()=>latest,()=>signal,()=>names,()=>app.Shutdown())){
      Action read=delegate{
      if(host.HasExited){app.Shutdown();return;}
      try{
       host.Refresh();
       var title=host.MainWindowTitle;
       signal=title.StartsWith("Pencere takibi açık")||title.StartsWith("Takip açık")?"active":
           title.StartsWith("Okuma bekliyor")?"covered":"paused";
       long length=new FileInfo(Path.Combine(home,"sonar-v1.log")).Length;
       if(length==revision)return;
       ready.Reset();
       var run=new Book(home,true).Runs.LastOrDefault(r=>!r.End.HasValue);
       if(run!=null){
        var settings=File.ReadAllLines(Path.Combine(home,"area.ini"));
        var roster=settings.Length>2 && String.Equals(settings[1].Trim(),"{player} got {item}",StringComparison.OrdinalIgnoreCase)?settings[2]:"";
        names=new PartyNames(roster).Roster.ToArray();
        PartyHistory.Resolve(new[]{run},roster);
       }
       latest=run;revision=length;
       if(run!=null){
        var model=PeekModel.Build(run,signal,names);
        viewer.tray.Text="Sonar  •  "+model.Count+" bildirim  ·  "+model.Members.Length+" karakter";
        ready.Set();
       }else viewer.tray.Text="Sonar  •  Açık farm yok";
      }catch(IOException){revision=-1;ready.Reset();signal="covered";}
       catch(UnauthorizedAccessException){revision=-1;ready.Reset();signal="covered";}
       catch(FormatException){revision=-1;ready.Reset();signal="covered";}
       catch(InvalidOperationException){app.Shutdown();}
      };
      watch.Tick+=delegate{read();};watch.Start();
      app.Startup+=delegate{read();};app.Run();watch.Stop();
     }
     return true;
    }
   }
  }
 }
}
