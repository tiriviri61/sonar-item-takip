using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Threading;
using Sonar;

// Embedded only as a fixture if the panel template is not available in a test build:
// <script>/* local test fixture */</script>
internal static class LocalPanelTests
{
    sealed class Result
    {
        public string Header;
        public byte[] Body;
        public string Text { get { return Encoding.UTF8.GetString(Body); } }
        public Dictionary<string, object> Json
        {
            get { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Text); }
        }
    }
    static int checks, changes;
    static Uri url;
    static string key, origin;
    static Exception error;
    static readonly JavaScriptSerializer json = new JavaScriptSerializer();
    static void Check(bool b, string name)
    {
        if (!b) throw new Exception(name);
        ++checks;
    }
    static Result Query(string route, int code = 200, object data = null, string special = "")
    {
        bool post = data != null;
        string host = special == "host" ? "invalid.test" : url.Authority;
        byte[] bytes = data == null ? new byte[0] :
            Encoding.UTF8.GetBytes(data is string ? (string)data : json.Serialize(data));
        string head = (post ? "POST" : "GET") + " " + route + " HTTP/1.1\r\nHost: " + host + "\r\n";
        if (special != "no-key") head += "X-Sonar: " + (special == "wrong-key" ? "not-the-key" : key) + "\r\n";
        if (special == "duplicate") head += "Host: " + host + "\r\n";
        if (special == "foreign") head += "Origin: https://invalid.test\r\n";
        else if (special != "no-origin" && post) head += "Origin: " + origin + "\r\n";
        if (special == "cross") head += "Sec-Fetch-Site: cross-site\r\n";
        if (special == "chunked") head += "Transfer-Encoding: chunked\r\n";
        if (post) head += "Content-Length: " + bytes.Length + "\r\nContent-Type: " +
            (special == "form" ? "text/plain" : "application/json; charset=UTF-8") + "\r\n";
        using (var c = new TcpClient(AddressFamily.InterNetwork))
        {
            c.Connect(IPAddress.Loopback, url.Port);
            c.ReceiveTimeout = 8000;
            using (var stream = c.GetStream())
            using (var output = new MemoryStream())
            {
                byte[] prefix = Encoding.ASCII.GetBytes(head + "Connection: close\r\n\r\n");
                // Invalid requests can be rejected as soon as headers arrive.
                // Send one packet of request data rather than racing that close.
                byte[] request = prefix.Concat(bytes).ToArray();
                stream.Write(request, 0, request.Length);
                stream.CopyTo(output);
                byte[] all = output.ToArray();
                int split = Encoding.ASCII.GetString(all).IndexOf("\r\n\r\n", StringComparison.Ordinal);
                Check(split > 0, "no response");
                Result result = new Result {
                    Header = Encoding.ASCII.GetString(all, 0, split),
                    Body = all.Skip(split + 4).ToArray()
                };
                Check(result.Header.StartsWith("HTTP/1.1 " + code + " "), route + " status " + result.Header);
                if (code != 200) Check(result.Json.ContainsKey("error"), "missing error message");
                return result;
            }
        }
    }
    static object[] ArrayField(Result result, string name)
    {
        return ((System.Collections.IEnumerable)result.Json[name]).Cast<object>().ToArray();
    }
    static Dictionary<string,object> First(Result result, string name)
    {
        return (Dictionary<string,object>)ArrayField(result, name)[0];
    }
    static void Labels(string run, string previous, Result state)
    {
        var summary = First(state, "runs");
        Check((string)summary["monster"] == "Kurt" && (string)summary["location"] == "" &&
            (string)summary["note"] == "İlk", "metadata in summary");
        string details = "/api/run?id=" + previous;
        var old = Query(details).Json;
        Check((string)old["monster"] == "" && (string)old["location"] == "" &&
            (string)old["note"] == "", "legacy metadata JSON");
        Query("/api/label", 409, new { run, monster = "Ada", location = "", note = "" });
        Query("/api/label", 400, new { run = previous, monster = "", location = " ", note = "yok" });
        Query("/api/label", 400, new { run = previous, monster = new string('x',65), location = "" });
        Query("/api/label", 400, new { run = previous, monster = "Ada", location = "", note = false });
        Query("/api/label", 400, new { run = previous, monster = "Ada", location = "", extra = "bad" });
        Query("/api/label", 404, new { run = Guid.NewGuid().ToString("N"), monster = "Ada", location = "" });
        Query("/api/label", 403, new { run = previous, monster = "Ada", location = "" }, "no-origin");
        Check((bool)Query("/api/label", 200,
            new { run = previous, monster = "", location = "  Çayır  ", note = " @Taş " }).Json["ok"], "edit metadata");
        var after = Query(details).Json;
        Check((string)after["monster"] == "" && (string)after["location"] == "Çayır" &&
            (string)after["note"] == "@Taş" && (string)after["start"] == (string)old["start"] &&
            (string)after["end"] == (string)old["end"], "trim fields and preserve times");
        Query("/api/label", 200, new { run = previous, monster = "Kurt", location = "Çayır" });
        Result next = Query("/api/state");
        var previousSummary = (Dictionary<string, object>)ArrayField(next, "runs")[1];
        Check((string)previousSummary["monster"] == "Kurt" && (string)previousSummary["note"] == "@Taş" &&
            Convert.ToInt64(next.Json["revision"]) == Convert.ToInt64(state.Json["revision"]) + 2,
            "refresh metadata and preserve omitted note");
        Check(Query("/api/export?id=" + previous).Text.Contains(";\"Kurt\";\"Çayır\";\"'@Taş\""), "metadata CSV");
    }

    static void Totals(string run, string previous)
    {
        Result state = Query("/api/state");
        var ids = ArrayField(state, "runs").Select(x => (string)((Dictionary<string,object>)x)["id"]).ToArray();
        Query("/api/totals", 400, new { runs = new string[0] });
        Query("/api/totals", 400, new { runs = new string[] { run, run } });
        Query("/api/totals", 400, new { runs = new string[] { run, null } });
        Query("/api/totals", 400, new { runs = new string[] { "../" } });
        Query("/api/totals", 400, new { runs = run });
        Query("/api/totals", 400, new { runs = ids, extra = 1 });
        Query("/api/totals", 400, new { runs = ids.Concat(new [] { Guid.NewGuid().ToString("N") }).ToArray() });
        Query("/api/totals", 404, new { runs = new [] { run, Guid.NewGuid().ToString("N") } });
        Query("/api/totals", 403, new { runs = ids }, "foreign");
        Query("/api/totals", 403, new { runs = ids }, "no-key");
        var pair = Query("/api/totals", 200, new { runs = new [] { run, previous } });
        object[] items = ArrayField(pair, "items");
        Check(items.Length == 2, "case-insensitive grouping excludes review records");
        var shell = (Dictionary<string, object>)items[0];
        Check((string)shell["item"] == "sHeLl" && (int)shell["qty"] == 7 &&
            (int)shell["value"] == 800 && (int)shell["unpriced"] == 3, "known and missing prices");
        var silver = (Dictionary<string, object>)items[1];
        Check((int)silver["qty"] == 2 && (int)silver["value"] == 2400 && (int)silver["unpriced"] == 0,
            "priced drop");
        Result batch = Query("/api/totals", 200, new { runs = ids });
        Check(ids.Length == 75 && batch.Text == pair.Text, "maximum batch");
        Check(ArrayField(Query("/api/totals", 200, new { runs = new [] { ids[3] } }), "items").Length == 0,
            "empty history");
        Check(Convert.ToInt64(Query("/api/state").Json["revision"]) == Convert.ToInt64(state.Json["revision"]),
            "totals are read-only");
    }

    static void Test(string run, string drop, string previous)
    {
        Check(url.Host == "127.0.0.1" && key.Length >= 40, "local per-run key");
        Result page = Query("/", 200, null, "no-key");
        Check(!page.Text.Contains(key) && !page.Header.Contains(key), "no secret in public page");
        string body = page.Text;
        Check(!body.Contains("assets/") && body.Contains("background-image:url(\"data:image/png;base64,"), "embedded scene");
        Check(body.Split(new [] { "data:image/" }, StringSplitOptions.None).Length == 38, "36 embedded item entries and atlas");
        Check(page.Header.Contains("Content-Security-Policy:") && page.Header.Contains("connect-src 'self'") &&
            page.Header.Contains("frame-ancestors 'none'") && !page.Header.Contains("Access-Control-Allow-Origin") &&
            page.Text.Contains("<script nonce="), "browser policy");
        foreach (string option in new [] { "no-key", "wrong-key", "host", "foreign", "cross" })
            Query("/api/state", 403, null, option);
        Query("/api/state", 400, null, "duplicate");
        Query("/api/state", 400, null, "chunked");
        Query("/api/unknown", 404);
        Query("/api/run?id=../", 404);
        string list = "/api/run?id=" + run;
        Result state = Query("/api/state");
        Check((string)state.Json["current"] == run && (string)state.Json["status"] == "paused", "current");
        var summary = First(state, "runs");
        Check((string)summary["id"] == run && summary["end"] == null && (int)summary["review"] == 1 &&
            (int)summary["count"] == 0 && (int)summary["unpriced"] == 0 && (int)summary["total"] == 0, "review excluded");
        Labels(run, previous, state);
        var initial = First(Query(list), "drops");
        var price = new { item = "Gümüş", price = 1200 };
        Query("/api/price", 403, price, "no-origin");
        Query("/api/price", 403, price, "foreign");
        Query("/api/price", 400, price, "form");
        Query("/api/price", 413, new string('a', 4200));
        Query("/api/price", 400, "{invalid");
        Query("/api/price", 400, "{\"item\":\"Gem\",\"price\":[[[[[[0]]]]]]}");
        Query("/api/price", 400, new { item = "Gümüş", price = 12, unexpected = true });
        Query("/api/price", 400, new { item = "Gümüş", price = -1 });
        Query("/api/price", 400, new { item = "Gümüş", price = "12" });
        Check((bool)Query("/api/price", 200, price).Json["ok"], "price saved");
        Check((string)First(Query("/api/state"), "prices")["item"] == "Gümüş", "unicode price");
        Query("/api/drop", 400, new { run, id = drop, player = "Ada", item = "Gem", qty = 0, price = 8 });
        Query("/api/drop", 400, new { run, id = drop, player = "Ada\nTwo", item = "Gem", qty = 2, price = 8 });
        Query("/api/drop", 400, new { run, id = drop, player = "Ada", item = "Gem", qty = 1.5, price = 8 });
        Query("/api/drop", 404, new { run = previous, id = drop, player = "Ada", item = "Gem", qty = 1, price = 8 });
        Query("/api/drop", 200, new { run, id = drop, player = "Ada", item = "Gümüş", qty = 2, price = 1200 });
        var confirmed = First(Query(list), "drops");
        Check((string)confirmed["at"] == (string)initial["at"] && (string)confirmed["text"] == (string)initial["text"]
            && !(bool)confirmed["review"] && (string)confirmed["player"] == "Ada", "edit preserved provenance");
        Query("/api/drop", 200, new { run, id = (string)null, player = "Nova", item = "Shell", qty = 3, price = (int?)null });
        summary = First(Query("/api/state"), "runs");
        Check((int)summary["count"] == 5 && (int)summary["unpriced"] == 3 && (int)summary["review"] == 0 && (int)summary["total"] == 2400,
            "price and quantity");
        Totals(run, previous);
        Result csv = Query("/api/export?id=" + run);
        Check(csv.Header.Contains("Content-Disposition: attachment") &&
            csv.Body.Take(3).SequenceEqual(new byte[] {239,187,191}) && csv.Text.Contains("Gümüş") &&
            csv.Text.Contains(";2;1200;2400;"), "CSV");
        Query("/api/remove", 200, new { run, id = drop });
        Query("/api/remove", 404, new { run, id = drop });
        Check(ArrayField(Query(list), "drops").Length == 1, "remove");
        Query("/api/price", 200, new { item = "Gümüş", price = (int?)null });
        Check(ArrayField(Query("/api/state"), "prices").Length == 0, "price removed");
        var settings = new {run,characters=2,geniePrice=11000000,hammerPrice=7000000,freeMinutes=0,overrideCount=(int?)null};
        Query("/api/costs",403,settings,"no-origin");
        Query("/api/costs",400,new {run,characters=9,geniePrice=1,hammerPrice=7,freeMinutes=0,overrideCount=0});
        Query("/api/costs",400,new {run,characters=1,geniePrice=1.5,hammerPrice=7,freeMinutes=0,overrideCount=0});
        Query("/api/costs",400,new {run,characters=1,geniePrice=1,hammerPrice=7,freeMinutes=0});
        Query("/api/costs",200,settings);
        var costs=(Dictionary<string,object>)First(Query("/api/state"),"runs")["costs"];
        Check(Convert.ToDecimal(costs["total"])==1333333 && (int)costs["count"]==1 && (bool)costs["partial"],"cost breakdown");
        Check((string)First(Query(list),"repairs")["source"]=="stock","repair timeline");
    }

    [STAThread]
    public static void Main()
    {
        var ui = Dispatcher.CurrentDispatcher;
        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(folder);
            using (var seed = new StreamWriter(Path.Combine(folder, "sonar-v1.log"), false, new UTF8Encoding(false)))
            {
                for (int i = 0; i < 73; ++i)
                {
                    string id = Guid.NewGuid().ToString("N");
                    long ticks = DateTime.Now.AddHours(i - 74).Ticks;
                    seed.WriteLine("S|" + id + "|" + ticks);
                    seed.WriteLine("F|" + id + "|" + ticks + "|0");
                }
            }
            var book = new Book(folder);
            Run previous = book.Begin();
            book.Save(previous, new Drop { Item = "sHeLl", Player = "Nova", Qty = 4, Price = 200 });
            book.Save(previous, new Drop { Item = "Review", Player = "Nova", Qty = 20, Price = 35, Review = true });
            book.Finish(previous, 9);
            Run run = book.Begin("Kurt", "", "İlk");
            book.Tick(run,3600);
            book.ObserveMeter(run,false,1,1,30,29);
            Drop d = Reader.Parse("Lyra picked up [Gem]", "");
            book.Save(run, d);
            string runId = run.Id, dropId = d.Id, previousId = previous.Id;
            using (var panel = new LocalPanel(book, () => { ui.VerifyAccess(); return "paused"; },
                () => { ui.VerifyAccess(); changes++; }))
            {
                url = new Uri(panel.Url);
                origin = url.GetLeftPart(UriPartial.Authority);
                key = url.Fragment.Substring(1);
                Thread worker = new Thread(new ThreadStart(delegate {
                    try { Test(runId, dropId, previousId); }
                    catch (Exception ex) { error = ex; }
                    finally { ui.BeginInvokeShutdown(DispatcherPriority.Normal); }
                }));
                worker.Start();
                Dispatcher.Run();
                worker.Join();
            }
            if (error != null) throw error;
            bool stopped = false;
            try
            {
                using (var c = new TcpClient(AddressFamily.InterNetwork)) c.Connect(IPAddress.Loopback, url.Port);
            }
            catch (SocketException) { stopped = true; }
            Check(stopped, "disposed panel no longer listens");
            Check(changes == 8 && run.Drops.Count == 1 && run.Drops[0].Player == "Nova", "desktop sync");
            Check(new Book(folder).Runs.Find(x => x.Id == previousId).Location == "Çayır", "saved browser label");
            Check(new Book(folder).Runs.Last().Drops.Single().Player == "Nova", "persisted");
            Console.WriteLine("Local panel checks passed: " + checks);
        }
        finally
        {
            File.Delete(Path.Combine(folder, "sonar-v1.log"));
            if (Directory.Exists(folder)) Directory.Delete(folder);
        }
    }
}
