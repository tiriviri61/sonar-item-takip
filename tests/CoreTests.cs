using System;
using System.IO;
using System.Linq;
using System.Text;
using Sonar;

internal static class CoreTests
{
    const string First = "Nova has obtained [Magic Stone] x2";
    const string Second = "[Lyra] has obtained [Azure Gem] x4";
    const string Third = "Ada [Gümüş Taş] x3 aldı";
    const string Pattern = "{player} obtained {item} x{qty}";
    static int passed;

    static void Check(bool success, string name)
    {
        if (!success) throw new Exception("FAILED: " + name);
        passed++;
    }

    static void Parsing()
    {
        Drop d = Reader.Parse(First, "");
        Check(d.Player == "Nova" && d.Item == "Magic Stone" && d.Qty == 2 && !d.Review, "English");
        d = Reader.Parse("[04:01:22] " + Second, null);
        Check(d.Player == "Lyra" && d.Item == "Azure Gem" && d.Qty == 4, "timestamp and brackets");
        d = Reader.Parse(Third, null);
        Check(d.Player == "Ada" && d.Item == "Gümüş Taş" && d.Qty == 3, "Turkish");
        d = Reader.Parse("Nova picked up Magic Stone x2", "");
        Check(d.Item == "Magic Stone" && d.Qty == 2, "picked up");
        d = Reader.Parse("Nova received 4x [Magic Stone]", null);
        Check(d.Item == "Magic Stone" && d.Qty == 4, "prefix");
        foreach (string form in new [] { "[Magic Stone]x2", "[ Magic Stone ] × 2", "[Magic Stone](x2)", "x2[Magic Stone]" })
        {
            d = Reader.Parse("[ Nova ] obtained " + form, null);
            Check(d.Item == "Magic Stone" && d.Qty == 2 && !d.Review, "spacing " + form);
        }
        d = Reader.Parse("Nova picked up 8x Magic Stone x2", null);
        Check(d.Qty == 0 && d.Review, "conflicting numbers");
        d = Reader.Parse("Nova picked up [Stone (+8)]", null);
        Check(d.Item == "Stone (+8)" && d.Qty == 0 && d.Review, "enhancement is not quantity");
        d = Reader.Parse("Nova picked up an Opal", null);
        Check(d.Item == "Opal" && d.Qty == 1 && !d.Review, "unambiguous singular");
        foreach (string bad in new [] { "?", "0", "-1", "1,500", "O3", "4000000000", "2.0" })
        {
            d = Reader.Parse("Nova picked up Magic Stone x" + bad, null);
            Check(d.Review && d.Qty == 0, "uncertain quantity " + bad);
        }
        d = Reader.Parse("NOVA obtained Ancient ✧ Stone x2", Pattern);
        Check(d.Player == "NOVA" && d.Qty == 2 && !d.Review && d.Item == "Ancient ✧ Stone", "template");
        d = Reader.Parse("Nova obtained [Star]", "{player} obtained [{item}]");
        Check(d.Qty == 0 && d.Review && d.Item == "Star", "template without quantity");
        Check(Reader.Parse(First, Pattern) == null, "custom template is exclusive");
        Check(Reader.Parse("Nova obtained Magic Stone x5", "{player} obtained [{item}] x{qty}") == null,
            "template literals escaped");
        foreach (string bad in new [] { "{player} {item}", "{player} obtained {qty}",
            "{player} got {item}{qty}", "{player} got {item} {item}", "{player} got {item} {wrong}" })
        {
            bool rejected = false;
            try { new Reader(bad); } catch (FormatException) { rejected = true; }
            Check(rejected, "invalid template " + bad);
        }
        foreach (string other in new [] { null, "", " ", "Nova: hello", "SELL [Magic Stone] x2",
            "BUY obtained [Magic Stone] x2", "Item Purchased: From: Ada", "Nova [Magic Stone] satın aldı",
            "Used 100000 coins", "Nova: obtained Magic Stone x2", "Nova obtained BUY Magic Stone x2" })
            Check(Reader.Parse(other, "") == null, "ignore unrelated line");
    }

    static void Frames()
    {
        Reader reader = new Reader("");
        Check(reader.Feed(new [] { First, Second }).Count == 0, "baseline");
        Check(reader.Feed(new [] { First, Second }).Count == 0, "repeated frame");
        Check(reader.Feed(new [] { First, Second, Third, Third }).Count == 2, "appended identical drops");
        Check(reader.Feed(new [] { Second, Third, Third, First }).Single().Player == "Nova", "scroll");
        Check(reader.Feed(new [] { Third, Third, First, First }).Count == 1, "identical new drop");
        reader.Feed(new string[0]);
        Check(reader.Feed(new [] { Third, Third, First, First }).Count == 0, "transient blank");
        Check(reader.Feed(new [] { Third, First, First, "a personal message" }).Count == 0, "unrelated scroll");
        Check(reader.Feed(new [] { "a personal message", Second }).Count == 1, "anchor in unrelated line");
        Check(reader.Feed(new [] { Third }).Single().Review, "no anchor");
        reader.Reset();
        Check(reader.Feed(new [] { First }).Count == 0, "resume baseline");
        Check(reader.Feed(new [] { First.ToUpperInvariant().Replace(" ", "  ") }).Count == 0, "cosmetic OCR variation");
        reader.Reset();
        reader.Feed(null);
        Check(!reader.Feed(new [] { First }).Single().Review, "initial blank");
    }

    static void Storage(string directory)
    {
        var book = new Book(directory);
        book.Price("Magic Stone", 123456);
        Run session = book.Begin();
        Drop d = Reader.Parse(First, "");
        book.Save(session, d);
        Check(d.Id != null && d.Price == 123456, "snapshot");
        book.Tick(session, 12);
        book.Price("MAGIC STONE", 100000);
        Check(d.Price == 100000 && session.Seconds == 12, "open reprice and checkpoint");
        d.Qty = 4;
        book.Save(session, d);
        Check(session.Drops.Count == 1, "upsert");
        book.Finish(session, 16);
        book.Price("Magic Stone", 110000);
        Check(d.Price == 100000, "finished snapshot");
        Run open = book.Begin();
        Drop recorded = Reader.Parse(Second, "");
        book.Save(open, recorded);
        book.Remove(open, recorded);
        book.Save(open, Reader.Parse(First, ""));
        book.Tick(open, 27);
        var reopened = new Book(directory);
        Check(reopened.Runs.Count == 2 && reopened.Runs[0].Seconds == 16, "reload history");
        Run restored = reopened.Runs.Last();
        Check(!restored.End.HasValue && restored.Seconds == 27, "recover unfinished session");
        Check(restored.Drops.Count == 1 && restored.Drops[0].Price == 110000, "remove and price replay");
        Check(reopened.Runs[0].Drops.Single().Qty == 4 && reopened.Runs[0].Drops.Single().Price == 100000, "replay edit");
        reopened.Price("Magic Stone", null);
        Check(restored.Drops.Single().Price == null && reopened.Prices.Count == 0, "remove price");
        reopened.Begin();
        Check(restored.End.HasValue, "close previous interrupted session");
        File.AppendAllText(Path.Combine(directory, "sonar-v1.log"), "D|cut-off");
        reopened = new Book(directory);
        Check(reopened.Runs.Count == 3, "recover torn tail");
        Run current = reopened.Runs.Last();
        reopened.Save(current, new Drop { Player = "=1+1", Item = " @Örnek;\"Kayıt\"", Qty = 2, Price = 100 });
        reopened.Save(current, new Drop { Player = "Nova", Item = "Magic Stone", Qty = 0, Price = 4 });
        string path = Path.Combine(directory, "test.csv");
        Book.Export(current, path);
        string[] csv = File.ReadAllLines(path, Encoding.UTF8);
        Check(csv[1].Contains("\"'=1+1\"") && csv[1].Contains("\"'@Örnek;\"\"Kayıt\"\"\""), "Excel safety");
        Check(csv[1].Contains(";2;100;200;") && csv[2].Contains(";;4;;İnceleme"), "avoid invented totals");
        Check(new Book(directory).Runs.Last().Drops.Count == 2, "append after recovery");
        // Simulate a long session without creating thousands of separate disk flushes.
        using (var log = new StreamWriter(Path.Combine(directory, "sonar-v1.log"), true, new UTF8Encoding(false)))
        {
            for (int i = 0; i < 10000; ++i)
                log.WriteLine("D|" + current.Id + "|" + Guid.NewGuid().ToString("N") + "|" +
                    current.Start.Ticks + "|Tm92YQ==|R2Vt|3|42|0|");
        }
        Run many = new Book(directory).Runs.Last();
        Check(many.Drops.Count == 10002 && many.Drops.Last().Item == "Gem" &&
            many.Drops.Last().Qty == 3 && many.Drops.Last().Price == 42, "long session replay");
    }

    static void Reject(Action operation, string name)
    {
        bool rejected = false;
        try { operation(); } catch (ArgumentException) { rejected = true; }
        Check(rejected, name);
    }

    static void Labels(string directory)
    {
        Directory.CreateDirectory(directory);
        string journal = Path.Combine(directory, "sonar-v1.log");
        string legacy = Guid.NewGuid().ToString("N");
        DateTime start = DateTime.Now.AddMinutes(-3);
        File.WriteAllText(journal, "S|" + legacy + "|" + start.Ticks + "\nT|" + legacy + "|90\n",
            new UTF8Encoding(false));
        var book = new Book(directory);
        Run old = book.Runs.Single();
        Check(old.Monster == "" && old.Location == "" && old.Note == "" && old.Seconds == 90, "legacy label defaults");
        Reject(() => book.Begin(null, " ", "note only"), "requires monster or location");
        Reject(() => book.Begin(new string('x', 65), "", ""), "monster limit");
        Reject(() => book.Begin("Wolf", new string('x', 81), ""), "location limit");
        Reject(() => book.Begin("Wolf", "", new string('x', 201)), "note limit");
        Reject(() => book.Begin("Wolf\nNew", "", ""), "reject control in monster");
        Check(!old.End.HasValue && book.Revision == 0 && book.Runs.Count == 1, "invalid begin preserves session");
        book.Label(old, "  Kurt  ", null, "  Çift | grup  ");
        Check(old.Start.Ticks == start.Ticks && old.Seconds == 90 && old.Monster == "Kurt" &&
            old.Location == "" && old.Note == "Çift | grup" && book.Revision == 1, "rename interrupted session");
        book.Finish(old, 100);
        int before = File.ReadAllLines(journal).Length;
        Run farm = book.Begin(" ", "  Geçit  ", null);
        string[] rows = File.ReadAllLines(journal);
        Check(rows.Length == before + 1 && rows.Last().Split('|').Length == 9, "atomic start with labels and cost snapshot");
        Run reloaded = new Book(directory).Runs.Last();
        Check(reloaded.Monster == "" && reloaded.Location == "Geçit" && reloaded.Note == "" &&
            reloaded.Start == farm.Start && !reloaded.End.HasValue, "location-only start persisted");
        book.Save(farm, Reader.Parse(Third, null));
        book.Finish(farm, 18);
        DateTime? end = farm.End;
        long revision = book.Revision;
        Reject(() => book.Label(farm, null, "", "note"), "invalid relabel");
        Check(farm.Location == "Geçit" && book.Revision == revision, "invalid update unchanged");
        book.Label(farm, " =Kurt ", " +Geçit ", " @Gümüş; \"İki\"\nGrup ");
        Check(book.Revision == revision + 1, "revision for metadata");
        var history = new Book(directory);
        Run labeled = history.Runs.Last();
        Check(history.Runs.First().Monster == "Kurt" && history.Runs.First().Note == "Çift | grup" &&
            labeled.Note == "@Gümüş; \"İki\"\nGrup", "replay labels and delimiter safety");
        Check(labeled.Start == farm.Start && labeled.End == end && labeled.Seconds == 18 &&
            labeled.Drops.Single().Id == farm.Drops[0].Id, "rename preserves history");
        string csv = Path.Combine(directory, "test.csv");
        Book.Export(labeled, csv);
        string[] report = File.ReadAllLines(csv, Encoding.UTF8);
        Check(report.Length == 2 && report[0].EndsWith(";Yaratık;Bölge;Not") &&
            report[1].EndsWith(";\"'=Kurt\";\"'+Geçit\";\"'@Gümüş; \"\"İki\"\" Grup\""), "metadata CSV safety");
        history.Begin(new string('m', 64), new string('l', 80), new string('n', 200));
        Run monster = history.Begin("Kurt", "", "");
        Check(monster.Monster == "Kurt" && monster.Location == "" && monster.Note == "", "monster-only start");
        history.Begin();
        Check(new Book(directory).Runs.Last().Monster == "", "legacy overload still readable");
    }

    static void InTestDirectory(Action<string> test)
    {
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-" + Guid.NewGuid().ToString("N"));
        try { test(directory); }
        finally
        {
            File.Delete(Path.Combine(directory, "test.csv"));
            File.Delete(Path.Combine(directory, "sonar-v1.log"));
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    public static void Main()
    {
        Parsing();
        Frames();
        InTestDirectory(Storage);
        InTestDirectory(Labels);
        Console.WriteLine("Core checks passed: " + passed);
    }
}
