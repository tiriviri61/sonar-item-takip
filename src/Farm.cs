using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.RegularExpressions;

namespace Sonar {
internal class FarmPrompt: Ui {
 readonly TextBox monster, location, note;
 readonly TextBlock message;
 readonly Button submit, separate;
 readonly Run current;
 readonly Book store;
 public Run Result {get;private set;}
 internal Grid Artboard {get;private set;}

 static string Clean(string s){return Regex.Replace((s??"").Trim(),@"\s+"," ");}
 static string Fold(string s){return Clean(s).ToLower(TR).Replace('ı','i');}
 public static bool Same(Run r,string mob,string zone){
  return r!=null&&(Fold(mob)!=""||Fold(zone)!="")&&Fold(r.Monster)==Fold(mob)&&Fold(r.Location)==Fold(zone);
 }
 public static string Caption(Run r){
  if(r==null)return "Yeni farm";
  string[] values=new[]{r.Monster,r.Location}.Where(x=>!String.IsNullOrWhiteSpace(x)).ToArray();
  return values.Length==0?"İsimsiz farm":String.Join("  ·  ",values);
 }
 static StackPanel Input(string name,TextBox box){
  string key=name=="Canavar"?"monster":name=="Bölge / slot"?"pin":"note";
  return Stack(Pad(Row(Pad(Glyph(key,Gold,14),0,0,7),Label(name)),0,0,0,7),box);
 }
 public FarmPrompt(Book book,Run run){
  current=run;store=book;
  var recent=book.Runs.AsEnumerable().Reverse().Where(r=>!String.IsNullOrWhiteSpace(r.Monster)||!String.IsNullOrWhiteSpace(r.Location))
   .GroupBy(r=>new {M=Fold(r.Monster),L=Fold(r.Location)}).Select(g=>g.First()).Take(3).ToArray();
  var seed=run??recent.FirstOrDefault();
  Width=Math.Min(512,SystemParameters.WorkArea.Width-24);SizeToContent=SizeToContent.Height;
  MaxHeight=SystemParameters.WorkArea.Height-30;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Artboard=GridOf();Artboard.Width=508;Artboard.Background=B(Bg);
  var body=Put(Artboard,Pad(Stack(),20,18,20,20));
  var title=Scene(false,seed==null?null:seed.Monster);title.Height=88;
  Put(title,Pad(Stack(Pad(Row(Gem(7),Pad(Caps("F A R M    O T U R U M U",10),8)),0,0,0,7),
   Serif("Nerede farm yapıyorsun?",22)),20,19));
  body.Children.Add(Ornament(title));
  monster=Field(seed==null?"":seed.Monster,"Canavar");monster.MaxLength=64;
  location=Field(seed==null?"":seed.Location,"Bölge veya slot");location.MaxLength=80;
  note=Field(run==null?"":run.Note,"Oturum notu");note.MaxLength=200;
  if(recent.Length>0){
   var picks=GridOf(recent.Length==1?"Auto *":recent.Length==2?"Auto * *":"Auto * * *");
   Put(picks,Pad(T("Son farm",12,Sub,true),0,0,8));
   int n=1;
   foreach(var r in recent){
    var pick=Btn("",delegate{
     monster.Text=r.Monster;location.Text=r.Location;
     note.Text=Same(current,r.Monster,r.Location)?current.Note:"";note.Focus();
    },"","soft",30);
    string caption=Caption(r);
    pick.Content=T(caption,13,Gold);pick.ToolTip=caption;
    pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    System.Windows.Automation.AutomationProperties.SetName(pick,caption);
    Put(picks,Pad(pick,5),n++);
   }
   body.Children.Add(Pad(picks,0,12,0,0));
  }
  var pair=GridOf("* 12 *");
  Put(pair,Input("Canavar",monster));Put(pair,Input("Bölge / slot",location),2);
  body.Children.Add(Pad(pair,0,15,0,11));
  body.Children.Add(Input("Oturum notu  ·  isteğe bağlı",note));
  message=Wrap("",13,Sub);body.Children.Add(Pad(message,0,11,0,15));
  var buttons=GridOf("* Auto Auto");
  var cancel=Btn("Vazgeç",Close,"","ghost");cancel.HorizontalAlignment=HorizontalAlignment.Left;
  Put(buttons,cancel);
  separate=Put(buttons,Pad(Btn("Yeni oturum",()=>Commit(true)),0,0,9),1);
  submit=Put(buttons,Btn("Başlat",()=>Commit(false),"play","primary"),2);submit.MinWidth=132;submit.IsDefault=true;
  body.Children.Add(buttons);
  monster.TextChanged+=delegate{SetScene(title,monster.Text);UpdateChoice();};location.TextChanged+=delegate{UpdateChoice();};
  UpdateChoice();
  Frame(new ScrollViewer{Content=Artboard,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},"SONARTECH    /    Farm bilgileri",false);
  Loaded+=delegate{monster.Focus();monster.SelectAll();};
  PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Close();}};
 }
 void UpdateChoice(){
  bool ready=Clean(monster.Text)!=""||Clean(location.Text)!="";
  bool resume=Same(current,monster.Text,location.Text);
  string label=resume?"Devam et":"Takibi başlat";
  submit.Content=Row(Glyph("play","#281B0C",16),T("  "+label,13,"#281B0C",true));
  System.Windows.Automation.AutomationProperties.SetName(submit,label);
  submit.IsEnabled=ready;separate.Visibility=resume?Visibility.Visible:Visibility.Collapsed;
  message.Text=!ready?"Canavar veya bölge adından en az birini yaz.":resume?"Devam edersen süre ve toplanan eşyalar korunur.":current==null?"Bu farmın kayıtlarını tarayıcıdaki Farmlar bölümünde bulabilirsin.":"Farm değişti. Önceki oturum kaydedilip yeni bir oturum açılacak.";
  message.Foreground=B(current!=null&&!resume&&ready?Gold:Sub);
 }
 internal static Run Start(Book store,Run current,string mob,string zone,string notes,bool split){
  mob=Clean(mob);zone=Clean(zone);notes=Clean(notes);
  if((mob==""&&zone=="")||mob.Length>64||zone.Length>80||notes.Length>200)
   throw new ArgumentException("Farm bilgilerini kontrol et.");
  if(!split&&Same(current,mob,zone)){
   if(current.Note!=notes)store.Label(current,current.Monster,current.Location,notes);
   return current;
  }
  if(current!=null)store.Finish(current,current.Seconds);
  return store.Begin(mob,zone,notes);
 }
 void Commit(bool split){
  try{
   Result=Start(store,current,monster.Text,location.Text,note.Text,split);
   Close();
  }catch(Exception ex){message.Text=ex.Message;message.Foreground=B(Red);}
 }
}
}
