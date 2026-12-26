using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Sonar {
internal partial class Dashboard {
 static ScrollViewer Scroll(UIElement e){return new ScrollViewer{Content=e,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
 Ui Dialog(string title,StackPanel inner){
  var popup=new Ui{Title=title,Owner=this,ShowInTaskbar=false,Width=Math.Min(488,SystemParameters.WorkArea.Width-30),MaxHeight=SystemParameters.WorkArea.Height-26,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  popup.Frame(Scroll(Pad(Stack(Pad(T(title,21,Fg,true),0,0,0,14),inner),24,16,24,24)),"SONARTECH    /    Item Takip",false);
  popup.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape)popup.Close();};return popup;
 }
 bool Confirm(string title,string message,string ok){
  var p=Stack(Wrap(message));var w=Dialog(title,p);bool yes=false;
  var buttons=Row(Btn("Vazgeç",w.Close),Pad(Btn(ok,delegate{yes=true;w.Close();},"","primary"),10));buttons.HorizontalAlignment=HorizontalAlignment.Right;
  p.Children.Add(Pad(buttons,0,24));w.ShowDialog();return yes;
 }
 void Error(Exception ex){MessageBox.Show(this,ex.Message,"Sonar Item Takip",MessageBoxButton.OK,MessageBoxImage.Warning);}
 static StackPanel Entry(string name,TextBox field){return Pad(Stack(Pad(Label(name),0,0,0,5),field),0,0,0,11);}
 void Settings(){
  var group=Stack();
  var w=Dialog("Mesaj kalıbı",group);
  var input=Field(pattern,"Özel mesaj kalıbı");
  var names=Field(roster,"Parti üyeleri");
  var byWindow=new CheckBox{Content="Knight Online penceresini arka planda oku",IsChecked=windowMode,IsEnabled=!active,Foreground=B(Fg),FontSize=14};
  var detail=new CheckBox{Content="Küçük yazılar için 3× büyütme",IsChecked=fine,Foreground=B(Fg),FontSize=14};
  var sample=Field("Nova obtained [Silver Gem] x2","Örnek satır");
  var result=Wrap("",14,Mint);
  var details=Wrap("Otomatik tanıma için kalıbı boş bırak. Özel kalıp örneği  ·  {player} obtained [{item}] x{qty}\nAdet belirtilmediyse satırı inceleme listesine alır. Örnek satır deftere kaydedilmez.",13);
  Action test=delegate{
   try{
    var d=Reader.Parse(sample.Text,input.Text.Trim(),names.Text.Trim());result.Foreground=B(d!=null&&!d.Review?Mint:Gold);
    result.Text=d==null?"Eşleşmedi. Mesajdaki noktalama ve boşlukları kontrol et.":d.Player+"   /   "+d.Item+"   /   "+(d.Qty>0?d.Qty+" adet":"Adet okunamadı")+(d.Review?"   /   İnceleme":"");
   }catch(Exception e){result.Text=e.Message;result.Foreground=B(Gold);}
  };
  input.TextChanged+=delegate{test();};sample.TextChanged+=delegate{test();};names.TextChanged+=delegate{test();};test();
  var save=Btn("Kalıbı kaydet",delegate{
   try{
    var fmt=input.Text.Trim();var list=names.Text.Trim();
    if((fmt+list).Any(Char.IsControl))throw new FormatException("Bilgileri tek satırda yaz.");
    var parsed=new Reader(fmt,list);
    var oldPattern=pattern;var oldRoster=roster;var oldFine=fine;
    var oldMode=windowMode;var oldCrop=crop;
    pattern=fmt;roster=list;fine=detail.IsChecked==true;windowMode=byWindow.IsChecked==true;
    if(oldMode!=windowMode)crop=null;
    try{WriteConfig();}catch{pattern=oldPattern;roster=oldRoster;fine=oldFine;windowMode=oldMode;crop=oldCrop;throw;}
    if(oldMode!=windowMode){ClearMeter();screenOwner=IntPtr.Zero;}
    reader=parsed;epoch++;ResetFrames();w.Close();hint="Okuma ayarları kaydedildi.";Render();
   }catch(Exception e){result.Text=e.Message;result.Foreground=B(Gold);}
  },"check","primary");

  group.Children.Add(byWindow);
  group.Children.Add(Pad(Wrap(active?"Kaynağı değiştirmek için önce takibi duraklat.":"Kapalıysa yalnızca ekranda görünen alan okunur. Oyun içindeki günlüğü açık tut.",13),0,6,0,12));
  group.Children.Add(details);
  group.Children.Add(Pad(Entry("Parti üyeleri  ·  isteğe bağlı",names),0,18));
  group.Children.Add(Wrap("En fazla 8 adı virgülle ayır. Liste dışı adlar incelemeye gider. Boş bırakırsan tüm karakterler izlenir.",13));
  group.Children.Add(Pad(detail,0,16));
  group.Children.Add(Pad(Wrap("Yoğun akışta varsayılan 2× büyütmeyi kullan. Değiştirirsen alan önizlemesini tekrar kontrol et.",13),0,6));
  group.Children.Add(Pad(Row(Btn("Parti dropları",delegate{input.Text="{player} got {item}";sample.Text="Nova got Potion of Soul";test();},"user","soft",32),Pad(T("Mor yazılar · Adet yerine bildirim sayar",12,Sub),9)),0,14));
  group.Children.Add(Pad(Entry("Özel kalıp  ·  isteğe bağlı",input),0,14));
  group.Children.Add(Entry("Deneme satırı",sample));
  group.Children.Add(result);
  group.Children.Add(Pad(Row(save,Pad(Btn("Otomatik tanıma",delegate{input.Text="";test();},"","ghost"),8)),0,19));
  w.ShowDialog();
 }
}
}
