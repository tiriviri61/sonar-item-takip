using System;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sonar {
internal partial class Dashboard {
 internal Grid Artboard{get{return work;}}
 string State(){
  if(live==null)return "idle";
  if(!active)return "paused";
  if(covered||warning!="")return "covered";
  return live.Seconds<gapUntil?"gap":"active";
 }
 void OpenPanel(){
  try{
   if(panel==null)panel=new LocalPanel(book,State,UpdateAmount);
   Process.Start(new ProcessStartInfo(panel.Url){UseShellExecute=true});
  }catch(Exception e){Error(e);}
 }
 void UpdateAmount(){
  if(amount!=null)amount.Text=live==null?"0":Num(PartyLog?live.Drops.Count(d=>!d.Excluded):live.Drops.Where(d=>!d.Review).Sum(d=>(long)d.Qty));
 }
 void Render(){
  Title=active?(covered?"Okuma bekliyor":windowMode?"Pencere takibi açık":"Takip açık")+"  •  Sonar Item Takip":"Sonar Item Takip";
  work.Children.Clear();
  var g=Put(work,Pad(GridOf("","42 16 150 14 38 36 1 *"),22,17,22,12));
  var top=Put(g,GridOf("* Auto Auto"));
  Put(top,Brand(40));
  Put(top,Btn("Tarayıcıda aç",OpenPanel,"browser","soft",36),1).ToolTip="Drop listeleri, geçmiş, fiyatlar ve CSV";
  Put(top,Pad(IconBtn("settings","Mesaj kalıbı",Settings),10),2);
  var hero=Scene(false,live==null?null:live.Monster);
  var stats=GridOf("209 178 *","Auto Auto");
  stats.VerticalAlignment=VerticalAlignment.Center;stats.Margin=M(25,0);
  var color=active?Mint:live==null?Sub:Gold;
  var dot=Box(null,color,4,0,color);dot.Width=dot.Height=7;dot.VerticalAlignment=VerticalAlignment.Center;
  dot.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=8,ShadowDepth=0,Color=((SolidColorBrush)B(color)).Color,Opacity=.65};
  var status=Row(dot,Pad(T(active?"Takip açık":live==null?(area.HasValue?"Takibe hazır":"Beklemede"):"Duraklatıldı",13,color,true),8));
  var label=GridOf("Auto *");Grid.SetColumnSpan(label,2);
  Put(label,status);
  if(live!=null){
   string farmName=FarmPrompt.Caption(live);
   var names=GridOf("Auto *");
   Put(names,Pad(Gem(7),14,0,14));
   Put(names,Serif(farmName,15,Fg),1).ToolTip=farmName;
   Put(label,names,1);
  }
  Put(stats,Pad(label,0,0,0,16));
  duration=T(live==null?"00:00:00":Hours(live.Seconds),35,Fg,true);
  amount=T("0",35,Gold,true);UpdateAmount();
  duration.FontFamily=amount.FontFamily=new FontFamily("Bahnschrift");
  var clock=Row(Pad(Glyph("clock",Gold,14),0,0,7),Caps("OTURUM SÜRESİ",11,"#DCD5C7"));
  var total=Row(Pad(Glyph("crystal",Gold,14),0,0,7),Caps(PartyLog?"DROP BİLDİRİMİ":"TOPLAM İTEM",11,"#DCD5C7"));
  var count=Stack(total,Pad(new Viewbox{Child=amount,Height=42,HorizontalAlignment=HorizontalAlignment.Left,StretchDirection=StretchDirection.DownOnly},0,3));
  count.Background=Brushes.Transparent;
  if(live!=null){
   count.Cursor=System.Windows.Input.Cursors.Hand;
   System.Windows.Automation.AutomationProperties.SetName(count,"Anlık droplar");
   count.MouseEnter+=delegate{if(peek!=null)peek.FromCounter(count);};
   count.MouseLeftButtonUp+=delegate{if(peek!=null)peek.Toggle(count);};
  }
  Put(stats,Stack(clock,Pad(duration,0,3)),0,1);
  Put(stats,new Border{BorderBrush=Glow(90,"#00EACA88",0,"#95EACA88",.5,"#00EACA88",1),BorderThickness=M(1),Padding=M(25),Child=count},1,1);
  Put(hero,stats);
  Put(g,Ornament(hero),0,2);
  var areaRow=Put(g,GridOf("* Auto Auto"),0,4);
  Put(areaRow,Row(Pad(Glyph("area",Gold,19),0,0,10),T("Drop alanı",14,Fg,true),Pad(T(AreaString(area),13,Sub),12)));
  var repair=Put(areaRow,Pad(Btn(meterArea.HasValue?"Tamir alanı  ✓":"Tamir alanı",ChooseMeter,"hammer","soft",35),0,0,8),1);
  repair.ToolTip="Kalan Genie Hammer adedi veya silah dayanıklılığı. Seçim için takip duraklatılır.";
  var change=Put(areaRow,Btn(area.HasValue?"Alanı değiştir":"Alan seç",SelectArea,"","soft",35),2);
  if(active)change.ToolTip="Yeniden seçim için takip duraklatılır";
  string message=warning!=""?warning:hint!=""?hint:active?"Seçilen alan takip ediliyor.":live!=null?"Duraklatma sırasında yazılan satırlar kaydedilmez.":area.HasValue?(windowMode?"Oyun arkada kalabilir. Görev çubuğuna küçültme.":"Masaüstü okumasında günlük görünür kalsın."):"Başlamak için oyundaki drop mesajlarını çevrele.";
  signal=Put(g,Pad(T(message,13,warning!=""?Gold:Sub),29,0,0,8),0,5);signal.ToolTip=message;
  Put(g,new Border{Background=Glow(0,"#8E755230",0,"#493B3329",.6,"#8E755230",1)},0,6);
  var foot=Put(g,Pad(GridOf("* Auto Auto"),0,7),0,7);
  Put(foot,Row(Glyph("shield",Gold,16),Pad(T(windowMode?"Pencere  ·  Yerel kayıt":"Ekran  ·  Yerel kayıt",12,Sub,true),7)));
  if(live!=null)Put(foot,Pad(Btn("Bitir",Finish,"stop","danger",41),0,0,10),1);
  var start=Put(foot,Btn(active?"Duraklat":live!=null?"Devam et":"Takibi başlat",Go,active?"pause":"play","primary",43),2);
  start.Width=187;
 }
}
}
