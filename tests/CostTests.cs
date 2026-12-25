using System;
using System.IO;
using System.Linq;
namespace Sonar
{
    internal static class CostTests
    {
        static int checks;
        static void Check(bool value, string label)
        {
            if (!value) throw new Exception(label);
            checks++;
        }
        static void Reject(Action op)
        {
            try { op(); }
            catch (ArgumentException) { checks++; return; }
            throw new Exception("Expected validation error");
        }
        public static void Main()
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "costs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "sonar-v1.log");
            try
            {
                var old = Guid.NewGuid().ToString("N");
                File.WriteAllText(file, "S|" + old + "|" + DateTime.Now.Ticks + "|||\nF|" + old + "|" + DateTime.Now.Ticks + "|300\n");
                var b = new Book(folder);
                Check(b.Runs.First().Costs == null,"no retrospective assumptions");
                var r = b.Begin("Wolf","Lake","Test");
                var c = r.Costs;
                Check(c.Genie(0)==0 && c.Genie(3600)==550000 && c.Genie(72000)==11000000,"one hour and package");
                Check(c.Count==null && c.Hammer==null,"unobserved is unknown");
                Check(new FarmCosts(2).Genie(5100)==1558333,"two characters, 85 minutes");
                Check(new FarmCosts(2,11000000,7000000,60).Genie(3600)==550000,"pooled free minutes");
                Check(new FarmCosts(0).Genie(3600)==0 && new FarmCosts(1,1,0,500).Genie(1)==0,"free time cap");
                Reject(()=>new FarmCosts(-1)); Reject(()=>new FarmCosts(9));
                Reject(()=>new FarmCosts(1,0,0,0,-1)); Reject(()=>new FarmCosts(1,0,10000000000L));
                Reject(()=>new FarmCosts(1,0,0,-1)); Reject(()=>new FarmCosts(1,0,0,0,100001));
                var meter = new RepairMeter(false);
                for (int t=1;t<=125;t++)
                {
                    b.Tick(r,t);
                    int? prior=meter.Value;
                    int qty=meter.Feed(new[]{t<5?"30":t<65?"29":"28"},t);
                    if(meter.Value.HasValue)b.ObserveMeter(r,false,t==2?0:1,qty,prior.GetValueOrDefault(),meter.Value.Value);
                }
                Check(c.Hammer==466667 && c.Count==2 && c.Repairs[0].Gap==null,"round once, exclude first partial interval");
                Check(c.Repairs[1].Gap==60 && c.Covered==123,"continuous interval");
                c.Segment++;
                b.Tick(r,126); b.ObserveMeter(r,false,1,1,28,27);
                Check(c.Repairs.Last().Gap==null && c.Hammer==700000,"interruption has no interval");
                b.Tick(r,130); b.ObserveMeter(r,true,1,1,150,5000);
                Check(c.Count==4 && c.Sources==3 && c.Repairs.Last().Gap==null,"changing source");
                b.Tick(r,131); b.ObserveMeter(r,false,1,2,27,25);
                Check(c.Count==6 && c.Repairs.Last().Gap==null,"batch is not a complete single interval");
                Reject(()=>b.ObserveMeter(r,false,1,5,25,24));
                b.Configure(r,new FarmCosts(2,12000000,7000000,10,30));
                Check(c.Count==30 && c.Hammer==7000000 && c.Repairs.Count==5,"manual replaces and keeps evidence");
                b.Tick(r,3600); b.Tick(r,1800);
                Check(c.Genie(r.Seconds)==1100000,"no negative or repeated time");
                b.Finish(r,3600);
                var restored = new Book(folder);
                var saved = restored.Runs.Last().Costs;
                Check(saved.Genie(3600)==1100000 && saved.Hammer==7000000 && saved.Covered==126,"persistent totals");
                Check(saved.Repairs.Last().Before==27 && saved.Repairs[1].Gap==60 && saved.Repairs[3].Durability,"repair replay");
                restored.Configure(restored.Runs.Last(),new FarmCosts(1,100,300,0,null));
                Check(saved.Hammer==60 && saved.Count==6,"restore automatic from evidence");
                var next = restored.Begin();
                Check(next.Costs.GeniePrice==12000000 && next.Costs.Characters==2 && next.Costs.FreeMinutes==0 &&
                    next.Costs.OverrideCount==null && !next.Costs.Count.HasValue,"only live defaults copied");
                restored.Tick(next,7);
                restored.ObserveMeter(next,false,1,1,3,2);
                var recovered = new Book(folder).Runs.Last();
                Check(recovered.Seconds==7 && recovered.Costs.Count==1,"repair survives before time checkpoint");
                Console.WriteLine("Cost checks passed: " + checks);
            }
            finally { if (File.Exists(file)) File.Delete(file); Directory.Delete(folder); }
        }
    }
}
