using System;
using Sonar;

internal static class MeterTests
{
    static int checks;
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception("Failed: " + description);
        checks++;
    }

    static void Read(bool wear, int? expected, int maximum, params string[] lines)
    {
        int max;
        int? actual = RepairMeter.Parse(lines, wear, out max);
        Check(actual == expected && max == maximum, "parse " + String.Join(" | ", lines ?? new string[0]));
    }

    static void Parsing()
    {
        Read(false, 0, 0, "0");
        Read(false, 3, 0, "Genie Hammer: 3");
        Read(false, 3, 0, "Genie Hammer", "", "3 / 10");
        Read(false, 3, 0, "Kalan Genie Hammer 3");
        Read(false, 20, 0, "GENIE HAMMER Remaining: 20");
        Read(false, 26, 0, "Genie Hammer (26)");
        Read(false, 17, 0, "Adet: 17");
        Read(false, 17, 0, "17 adet");
        Read(false, 17, 0, "x 17");
        Read(false, 17, 0, "17×");
        Read(false, 9999, 0, "9.999");
        Read(false, 1234, 0, " 1,234 / 5,000 ");
        Read(false, 27, 0, "Genie Hammer Count: [27/30]");
        Read(true, 1234, 5000, "Durability 1234 / 5000");
        Read(true, 0, 5000, "Weapon Durability:", "0 / 5,000");
        Read(true, 125, 3500, "Dayanıklılık: 125 / 3.500");
        Read(true, 500, 1000, "DAYANIKLILIK 500／1000");
        Read(true, 1234, 20000, "Durability (1.234/20.000)");
        Read(true, 1200, 5000, "1\u202f200 / 5\u202f000");
        Read(true, 2345, 3000, "2,345 /", "3,000");
        Read(true, 10000, 10000, "10000 / 10000");
        Read(true, 1, 1, "1/1");
        Read(true, null, 0, (string[])null);
        Read(false, null, 0, "");
        Read(false, null, 0, "Genie Hammer", "25", "25");
        Read(true, null, 0, "300 / 500", "300 / 500");
        Read(true, null, 0, "Genie Hammer 50/100");
        Read(false, null, 0, "Durability 50/100");
        Read(true, null, 0, "2345");
        Read(false, null, 0, "10000");
        Read(false, null, 0, "99/10000");
        foreach (string line in new [] { "O / 99", "1O0", "I0 / 50", "3 / 2", "0 / 0", "0 / -1",
            "-25", "+4", "10.2", "12,50", "1,2,3", "1.234 / 5,000", "1.234,50", "A1",
            "Genie Hammer: 3 Orbs", "Gold 10", "350 400", "30/40 1/3", "30/40 - 10",
            "100%", "Durability 50/100 Remaining", "12 /", "/45", "9 // 10",
            "3:45", "(1/2]", "(2", "12)", "x3x", "x", "1/9999999999", new string('1', 300) })
        {
            Read(false, null, 0, line);
            Read(true, null, 0, line);
        }
    }

    sealed class Samples
    {
        public readonly RepairMeter Meter;
        int time;
        public Samples(bool wear) { Meter = new RepairMeter(wear); }
        public int Frame(string value)
        {
            return Meter.Feed(value == null ? null : new [] { value }, time++);
        }
        public int Count(params int[] values)
        {
            int sum = 0;
            foreach (var n in values) sum += Frame(n.ToString());
            return sum;
        }
        public int Wear(params int[] values)
        {
            int sum = 0;
            foreach (var n in values) sum += Frame(n.ToString() + "/5000");
            return sum;
        }
        public void Skip(int seconds) { time += seconds; }
    }

    static void Counts()
    {
        var s = new Samples(false);
        Check(s.Count(9) == 0 && !s.Meter.Value.HasValue, "first sample is provisional");
        Check(s.Count(9, 9) == 0 && s.Meter.Value == 9 && s.Meter.Maximum == 0, "count baseline");
        Check(s.Count(8) == 0 && s.Meter.Value == 9, "one frame cannot spend");
        Check(s.Count(8) == 1 && s.Meter.Value == 8, "one confirmed");
        Check(s.Count(8, 8, 8) == 0, "no repeat");
        Check(s.Count(9, 9, 8, 8) == 0, "brief replay of old high");
        Check(s.Count(9, 9, 9, 9, 8, 8) == 0 && s.Meter.Value == 8, "delayed replay");
        Check(s.Count(7, 6, 5, 5) == 3, "stepped decline");
        Check(s.Count(3, 3) == 0 && s.Count(3) == 2, "confirmed two");
        Check(s.Count(0, 0) == 0 && s.Count(0, 0) == 3, "bounded multi to zero");
        Check(s.Count(0, 0, 0) == 0, "zero remains");
        Check(s.Count(50, 50, 50, 50) == 0 && s.Meter.Value == 50, "refill");
        Check(s.Count(49, 49) == 1, "first post-refill spend");
        Check(s.Count(4, 4, 4, 49, 49) == 0 && s.Meter.Value == 49, "missing digit");
        Check(s.Count(0, 0, 0, 0, 0, 49, 49, 49, 49) == 0, "no charge on permanent jump or recovery");
        Check(s.Count(48, 47, 46, 45, 44, 43, 43) == 6, "bounded rapid sequence");
        Check(s.Count(42) == 0 && s.Frame("") == 0 && s.Count(42) == 0, "no confirmation across blank");
        Check(s.Count(42) == 1 && s.Count(42) == 0, "fresh pair after blank");
        s.Skip(10);
        Check(s.Count(41, 41) == 0 && s.Meter.Value == 41, "gap rebase");
        Check(s.Frame("40/60") == 0 && s.Frame("40/60") == 0 && s.Meter.Maximum == 0, "ratio mode changed");
        Check(s.Frame("39/60") == 0 && s.Frame("39/60") == 1, "count ratio same max");
        Check(s.Frame("38/80") == 0 && s.Frame("38/80") == 0, "count ratio new max");
        s.Meter.Reset();
        Check(s.Meter.Value == null && s.Meter.Maximum == 0 && s.Meter.Warning == "", "reset");
        Check(s.Count(1, 1, 0, 0, 0) == 1, "last unit");
        var c = new RepairMeter(false);
        c.Feed(new[]{"12"}, 11);
        c.Feed(new[]{"12"}, 11);
        Check(!c.Value.HasValue, "same tick is not a second sample");
        c.Feed(new[]{"12"}, 12);
        Check(c.Value == 12 && c.Feed(new[]{"11"}, 1) == 0 && c.Feed(new[]{"11"}, 2) == 0,
            "timer restart");
    }

    static void Wear()
    {
        var s = new Samples(true);
        Check(s.Wear(500, 350) == 0 && s.Meter.Value == 350 && s.Meter.Maximum == 5000, "moving low pair");
        Check(s.Wear(150, 5000) == 0 && s.Wear(4995) == 1 && s.Wear(4900) == 0, "repair at moving full");
        Check(s.Wear(5000, 4980, 4990, 4800, 5000, 5000) == 0, "high fluctuation");
        Check(s.Wear(500, 350, 150, 5000, 4995) == 0, "old low-high replay");
        Check(s.Wear(4700, 4200, 3800, 3300, 3000, 2400, 2000, 1600, 1200, 850,
            600, 300, 5000, 4995) == 1, "second genuine cycle");
        s.Meter.Reset();
        Check(s.Wear(750, 750, 4750, 4750) == 1, "boundary 15 and 95 percent");
        s.Meter.Reset();
        Check(s.Wear(751, 751, 4999, 4999) == 0, "above low");
        s.Meter.Reset();
        Check(s.Wear(100, 50, 4749, 4749, 5000, 5000) == 0, "below full");
        s.Meter.Reset();
        Check(s.Wear(4995, 4980, 20, 5000, 5000) == 0, "one false low");
        Check(s.Wear(20, 20, 20, 20, 20, 5000, 5000) == 0, "abrupt persistent false low");
        s.Meter.Reset();
        Check(s.Wear(100, 80, 4995, 75, 60) == 0, "one false full");
        Check(s.Wear(5000, 5000) == 1, "real full after a flicker");
        s.Meter.Reset();
        Check(s.Wear(400, 380) == 0 && s.Frame("6000/6000") == 0 &&
            s.Frame("5995/6000") == 0 && s.Meter.Maximum == 6000, "weapon max replacement");
        s.Meter.Reset();
        s.Wear(200, 195);
        s.Skip(9);
        Check(s.Wear(5000, 5000) == 0, "no inference across long gap");
        s.Meter.Reset();
        s.Wear(200, 195);
        Check(s.Frame(null) == 0 && s.Meter.Warning.Length > 0 && s.Wear(5000, 4980) == 1,
            "brief blank followed by confirmed high");
        s.Meter.Reset();
        Check(s.Frame("100/500") == 0 && s.Frame("90/500") == 0 &&
            s.Frame("500/500") == 0 && s.Frame("489/500") == 1, "absolute threshold");
        s.Meter.Reset();
        Check(s.Frame("99/100") == 0 && s.Frame("97/100") == 0 &&
            s.Frame("100/100") == 0 && s.Frame("99/100") == 0, "small weapon is not low when full");
        s.Meter.Reset();
        Check(s.Wear(0, 0, 5000, 5000) == 1, "durability zero");
    }

    public static void Main()
    {
        Parsing();
        Counts();
        Wear();
        Console.WriteLine("Meter checks passed: " + checks);
    }
}
