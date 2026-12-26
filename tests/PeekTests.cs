using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sonar{
internal static class PeekTests{
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
 static Drop Add(Run run,string name,string item,int sec){
  var d=new Drop{At=new DateTime(2026,2,1,14,32,0).AddSeconds(sec),Player=name,Item=item,
   Text=name+" got "+item,Review=true};
  run.Drops.Add(d);return d;
 }
 internal static void Render(PeekCard card,string output){
  var sheet=card.Sheet;
  sheet.Measure(new Size(400,Double.PositiveInfinity));
  var size=new Size(400,Math.Ceiling(sheet.DesiredSize.Height));
  sheet.Arrange(new Rect(size));sheet.UpdateLayout();
  var bitmap=new RenderTargetBitmap(800,(int)(size.Height*2),192,192,PixelFormats.Pbgra32);
  bitmap.Render(sheet);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
  using(var f=File.Create(output))png.Save(f);
 }
 [STAThread] public static int Main(string[] args){
  var app=new Application();
  var run=new Run{Id="a",Monster="Giant Golem",Location="Luna  ·  Karus"};
  var other=new Run{Id="b",Monster="Apostle"};
  Add(other,"Nova","Potion of Soul",2);
  Add(run,"Lyra","Larqe Breaker",1);
  Add(run,"Lyra","Large Breaker",4);
  Add(run,"Lyra","Potjon of Soul",9);
  Add(run,"SoIar","Potion ofSoul",12);
  Add(run,"Nova","Rainworm",19);
  Add(run,"Nova","Potion of Soul",23);
  Add(run,"Nova","Iron Bow",30);
  Add(run,"Lyr","Unknown?",31);
  Add(run,"Solar","Elemental Staff",41);
  Add(run,"Lyra","Priest Hacker",42);
  Add(run,"Lyra","Potion of Soul",49);
  Add(run,"Lyra","Potion of Soul",50);
  var confirmed=Add(run,"Nova","Viper Staff",52);
  confirmed.Qty=2;confirmed.Review=false;
  PartyHistory.Resolve(new[]{run,other},"Nova, Lyra, Solar");
  PartyHistory.Resolve(new[]{run,other},"Nova, Lyra, Solar");
  var model=PeekModel.Build(run,"active");
  Check(model.Excluded==3&&model.Count==10,"count or exclusions");
  var party=PeekModel.Build(run,"active",new[]{"Nova","Solar","Lyra","Echo"});
  Check(party.Members.Length==4&&party.For("Echo").Length==0,"member with no drops");
  Check(party.Members.Sum(p=>party.For(p).Sum(i=>i.Hits.Length))==party.Count,"party sum");
  Check(party.For("Lyra").Single(i=>i.Item=="Potion of Soul").Hits.Length==2,"solo totals");
  Check(party.For("Nova").All(i=>i.Hits.All(d=>d.Player=="Nova")),"member isolation");
  Check(PeekCard.Artwork("Iron Bow (+8)")!=null&&PeekCard.Artwork("Unknown")==null,"icon lookup");
  Check(PeekCard.Artwork("Iron Bow +8")==PeekCard.Artwork("Iron Bow"),"art cache");
  Check(PeekCard.Artwork("Priest Chitin Armor Pants")!=null,"armor");
  Check(model.Items.Single(i=>i.Item=="Potion of Soul").Hits.Length==4,"other sessions or repeats included");
  Check(run.Drops[0].Item=="Large Breaker"&&run.Drops[0].Text.Contains("Larqe"),"preserve raw");
  Check(run.Drops[3].Player=="Solar"&&run.Drops[3].Item=="Potion of Soul","normalize");
  Check(!confirmed.Review&&confirmed.Qty==2&&confirmed.Alert==null,"manual edit");
  Check(PeekModel.Build(null,"idle")==null,"idle");
  other.End=DateTime.Now;
  Check(PeekModel.Build(other,"active")==null,"closed");
  var card=new PeekCard(()=>{},()=>{});
  card.Bind(model,true);
  card.SelectEntry("Potion of Soul");
  if(args.Length>0)Render(card,args[0]);
  card.Bind(party,false);card.Choose("Echo");card.Choose("Nova");card.Choose("");
  card.Bind(PeekModel.Build(new Run{Id="next",Monster="Troll"},"paused"),false);
  card.Bind(null,false);
  Check(!card.ShowActivated&&!card.ShowInTaskbar&&!card.IsVisible,"preview activation");
  Console.WriteLine("Quick view and history checks passed.");
  return 0;
 }
}
}
