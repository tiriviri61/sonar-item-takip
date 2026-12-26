using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace Sonar {
internal static class Package {
 internal enum State { Missing, Current, Previous, Blocked }
 internal const string Release="0.16";
 const string Sha015="02b0418bdd67133b16978292d633e50b2f24472018897a0dd34941dd45dd8742";
 const string Sha014="7531a90dbf4fceffc68fcc0b1ffd3c555a2f3fcb8503e1f57896310e552ee5a6";
 const string Sha013="6467eb789dba67449291254f33cda3e7b5df5dcd7faec6b9cb3279dffa684c03";
 const string Sha09="125dad2a44c5f8f9c277a6278b65c5f0b9dfd0c45a528442d4ed19146121ec20";
 const string Sha010="f2b71e33c14a2daa16f779891d82275d8fc853088f0d27a1f832257f26523960";
 const string Sha011="42e114938c371b5987473fd6dcfece94961add576f9881b946a293f1ccad1acb";
 const string Sha012="6e3e996401f0ba5aff6781673884719c7b28c37fc317d11cdcae1bdae01b27a0";
 internal static string Folder{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","SONARTECH","Sonar Item Takip");}}
 internal static string Menu{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Sonar Item Takip.lnk");}}
 internal static string Exe(string folder){return Path.Combine(folder,"SonarItemTakip.exe");}
 internal static byte[] Bytes(){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Tracker"))
  using(var ms=new MemoryStream()){
   if(s==null)throw new InvalidDataException("Uygulama paketi bulunamadı.");
   s.CopyTo(ms);return ms.ToArray();
  }
 }
 static void Plain(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Bağlantılı klasöre veya dosyaya işlem yapılmadı.");
 }
 static void CheckTree(string folder){
  for(var d=new DirectoryInfo(folder);d!=null;d=d.Parent)if(d.Exists)Plain(d.FullName);
 }
 internal static bool Match(string folder){
  CheckTree(folder);
  string exe=Exe(folder);if(!File.Exists(exe))return false;
  Plain(exe);byte[] data=Bytes();
  return new FileInfo(exe).Length==data.Length&&File.ReadAllBytes(exe).SequenceEqual(data);
 }
 // Trust the exact previously released binaries, never a file name or version string.
 static string Previous(string path){
  Plain(path);
  using(var input=File.OpenRead(path)){
   if(input.Length!=140288&&input.Length!=188928&&input.Length!=3573760&&input.Length!=3617280&&input.Length!=3623424&&input.Length!=3634688&&input.Length!=3651584)return null;
   using(var sha=SHA256.Create()){
    string digest=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    if(digest==Sha09)return "0.9";
    if(digest==Sha010)return "0.10";
    if(digest==Sha011)return "0.11";
    if(digest==Sha012)return "0.12";
    if(digest==Sha013)return "0.13";
    if(digest==Sha014)return "0.14";
    if(digest==Sha015)return "0.15";
    return null;
   }
  }
 }
 internal static State Inspect(string folder){
  string previous;
  return Inspect(folder,out previous);
 }
 internal static State Inspect(string folder,out string previous){
  previous=null;
  CheckTree(folder);
  string path=Exe(folder);
  if(Directory.Exists(path)||File.Exists(folder))return State.Blocked;
  if(!File.Exists(path))return State.Missing;
  if(Match(folder))return State.Current;
  previous=Previous(path);
  return previous!=null?State.Previous:State.Blocked;
 }
 static string Stage(string folder,byte[] data){
  string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
  bool created=false;
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;stream.Write(data,0,data.Length);stream.Flush(true);
   }
   if(!File.ReadAllBytes(temp).SequenceEqual(data))throw new IOException("Paket doğrulanamadı.");
   return temp;
  }catch{if(created&&File.Exists(temp))File.Delete(temp);throw;}
 }
 // The old and new package occupy the same path. Never touch the data folder or links.
 internal static void Upgrade(string folder,string expected){
  string previous;
  if(Inspect(folder,out previous)!=State.Previous||previous!=expected)
   throw new IOException("Önceki sürüm doğrulanamadı. Güncelleme yapılmadı.");
  string staged=Stage(folder,Bytes());
  try{Swap(folder,staged,previous);}
  finally{if(File.Exists(staged))File.Delete(staged);}
 }
 static void Swap(string folder,string staged,string previous){
  string path=Exe(folder),backup=staged+".bak";
  CheckTree(folder);Plain(staged);
  if(File.Exists(backup)||Directory.Exists(backup)||previous==null||Previous(path)!=previous)
   throw new IOException("Kurulum dosyaları değişti. Güncelleme yapılmadı.");
  bool replaced=false;
  try{
   File.Replace(staged,path,backup);
   replaced=true;
   if(Previous(backup)!=previous||!Match(folder))throw new IOException("Güncelleme doğrulanamadı.");
   File.Delete(backup);
  }catch(Exception error){
   // ReplaceFile can move the original into the backup before reporting an error.
   if(!File.Exists(backup))throw;
   try{
    CheckTree(folder);Plain(backup);
    if(!File.Exists(path))File.Move(backup,path);
    else if(replaced||!File.Exists(staged)){
     Plain(path);
     // If the new file is unrecognizable, preserve it separately during rollback.
     bool known=false;
     try{known=Match(folder);}catch(IOException){}catch(UnauthorizedAccessException){}
     string keep=known?null:Path.Combine(folder,Guid.NewGuid().ToString("N")+".recovery");
     File.Replace(backup,path,keep);
    }else throw new IOException("Kurulum yolu meşgul.");
   }catch(Exception restore){
    throw new IOException("Güncelleme geri alınamadı. Yedek dosya şu konumda bulunuyor. "+backup,restore);
   }
   throw new IOException("Güncelleme tamamlanamadı. Önceki sürüm geri yüklendi.",error);
  }
 }
 static bool Shortcut(string filename,string exe,bool remove){
  if(String.IsNullOrEmpty(filename))return false;
  CheckTree(Path.GetDirectoryName(filename));
  bool exists=File.Exists(filename);
  if(exists)Plain(filename);
  if(!exists&&remove)return false;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
  try{
   dynamic link=shell.CreateShortcut(filename);
   try{
    if(exists){
     if(!String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase)||!String.IsNullOrEmpty((string)link.Arguments)||(string)link.Description!="SONARTECH · Sonar Item Takip")return false;
     if(remove)File.Delete(filename);return true;
    }
    link.TargetPath=exe;link.WorkingDirectory=Path.GetDirectoryName(exe);link.Description="SONARTECH · Sonar Item Takip";link.Save();return true;
   }finally{Marshal.FinalReleaseComObject(link);}
  }finally{Marshal.FinalReleaseComObject(shell);}
 }
 internal static bool Install(string folder,string menu){
  CheckTree(folder);Directory.CreateDirectory(folder);CheckTree(folder);
  string path=Exe(folder);byte[] data=Bytes();
  if(File.Exists(path)){
   if(!Match(folder))throw new IOException("Klasörde farklı bir uygulama dosyası var. Üzerine yazılmadı.");
  }else{
   string staged=Stage(folder,data);
   try{File.Move(staged,path);}finally{if(File.Exists(staged))File.Delete(staged);}
  }
  if(!Match(folder))throw new IOException("Kopya doğrulanamadı.");
  if(menu==null)return true;
  try{return Shortcut(menu,path,false);}catch{return false;}
 }
 internal static void Remove(string folder,string menu){
  if(!Match(folder))throw new IOException("Dosya farklı. Kaldırma yapılmadı.");
  string path=Exe(folder);
  using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){}
  File.Delete(path);
  if(menu!=null&&File.Exists(menu))Shortcut(menu,path,true);
  if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder,false);
 }
}
internal class Setup:Ui {
 readonly Grid host=GridOf();
 bool busy;
 public Setup(bool preview=false){
  Width=Math.Min(816,SystemParameters.WorkArea.Width-15);Height=Math.Min(534,SystemParameters.WorkArea.Height-15);
  host.Background=B(Bg);host.Width=810;host.Height=490;
  Frame(new Viewbox{Child=host},"SONARTECH    /    Sonar Item Takip kurulumu",false);
  Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(busy)e.Cancel=true;};
  var state=Package.State.Missing;
  string previous=null;
  if(!preview){
   try{state=Package.Inspect(Package.Folder,out previous);}
   catch(IOException){state=Package.State.Blocked;}
   catch(UnauthorizedAccessException){state=Package.State.Blocked;}
  }
  Render(state,preview,previous);
 }
 internal Grid Artboard{get{return host;}}
 void Render(Package.State state,bool preview,string previous){
  bool present=state==Package.State.Current,upgrade=state==Package.State.Previous,blocked=state==Package.State.Blocked;
  host.Children.Clear();
  var shell=Put(host,GridOf("306 *"));
  var left=Scene(true);
  var top=Row(new Jewel{Width=36,Height=36,Compact=true},Pad(Caps("S O N A R T E C H",13,"#FFECC2"),10));
  top.VerticalAlignment=VerticalAlignment.Top;top.HorizontalAlignment=HorizontalAlignment.Center;
  Put(left,Pad(top,0,27));
  var logo=Stack(Serif("Sonar Item Takip",29,"#FFF2D5"),Pad(Filigree(),0,11,0,10),Caps(Package.Release+"     /     WINDOWS    64 BIT",11));
  foreach(FrameworkElement e in logo.Children)if(e is TextBlock)e.HorizontalAlignment=HorizontalAlignment.Center;
  logo.VerticalAlignment=VerticalAlignment.Bottom;
  Put(left,Pad(logo,22,0,22,37));
  Put(shell,Ornament(left,10));
  var right=Put(shell,Pad(GridOf("","* Auto"),30,28,30,25),1);
  var heading=Serif(blocked?"Kurulum durduruldu":upgrade?Package.Release+" sürümüne güncelle":present?"Uygulamayı yönet":"Kuruluma hoş geldin",30,Fg);
  var summary=Wrap(blocked?"Kurulum konumundaki dosya doğrulanamadı. Mevcut dosyalar korunuyor.":
   present?Package.Release+" sürümü bilgisayarında. Uygulamayı açabilir veya kayıtlarını koruyarak kaldırabilirsin.":
   "Drop mesajlarını küçük pencereden takip et. Eşya listelerini ve farm geçmişini tarayıcında incele.",15);
  var path=Wrap(preview?@"%LOCALAPPDATA%\Programs\SONARTECH\Sonar Item Takip":Package.Folder,13,Fg);
  var choice=new CheckBox{Content=T("Başlat menüsüne kısayol ekle",14),IsChecked=true,VerticalContentAlignment=VerticalAlignment.Center};
  choice.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'><Border x:Name='b' Width='19' Height='19' BorderBrush='#AF8B4F' BorderThickness='1' Background='#221C15' CornerRadius='5' Margin='0,0,10,0'><Path x:Name='c' Data='M3,9 L7,13 14,5' StrokeThickness='2' Stroke='#281B0C' Opacity='0'/></Border><ContentPresenter VerticalAlignment='Center'/></StackPanel><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='#EACA88'/><Setter TargetName='c' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  choice.Cursor=System.Windows.Input.Cursors.Hand;
  var feedback=Wrap(blocked?"Bu paket yalnızca orijinal 0.9–0.15 sürümlerini güncelleyebilir.":
   upgrade?previous+" sürümü doğrulandı. Güncellemeden önce uygulamayı kapat. Oturumların, fiyatların ve ayarların korunur.":
   present?"Yalnızca bu paketle eşleşen uygulama ve kısayolu kaldırılır.":
   "Yalnızca bu kullanıcı için kurulur. Windows açıldığında otomatik başlamaz. Kaldırmak için bu paketi yeniden aç.",13,blocked?Gold:Sub);
  var panel=Stack(Row(Pad(Gem(8),0,0,8),T(upgrade?"SONARTECH    /    GÜNCELLEME":present?"KURULUM YÖNETİMİ":"SONARTECH    /    KURULUM",11,Gold,true)),Pad(heading,0,12),Pad(summary,0,10,0,21),Row(Pad(Glyph("folder",Gold,15),0,0,7),Label("Kurulum konumu")),Pad(Box(path,PanelBg,4,12,"#4B4031"),0,7,0,14),state==Package.State.Missing?choice:null,Pad(feedback,0,13));
  Put(right,panel);
  var rule=new Border{Background=Glow(0,"#8C997B44",0,"#396A5939",1),Height=1,VerticalAlignment=VerticalAlignment.Bottom};
  Put(right,Pad(rule,0,0,0,17));
  var actions=GridOf("* Auto Auto");
  if(blocked){
   Put(actions,Btn("Kapat",Close,"","primary",42),2);
   Put(right,actions,0,1);
   return;
  }
  Action launch=delegate{try{if(!Package.Match(Package.Folder))throw new IOException("Dosya bu paketle eşleşmedi.");Process.Start(new ProcessStartInfo(Package.Exe(Package.Folder)){UseShellExecute=true});Close();}catch(Exception ex){feedback.Text=ex.Message;}};
  Action<bool> execute=async remove=>{
   if(preview||busy)return;
   if(remove&&MessageBox.Show(this,"Sonar Item Takip kaldırılsın mı? Oturumlar ve fiyatlar korunur.","SONARTECH",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   busy=true;actions.IsEnabled=false;choice.IsEnabled=false;
   bool shortcut=choice.IsChecked==true;
   feedback.Text=remove?"Kaldırılıyor…":upgrade?"Uygulama güncelleniyor…":"Uygulama dosyası doğrulanıyor…";
   try{
    bool ok=await Task.Run(delegate{
     using(var mx=new System.Threading.Mutex(false,@"Local\Sonartech.ItemTakip.0")){
      bool got=false;
      try{
       try{got=mx.WaitOne(0);}catch(System.Threading.AbandonedMutexException){got=true;}
       if(!got)throw new IOException("Önce açık Sonar Item Takip penceresini kapat.");
       if(remove){Package.Remove(Package.Folder,Package.Menu);return true;}
       if(upgrade){Package.Upgrade(Package.Folder,previous);return true;}
       return Package.Install(Package.Folder,shortcut?Package.Menu:null);
      }finally{if(got)mx.ReleaseMutex();}
     }
    });
    heading.Text=remove?"Uygulama kaldırıldı":upgrade?"Güncelleme tamamlandı":"Kurulum tamamlandı";
    summary.Text=remove?"Oturumların ve ayarların bu bilgisayarda korundu.":upgrade?Package.Release+" sürümü hazır. Oturumların, fiyatların ve ayarların korundu.":"İlk oturum için oyundaki drop alanını seç ve okunan satırları kontrol et.";
    choice.Visibility=Visibility.Collapsed;feedback.Text=remove?"":ok?"Uygulama dosyası doğrulandı.":"Uygulama kuruldu. Başlat menüsüne kısayol eklenemedi.";
    feedback.Foreground=B(ok?Mint:Gold);actions.Children.Clear();
    Put(actions,Btn("Kapat",Close,"","ghost"),1);
    if(!remove)Put(actions,Pad(Btn("Uygulamayı aç",launch,"play","primary",42),10),2);
   }catch(Exception ex){feedback.Text=ex.Message;feedback.Foreground=B(Gold);choice.IsEnabled=true;}
   finally{busy=false;actions.IsEnabled=true;}
  };
  if(present)Put(actions,Btn("Kaldır",()=>execute(true),"","danger"),1);
  else Put(actions,Btn("Vazgeç",Close,"","ghost"),1);
  Put(actions,Pad(Btn(present?"Uygulamayı aç":upgrade?"Güncelle":"Kurulumu başlat",present?launch:(Action)(()=>execute(false)),present?"play":"arrow","primary",42),10),2);
  Put(right,actions,0,1);
 }
 [STAThread]static void Main(){new Application().Run(new Setup());}
}
}
