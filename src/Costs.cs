using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sonar
{
    internal sealed class Repair
    {
        internal DateTime At;
        internal int Second, Qty, Before, After, Covered, Segment;
        internal bool Durability;
        internal int? Gap;
    }

    // Prices are per package. No historical price lookups, no rounding per minute.
    internal sealed class FarmCosts
    {
        internal int Characters, FreeMinutes;
        internal long GeniePrice, HammerPrice;
        internal int? OverrideCount;
        internal int Covered, Sources, Segment, SavedCoverage;
        internal readonly List<Repair> Repairs = new List<Repair>();

        internal FarmCosts(int characters = 1, long geniePrice = 11000000, long hammerPrice = 7000000,
            int freeMinutes = 0, int? overrideCount = null)
        {
            if (characters < 0 || characters > 8 || geniePrice < 0 || geniePrice > 9999999999L ||
                hammerPrice < 0 || hammerPrice > 9999999999L || freeMinutes < 0 || freeMinutes > 100000 ||
                overrideCount < 0 || overrideCount > 100000) throw new ArgumentOutOfRangeException();
            Characters = characters; GeniePrice = geniePrice; HammerPrice = hammerPrice;
            FreeMinutes = freeMinutes; OverrideCount = overrideCount;
        }

        internal FarmCosts ForNextRun() { return new FarmCosts(Characters, GeniePrice, HammerPrice); }

        internal void Apply(FarmCosts value)
        {
            Characters = value.Characters; GeniePrice = value.GeniePrice; HammerPrice = value.HammerPrice;
            FreeMinutes = value.FreeMinutes; OverrideCount = value.OverrideCount;
        }

        internal void Add(Repair r)
        {
            Repair prev = Repairs.LastOrDefault();
            // The first fill, multi-use changes and gaps in visibility are not full cycles.
            if (prev != null && r.Segment == prev.Segment && r.Durability == prev.Durability &&
                r.Qty == 1 && prev.Qty == 1 && r.Second > prev.Second &&
                r.Second - prev.Second == r.Covered - prev.Covered)
                r.Gap = r.Second - prev.Second;
            Repairs.Add(r);
        }

        static decimal Round(decimal d) { return Math.Round(d, 0, MidpointRounding.AwayFromZero); }
        internal decimal Genie(int seconds)
        {
            long paid = Math.Max(0L, (long)seconds * Characters - 60L * FreeMinutes);
            return Round((decimal)paid * GeniePrice / 72000m);
        }
        internal int? Count
        {
            get
            {
                if (OverrideCount.HasValue) return OverrideCount;
                if (Covered == 0 && Repairs.Count == 0) return null;
                return Repairs.Sum(x => x.Qty);
            }
        }
        internal decimal? Hammer
        {
            get { int? n = Count; return n.HasValue ? (decimal?)Round((decimal)n.Value * HammerPrice / 30m) : null; }
        }

        internal object Summary(int seconds)
        {
            decimal genie = Genie(seconds);
            decimal? hammer = Hammer;
            var gaps = Repairs.Where(x => x.Gap.HasValue).Select(x => x.Gap.Value).ToArray();
            return new {
                characters = Characters, geniePrice = GeniePrice, hammerPrice = HammerPrice,
                freeMinutes = FreeMinutes, overrideCount = OverrideCount,
                observed = Repairs.Where(x => !x.Durability).Sum(x => x.Qty),
                estimated = Repairs.Where(x => x.Durability).Sum(x => x.Qty),
                count = Count, genie, hammer, total = genie + hammer.GetValueOrDefault(),
                interval = gaps.Length == 0 ? (int?)null : (int)Math.Round(gaps.Average(), MidpointRounding.AwayFromZero),
                last = Repairs.Count == 0 ? (int?)null : Repairs.Last().Second, events = Repairs.Count,
                observedSeconds = Covered,
                source = Sources == 1 ? "stock" : Sources == 2 ? "durability" : Sources == 3 ? "both" : "off",
                partial = !OverrideCount.HasValue && (Covered == 0 || Covered + 3L < seconds)
            };
        }
    }

    public sealed partial class Book
    {
        FarmCosts defaults = new FarmCosts();

        // Closed-run corrections never propagate to the default profile.
        void ApplyCosts(Run r, FarmCosts profile)
        {
            if (r.Costs == null) r.Costs = profile;
            else r.Costs.Apply(profile);
            if (!r.End.HasValue) defaults = profile.ForNextRun();
        }
        internal void Configure(Run r, FarmCosts profile)
        {
            Check(r);
            Write("C", r.Id, profile.Characters, profile.GeniePrice, profile.HammerPrice,
                profile.FreeMinutes, profile.OverrideCount);
            ApplyCosts(r, profile);
        }

        // Keep the time line monotonic even when the last ten-second checkpoint was lost.
        void RestoreCosts(Run r, string[] f)
        {
            if (f[0] == "C")
            {
                ApplyCosts(r, new FarmCosts(Int32.Parse(f[2], Inv), Int64.Parse(f[3], Inv), Int64.Parse(f[4], Inv),
                    Int32.Parse(f[5], Inv), f[6].Length == 0 ? (int?)null : Int32.Parse(f[6], Inv)));
                return;
            }
            var c = r.Costs;
            r.Seconds = Math.Max(r.Seconds, Int32.Parse(f[2], Inv));
            c.Covered = c.SavedCoverage = Int32.Parse(f[3], Inv);
            c.Sources = Int32.Parse(f[4], Inv);
            c.Segment = Int32.Parse(f[5], Inv);
            if (f[0] == "H")
                c.Add(new Repair { At = Time(f[6]), Second = Int32.Parse(f[2], Inv), Covered = c.Covered,
                    Segment = c.Segment, Durability = f[7] == "1", Qty = Int32.Parse(f[8], Inv),
                    Before = Int32.Parse(f[9], Inv), After = Int32.Parse(f[10], Inv) });
        }

        internal void FlushCoverage(Run r)
        {
            var c = r.Costs;
            if (c == null || c.Covered == c.SavedCoverage) return;
            Write("O", r.Id, r.Seconds, c.Covered, c.Sources, c.Segment);
            c.SavedCoverage = c.Covered;
        }

        internal void ObserveMeter(Run r, bool durability, int elapsed, int qty, int before, int after)
        {
            Check(r);
            if (r.End.HasValue || r.Costs == null || elapsed < 0 || elapsed > 4 ||
                r.Costs.Covered + elapsed > r.Seconds || qty < 0 || qty > 9999 ||
                before < 0 || after < 0 || (qty > 0 && (durability ? qty != 1 || after <= before : qty != before - after)))
                throw new ArgumentException("Geçersiz tamir ölçümü.");
            var c = r.Costs;
            c.Sources |= durability ? 2 : 1;
            c.Covered += elapsed;
            if (qty == 0)
            {
                if (c.Covered - c.SavedCoverage >= 30) FlushCoverage(r);
                return;
            }
            var repair = new Repair { At = DateTime.Now, Second = r.Seconds, Qty = qty, Durability = durability,
                Before = before, After = after, Covered = c.Covered, Segment = c.Segment };
            Write("H", r.Id, r.Seconds, c.Covered, c.Sources, c.Segment, repair.At.Ticks,
                durability ? 1 : 0, qty, before, after);
            c.SavedCoverage = c.Covered;
            c.Add(repair);
        }
    }
}
