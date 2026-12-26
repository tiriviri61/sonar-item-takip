using System;
using System.Collections.Generic;
using System.Linq;
using Sonar;

// Standalone synthetic OCR replay. No screen, clock delays or journal needed.
internal static class PartyRegressionTests
{
    const string Roster = "Nova, Lyra, Solar";
    const string Potion = "Nova got Potion of Soul";
    const string Breaker = "Lyra got Large Breaker";
    const string Worm = "Solar got Rainworm";
    static int passed, failed;

    static Tuple<int, string> Row(int y, string text) { return Tuple.Create(y, text); }

    sealed class Replay
    {
        readonly PartyReader reader = new PartyReader(Roster);
        readonly List<string> observed = new List<string>();
        long last = -1;

        void Record(IEnumerable<Drop> results)
        {
            foreach (Drop d in results)
            {
                if (!d.Review || d.Qty != 0)
                    throw new Exception("Party notification incorrectly assigned quantity or confirmed: " + d.Text);
                observed.Add(d.Player + " got " + d.Item);
            }
        }

        public void At(long ms, params Tuple<int, string>[] rows)
        {
            if (ms <= last) throw new Exception("Invalid fixture timestamp");
            last = ms;
            Record(reader.Feed(rows.Select(r => r.Item2).ToArray(), rows.Select(r => r.Item1).ToArray(), ms));
        }

        // Compare multisets, not counts alone. A lost A and an extra B must fail.
        public void Checkpoint(string context, params string[] expected)
        {
            if (!observed.OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(expected.OrderBy(x => x, StringComparer.Ordinal)))
                throw new Exception(context + " expected [" + String.Join(", ", expected) +
                    "] observed [" + String.Join(", ", observed) + "]");
            observed.Clear();
        }

        public void End(params string[] expected)
        {
            Record(reader.Collect(last + 1, true));
            Checkpoint("final", expected);
            Record(reader.Collect(last + 2, true));
            Checkpoint("second flush");
        }
    }

    static void Case(string name, Action<Replay> scenario)
    {
        try
        {
            scenario(new Replay());
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            failed++;
            Console.Error.WriteLine("FAIL " + name + " - " + ex.Message);
        }
    }

    static void ShortGap(Replay r, int elapsed)
    {
        r.At(0);
        for (int t = 200; t <= 600; t += 200) r.At(t, Row(170, Potion));
        // Distance between successful OCR readings, including the next frame.
        for (int t = 800; t < 600 + elapsed; t += 200) r.At(t);
        for (int t = 600 + elapsed; t <= 600 + elapsed + 3000; t += 200) r.At(t, Row(170, Potion));
        r.End(Potion);
    }

    static void LongReplay(Replay r)
    {
        // 180 ten-second cycles at 5 Hz. 1+1+2+2+2+1 per six cycles = 270
        // expected notifications. Keep one reader alive, even between cycles.
        string[] noise = { "Nova received 341 damage", "Lyra got 520 XP", "Solar got 91 damage",
            "Picked up 217 Coins.", "Picked up Potion of Soul", "Nova received 60 MP" };
        string[][] expected = {
            new[] { Potion }, new[] { Potion }, new[] { Breaker, Breaker },
            new[] { Potion, "Solar got Potion of Soul" },
            new[] { Potion, "Nova got Large Breaker" }, new[] { Worm }
        };
        for (int cycle = 0; cycle < 180; cycle++)
        {
            int kind = cycle % expected.Length;
            for (int tick = 0; tick < 50; tick++)
            {
                int frame = cycle * 50 + tick;
                var rows = new List<Tuple<int,string>> { Row(18, noise[frame % noise.Length]) };
                if (tick >= 4 && tick < 12)
                {
                    int y = 210 - (tick - 4) * 18;
                    switch (kind)
                    {
                        case 0: rows.Add(Row(y, tick % 2 == 0 ? Potion : "Nova got Potion ofSoul")); break;
                        case 1: rows.Add(Row(y, Potion)); break;
                        case 2: rows.Add(Row(y - 20, Breaker)); rows.Add(Row(y, Breaker)); break;
                        case 3: rows.Add(Row(y - 20, Potion)); rows.Add(Row(y, "Solar got Potion of Soul")); break;
                        case 4: rows.Add(Row(210, tick < 8 ? Potion : "Nova got Large Breaker")); break;
                        case 5: rows.Add(Row(y, tick == 5 ? "SoIar qot Rainworm" : Worm)); break;
                    }
                }
                r.At(frame * 200L, rows.ToArray());
            }
            r.Checkpoint("cycle " + (cycle + 1), expected[kind]);
        }
        r.End();
    }

    public static int Main()
    {
        Case("old rows ignored as they scroll", r => {
            r.At(0, Row(160, Potion), Row(180, Breaker));
            r.At(200, Row(142, Potion), Row(162, Breaker));
            r.At(400, Row(124, Potion), Row(144, Breaker), Row(180, Worm));
            r.At(600, Row(106, Potion), Row(126, Breaker), Row(162, Worm));
            r.End(Worm);
        });
        Case("two readings with missing space", r => {
            r.At(0);
            r.At(200, Row(180, "Nova got Potion ofSoul"));
            r.At(400, Row(180, "Nova got Potion ofSoul"));
            r.End(Potion);
        });
        Case("three readings with letter confusion", r => {
            r.At(0);
            r.At(200, Row(180, "Lyra got Larqe Breaker"));
            r.At(400, Row(162, "Lyra got Larqe Breaker"));
            r.At(600, Row(144, "Lyra got Larqe Breaker"));
            r.End(Breaker);
        });
        Case("three players, spelling changes, one notification each", r => {
            r.At(0);
            r.At(200, Row(140, "Nova got Potion ofSoul"), Row(160, "Lyra got Larqe Breaker"),
                Row(180, "SoIar qot Rainworm"));
            r.At(400, Row(122, Potion), Row(142, Breaker), Row(162, Worm));
            r.At(600, Row(104, Potion), Row(124, Breaker), Row(144, Worm));
            r.End(Potion, Breaker, Worm);
        });
        Case("identical text and position cannot establish a second drop", r => {
            r.At(0);
            for (int ms = 200; ms <= 30000; ms += 200) r.At(ms, Row(180, Potion));
            r.End(Potion);
        });
        foreach (int gap in new[] { 1600, 2000, 2400 })
            Case("static row returns after " + gap + " ms", r => ShortGap(r, gap));
        Case("same player, different items replace one another at the same pixel", r => {
            r.At(0);
            for (int ms = 200; ms <= 800; ms += 200) r.At(ms, Row(180, Potion));
            for (int ms = 1000; ms <= 1600; ms += 200) r.At(ms, Row(180, "Nova got Large Breaker"));
            r.End(Potion, "Nova got Large Breaker");
        });
        Case("two simultaneous identical rows stay separate while moving", r => {
            r.At(0);
            for (int i = 0; i < 7; ++i)
                r.At(200L * (i + 1), Row(160 - 18*i, Potion), Row(180 - 18*i, Potion));
            r.End(Potion, Potion);
        });
        Case("one moving row and an identical new row", r => {
            r.At(0);
            r.At(200, Row(180, Potion));
            r.At(400, Row(162, Potion));
            r.At(600, Row(144, Potion), Row(180, Potion));
            r.At(800, Row(126, Potion), Row(162, Potion));
            r.End(Potion, Potion);
        });
        Case("different known players receive the same item at the same position", r => {
            r.At(0);
            r.At(200, Row(180, Potion));
            r.At(400, Row(180, Potion));
            r.At(600, Row(180, "Lyra got Potion of Soul"));
            r.At(800, Row(180, "Lyra got Potion of Soul"));
            r.End(Potion, "Lyra got Potion of Soul");
        });
        Case("combat, XP and anonymous pickup notices never become drops", r => {
            r.At(0);
            for (int ms = 200; ms <= 4000; ms += 200)
                r.At(ms, Row(18, "Solar got 412 damage"), Row(36, "Lyra got 612 XP"),
                    Row(54, "Nova got 1580 EXP"), Row(72, "Solar received 244 damage"),
                    Row(90, "Picked up Potion of Soul"), Row(108, "Picked up 247 Coins."),
                    Row(126, "You have lost the [Potion of Soul] item(s), [1] in total."));
            r.End();
        });
        Case("30 simulated minutes, 9000 frames, 270 drops", LongReplay);
        Console.WriteLine("Party regression cases passed: " + passed + ", failed: " + failed);
        return failed == 0 ? 0 : 1;
    }
}
