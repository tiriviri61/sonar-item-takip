using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Windows.Automation;
using System.Reflection;
[assembly:AssemblyCompany("SONARTECH")]
[assembly:AssemblyProduct("Sonar Item Takip")]
[assembly:AssemblyTitle("Sonar Item Takip")]
[assembly:AssemblyVersion("0.16.0.0")]
[assembly:AssemblyFileVersion("0.16.0.0")]
namespace Sonar {
internal class Ui : Window {
 public const string Bg="#0A0E15", Rail="#0D121B", PanelBg="#111721", Line="#3F3932", Fg="#F5F0E8", Sub="#AFB5C0", Mint="#69E6C4", Gold="#EACA88", Dull="#181D26", Red="#ED9F8E";
 public static readonly CultureInfo TR=CultureInfo.GetCultureInfo("tr-TR");
 public static Brush B(string s){ var b=(SolidColorBrush)new BrushConverter().ConvertFromString(s); b.Freeze(); return b; }
 public static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
 public static T Pad<T>(T x,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement{x.Margin=M(l,t,r,b);return x;}
 public static TextBlock T(string text,double size=14,string color=Fg,bool strong=false){
  return new TextBlock{Text=text,FontSize=size,Foreground=B(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 public static TextBlock Label(string s){return T(s,12,Sub,true);}
 public static TextBlock Wrap(string s,double size=14,string color=Sub){
  var t=T(s,size,color);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=Math.Round(size*1.5);return t;
 }
 public static StackPanel Stack(params UIElement[] children){var p=new StackPanel();foreach(var c in children)if(c!=null)p.Children.Add(c);return p;}
 public static StackPanel Row(params UIElement[] children){var p=Stack(children);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=VerticalAlignment.Center;return p;}
 static GridLength Len(string v){return (GridLength)new GridLengthConverter().ConvertFromString(null,CultureInfo.InvariantCulture,v);}
 public static Grid GridOf(string cols="",string rows=""){
  var grid=new Grid();
  if(cols!="")foreach(var n in cols.Split(' '))grid.ColumnDefinitions.Add(new ColumnDefinition{Width=Len(n)});
  if(rows!="")foreach(var n in rows.Split(' '))grid.RowDefinitions.Add(new RowDefinition{Height=Len(n)});
  return grid;
 }
 public static T Put<T>(Grid grid,T c,int col=0,int row=0) where T:UIElement{Grid.SetColumn(c,col);Grid.SetRow(c,row);grid.Children.Add(c);return c;}
 public static Border Box(UIElement child,string color=PanelBg,int radius=14,int padding=0,string stroke=Line){
  return new Border{Child=child,Background=B(color),BorderBrush=B(stroke),BorderThickness=new Thickness(color==stroke?0:1),Padding=new Thickness(padding),CornerRadius=new CornerRadius(radius)};
 }
 public static Border Rule(){return new Border{Background=B(Line),Height=1};}
 static readonly ControlTemplate fieldTemplate=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='4'><ScrollViewer Name='PART_ContentHost' Focusable='False' VerticalAlignment='Center'/></Border></ControlTemplate>");
 static readonly Style scrollStyle=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
 <Setter Property='Width' Value='8'/><Setter Property='Template'><Setter.Value>
 <ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
 <Track.DecreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
 <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='t' Margin='1,3,2,3' CornerRadius='3' Background='#385169'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='t' Property='Background' Value='#6B96AC'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
 <Track.IncreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
 </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>");
 public static TextBox Field(string value,string title,double width=double.NaN){
  var tb=new TextBox{Text=value,Background=B("#111721"),Foreground=B(Fg),CaretBrush=B(Gold),SelectionBrush=B("#198979"),FontSize=14,Width=width,Height=38,Padding=M(10,6,9,6),BorderBrush=B("#554A37"),BorderThickness=new Thickness(1),VerticalContentAlignment=VerticalAlignment.Center};
  tb.Template=fieldTemplate;tb.ToolTip=title; AutomationProperties.SetName(tb,title);
  tb.GotKeyboardFocus+=delegate{tb.BorderBrush=B(Gold);}; tb.LostKeyboardFocus+=delegate{tb.BorderBrush=B("#554A37");};return tb;
 }
 public static FrameworkElement Glyph(string key,string color=Fg,double size=17){
  string d;bool fill=false;
  switch(key){
   case "monster":d="M3,2L6,7 10,5H14L18,7 21,2 21,10 19,13V17L14,22H10L5,17V13L3,10Z M7,12L10,13 M17,12L14,13 M10,17H14";break;
   case "pin":d="M12,22C9,18 4,13 4,9A8,8 0 1 1 20,9C20,13 15,18 12,22Z M9,9A3,3 0 1 0 15,9A3,3 0 1 0 9,9Z";break;
   case "tack":d="M10,3L21,14 M12,5L7,10L3,11L13,21L14,17L19,12 M8,16L2,22";break;
   case "note":d="M3,22L14,11 M6,19L6,14 15,5 22,2 20,10 17,13H14L15,15 11,19Z";break;
   case "folder":d="M2,6Q2,5 3,5H9L12,8H21Q22,8 22,9V19Q22,20 21,20H3Q2,20 2,19Z M2,11H22";break;
   case "browser":d="M2,4H22V20H2Z M2,9H22 M6,6.5H6.2 M9,6.5H9.2 M12,6.5H12.2";break;
   case "dashboard":d="M3,3H10V12H3Z M14,3H21V8H14Z M3,16H10V21H3Z M14,12H21V21H14Z";break;
   case "clock":d="M4,7 A9,9 0 1 1 3,14 M3,3V8H8 M12,7V12L16,14";break;
   case "coin":d="M12,2A10,10 0 1 1 11.99,2 M12,6L16,12 12,18 8,12 Z";break;
   case "settings":d="M3,6H9 M14,6H21 M3,17H14 M19,17H21 M9,6A2.5,2.5 0 1 1 9,6.01 M14,17A2.5,2.5 0 1 1 14,17.01";break;
   case "area":d="M3,9V3H9 M15,3H21V9 M21,15V21H15 M9,21H3V15 M8,12H16 M12,8V16";break;
   case "play":d="M6,3L21,12 6,21Z";fill=true;break;
   case "pause":d="M6,4H10V20H6Z M14,4H18V20H14Z";fill=true;break;
   case "stop":d="M5,5H19V19H5Z";fill=true;break;
   case "add":d="M12,4V20 M4,12H20";break;
   case "export":d="M12,2V16 M6,10L12,16 18,10 M3,16V21H21V16";break;
   case "edit":d="M4,15L16,3 21,8 9,20 3,21Z M13,6L18,11";break;
   case "shield":d="M12,2L21,6V11Q21,18 12,22Q3,18 3,11V6Z M8,11L11,14 16,9";break;
   case "user":d="M12,3A4,4 0 1 1 11.99,3 M4,21Q4,14 12,14Q20,14 20,21";break;
   case "crystal":d="M2,9L7,3H17L22,9 12,21Z M2,9H22 M12,21L8,9 12,3 16,9Z";break;
   case "check":d="M4,12L10,18 21,6";break;
   case "chev":d="M5,9L12,16 19,9";break;
   case "close":d="M5,5L19,19 M19,5L5,19";break;
   case "min":d="M4,12H20";break;
   case "max":d="M4,4H20V20H4Z";break;
   case "arrow":d="M9,5L16,12 9,19";break;
   case "chart":d="M4,20V13 M12,20V4 M20,20V9";break;
   case "search":d="M10,3A7,7 0 1 1 9.99,3 M15,15L21,21";break;
   case "box":d="M3,7L12,2 21,7V17L12,22 3,17Z M3,7L12,12 21,7 M12,12V22 M8,4L17,9";break;
   case "hammer":d="M3,17L13,7 16,10 6,20Z M9,5L13,1 23,11 19,15Z";break;
   case "scroll":d="M6,3H18Q21,3 21,8H16 M18,3Q15,3 15,8V18Q15,21 12,21H5Q2,21 2,16H11Q11,21 13,21 M5,16V6Q5,3 6,3 M8,8H12 M8,12H11";break;
   default:d="M12,3A9,9 0 1 1 11.99,3 M12,8V13 M12,16V17";break;
  }
  var p=new Path{Data=Geometry.Parse(d),Stroke=B(color),StrokeThickness=1.75,Fill=fill?B(color):null,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  var c=new Canvas{Width=24,Height=24};c.Children.Add(p);return new Viewbox{Child=c,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 }
 static readonly ControlTemplate buttonTemplate=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5' Padding='{TemplateBinding Padding}'>
 <Grid><Border x:Name='inset' Margin='-11,-2' CornerRadius='3' BorderThickness='1' BorderBrush='#54714D18' Opacity='0'/><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/><Border x:Name='hover' Background='#22FFFFFF' Margin='-6,-3' CornerRadius='6' IsHitTestVisible='False' Opacity='0'/></Grid></Border>
 <ControlTemplate.Triggers><Trigger Property='Tag' Value='primary'><Setter TargetName='inset' Property='Opacity' Value='1'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Opacity' Value='0.62'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.76'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.42'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#FFF0CB'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 public static Button Btn(string text,Action fn,string icon="",string type="soft",double h=38){
  bool primary=type=="primary",nav=type=="nav",active=type=="active",ghost=type=="ghost"||nav||type=="danger";
  var fg=primary?"#281B0C":active?Mint:type=="danger"?Red:ghost?Sub:Fg;
  var c=Row(icon==""?null:Pad(Glyph(icon,!primary&&!ghost&&!active?Gold:fg,nav||active?19:16),0,0,text==""?0:nav||active?13:8),text==""?null:T(text,nav||active?14:13,fg,true));
  var btn=new Button{Content=c,Height=h,Padding=M(text==""?9:13,4,text==""?9:13,4),Cursor=Cursors.Hand,Template=buttonTemplate,HorizontalContentAlignment=nav||active?HorizontalAlignment.Left:HorizontalAlignment.Center,Background=B(primary?Mint:active?"#153735":ghost?"#00000000":Dull),BorderThickness=new Thickness(1),BorderBrush=B(primary?Mint:active?"#1C514C":ghost?"#00000000":"#2A3B50")};
  if(primary){
   btn.Tag="primary";
   btn.Background=Glow(90,"#F9E7B9",0,"#F0CF8B",.45,"#D9AC62",1);
   btn.BorderBrush=B("#FFE9B2");
  }else if(!ghost){
   btn.Background=Gradient("#1B212B","#121822",90);btn.BorderBrush=B("#564A35");
  }
  AutomationProperties.SetName(btn,text==""?icon:text);btn.Click+=delegate{fn();};return btn;
 }
 public static Button IconBtn(string icon,string tip,Action call){
  var btn=Btn("",call,icon,"ghost",31);btn.ToolTip=tip;AutomationProperties.SetName(btn,tip);return btn;
 }
 public static Brush Gradient(string a,string b,double deg=0){return new LinearGradientBrush(((SolidColorBrush)B(a)).Color,((SolidColorBrush)B(b)).Color,deg);}
 public static TextBlock Serif(string title,double size,string color=Fg){
  var t=T(title,size,color);t.FontFamily=new FontFamily("Georgia");return t;
 }
 public static TextBlock Caps(string title,double size=10,string color=Gold){
  var t=T(title,size,color,true);t.FontFamily=new FontFamily("Segoe UI Semibold");return t;
 }
 public static LinearGradientBrush Glow(double angle,params object[] pairs){
  var b=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,angle);b.GradientStops.Clear();
  for(int i=0;i<pairs.Length;i+=2)b.GradientStops.Add(new GradientStop(((SolidColorBrush)B((string)pairs[i])).Color,Convert.ToDouble(pairs[i+1])));
  return b;
 }
 public static FrameworkElement Brand(double size=36){
  var mark=Stack(Caps("S O N A R T E C H",9.5),Pad(Serif("Sonar Item Takip",21),0,1));mark.VerticalAlignment=VerticalAlignment.Center;
  return Row(Pad(new Jewel{Width=size,Height=size,Compact=true},0,0,11),mark);
 }
 public static FrameworkElement Gem(double size=7,string color=Gold){
  var shape=new Path{Data=Geometry.Parse("F0 M5,0L10,5 5,10 0,5Z M5,2L8,5 5,8 2,5Z"),Fill=B(color)};
  return new Viewbox{Width=size,Height=size,Child=shape,VerticalAlignment=VerticalAlignment.Center};
 }
 public static Grid Filigree(){
  var grid=GridOf("* Auto *");
  Put(grid,new Border{Height=1,Background=Glow(0,"#00D5A460",0,"#9DEACA88",1)});
  Put(grid,Pad(Row(Gem(4),Pad(Gem(10),5,0,5),Gem(4)),8,0,8),1);
  Put(grid,new Border{Height=1,Background=Glow(0,"#9DEACA88",0,"#00D5A460",1)},2);
  return grid;
 }
 public static Grid Ornament(Grid content,double inset=0){
  var wrap=GridOf();Put(wrap,content);
  Put(wrap,new Border{Margin=M(inset,inset,inset,inset),BorderBrush=B("#907C6238"),BorderThickness=new Thickness(1),IsHitTestVisible=false});
  foreach(var left in new[]{true,false})foreach(var top in new[]{true,false}){
   var mark=new Path{Stroke=B(Gold),StrokeThickness=.95,Data=Geometry.Parse("M0.5,22V0.5H22 M0.5,10L10,0.5 M6,9L9,6 12,9 9,12Z"),
    VerticalAlignment=top?VerticalAlignment.Top:VerticalAlignment.Bottom,HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right,
    RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(left?1:-1,top?1:-1),IsHitTestVisible=false};
   Put(wrap,Pad(mark,inset,inset,inset,inset));
  }
  return wrap;
 }
 static System.Windows.Media.Imaging.BitmapSource landscape;
 static readonly System.Windows.Media.Imaging.BitmapSource[] scenes=new System.Windows.Media.Imaging.BitmapSource[3];
 static System.Windows.Media.Imaging.BitmapSource Artwork(int strip){
  if(scenes[strip]!=null)return scenes[strip];
  if(landscape==null){
   var asm=Assembly.GetExecutingAssembly();
   using(var stream=asm.GetManifestResourceStream("assets/realms.png")??asm.GetManifestResourceStream("Apostle")){
    if(stream==null)return null;
    var img=new System.Windows.Media.Imaging.BitmapImage();
    img.BeginInit();img.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
    img.StreamSource=stream;img.EndInit();img.Freeze();landscape=img;
   }
  }
  if(landscape.PixelHeight<=340)return landscape;
  var rect=new Int32Rect(0,new[]{0,342,683}[strip],landscape.PixelWidth,340);
  var art=new System.Windows.Media.Imaging.CroppedBitmap(landscape,rect);art.Freeze();
  return scenes[strip]=art;
 }
 public static void SetScene(Grid scene,string monster,bool poster=false){
  var name=(monster??"").Trim().ToLowerInvariant();
  int index=name=="troll"?1:name=="harpy"?2:0;
  bool backdrop=name.Length>0&&index==0&&name!="apostle";
  var art=Artwork(index);
  if(art==null){scene.Background=Gradient("#101722","#363845",45);return;}
  var brush=new ImageBrush(art){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Right,AlignmentY=AlignmentY.Center};
  if(poster)brush.Viewbox=new Rect(.665,0,.139,1);
  else if(backdrop)brush.Viewbox=new Rect(0,0,.36,1);
  brush.Freeze();scene.Background=brush;
 }
 public static Grid Scene(bool poster=false,string monster=null){
  var scene=GridOf();scene.ClipToBounds=true;
  SetScene(scene,monster,poster);
  Put(scene,new Border{Background=poster?
   Glow(90,"#DD0A0E15",0,"#650A0E15",.15,"#000A0E15",.235,"#000A0E15",.52,"#D10A0E15",.76,"#FF0A0E15",1):
   Glow(0,"#FC0F1622",0,"#EE0F1622",.28,"#D7141B26",.51,"#16141B26",.71,"#10141B26",1)});
  return scene;
 }
 public Ui(){
  Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=scrollStyle;Background=B(Bg);Foreground=B(Fg);FontFamily=new FontFamily("Segoe UI");FontSize=14;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
  UseLayoutRounding=true;
 }
 internal Grid Frame(UIElement main,string caption,bool resize,bool minimize=false){
  Title=caption;WindowStyle=WindowStyle.None;ResizeMode=resize?ResizeMode.CanResize:minimize?ResizeMode.CanMinimize:ResizeMode.NoResize;
  if(resize)System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
  var g=GridOf("","34 *");var bar=GridOf("* Auto");bar.Background=B("#080B11");
  var title=Put(bar,Pad(T(caption,12,Sub),14));title.IsHitTestVisible=false;
  bar.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){if(e.OriginalSource!=bar)return;if(e.ClickCount==2&&resize)Toggle();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
  var end=Row(resize||minimize?IconBtn("min","Küçült",()=>WindowState=WindowState.Minimized):null,resize?IconBtn("max","Boyut değiştir",Toggle):null,IconBtn("close","Kapat",Close));
  Put(bar,Pad(end,0,0,6),1);Put(g,bar);Put(g,main,0,1);Content=Box(g,Bg,0,0,"#695333");return g;
 }
 void Toggle(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
}
// Hand-drawn mineral and radar rings shared by the installer, icon and dashboard.
internal class Jewel:FrameworkElement {
 public bool Compact;
 protected override void OnRender(DrawingContext dc){
  double s=Math.Min(ActualWidth,ActualHeight)/(Compact?108:228);
  if(s<=0)return;
  dc.PushTransform(new TranslateTransform(ActualWidth/2,ActualHeight/2));dc.PushTransform(new ScaleTransform(s,s));
  var glow=new RadialGradientBrush(Color.FromArgb(94,24,221,185),Color.FromArgb(0,18,151,168));
  if(!Compact){
   dc.DrawEllipse(glow,null,new Point(),111,111);
   for(int i=0;i<5;i++){
    var pen=new Pen(Ui.B(i==1?"#4F43DFC9":"#2532B89D"),i==1?1.2:0.8);
    dc.DrawEllipse(null,pen,new Point(),57+i*13,57+i*13);
   }
   for(int i=0;i<72;i++){
    double a=i*Math.PI/36, r=i%6==0?103:108;
    dc.DrawLine(new Pen(Ui.B(i%6==0?"#8874EAD9":"#4442BEA9"),1),new Point(r*Math.Cos(a),r*Math.Sin(a)),new Point(111*Math.Cos(a),111*Math.Sin(a)));
   }
   dc.PushTransform(new RotateTransform(-22)); dc.DrawEllipse(null,new Pen(Ui.B("#8051D6BC"),1),new Point(),131,38);dc.Pop();
   foreach(var pt in new[]{new Point(79,-46),new Point(-72,55),new Point(44,79),new Point(-37,-80)}){
    dc.DrawEllipse(Ui.B("#3443EFC4"),null,pt,6,6);dc.DrawEllipse(Ui.B("#FFE2A7"),null,pt,2.4,2.4);
   }
  }
  dc.DrawGeometry(null,new Pen(Ui.B("#EACA88"),4),Geometry.Parse("M-46,7 A47,47 0 0 1 28,-38 M46,-8 A47,47 0 0 1 -27,38"));
  string[] faces={"M0,-36 L28,-11 5,-5Z","M0,-36 L5,-5 -28,-11Z","M-28,-11 L5,-5 0,37Z","M5,-5 L28,-11 0,37Z","M-28,-11 L0,-36 -10,-9Z","M-10,-9 L0,37 5,-5Z"};
  string[] cols={"#FFF3D1","#EBBD6D","#BD833A","#F7D88A","#FFE0A2","#865226"};
  for(int j=0;j<faces.Length;j++)dc.DrawGeometry(Ui.B(cols[j]),null,Geometry.Parse(faces[j]));
  dc.Pop();dc.Pop();
 }
}
}
