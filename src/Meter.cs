using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Sonar
{
    // Feed one tightly cropped OCR result per active second. A positive return
    // is an incremental inference, never the whole session total.
    internal sealed class RepairMeter
    {
        const int Gap = 8;
        const int RepairCooldown = 15;
        const int MaxCountStep = 3;
        const int MaxCountBatch = 6;
        const string Number = @"(?:[1-9][0-9]{0,2}(?:[.,\u00a0\u202f][0-9]{3}){1,3}|[0-9]{1,10})";
        const string Ratio = @"(?<value>" + Number + @")\s*[/／⁄]\s*(?<max>" + Number + @")";
        const string Remaining = @"(?:Kalan|Adet|Remaining|Count|Quantity)";
        const string Hammer = @"(?:Gen[iı]e\s+Hammer)";
        const string Label = @"(?:(?:" + Hammer + @"(?:\s+" + Remaining + @")?|" +
            Remaining + @"(?:\s+" + Hammer + @")?)\s*[:：]?\s*)?";
        const string Wear = @"(?:(?:(?:Weapon\s+)?Durability|Dayan[ıi]kl[ıi]l[ıi]k)\s*[:：]?\s*)?";
        static readonly Regex CountForm = Pattern(Label +
            @"(?:(?<x>[x×])\s*)?(?:(?<left>[\[(])\s*)?(?:" + Ratio + @"|(?<value>" + Number +
            @"))(?:\s*(?<right>[\])]))?(?:\s*(?<suffix>adet|[x×]))?");
        static readonly Regex WearForm = Pattern(Wear + @"(?:(?<left>[\[(])\s*)?" + Ratio + @"(?:\s*(?<right>[\])]))?");

        readonly bool durability;
        int lastTime, lastValid, lastStable;
        int previous, previousMax, stableMax, streak, firstSeen;
        int beforeRefill, refillTime;
        int lowTime, lastRepair;
        bool stepped, canArm;

        public int? Value { get; private set; }
        public int Maximum { get; private set; }
        public string Warning { get; private set; }

        public RepairMeter(bool durability)
        {
            this.durability = durability;
            Reset();
        }

        static Regex Pattern(string body)
        {
            return new Regex(@"\A" + body + @"\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(50));
        }

        // Only complete three-digit groups are separators. Never substitute
        // O/I for a digit, strip arbitrary text or pick a number out of chat.
        static bool Numeric(string token, ref char separator, out int n)
        {
            n = 0;
            var digits = new StringBuilder();
            foreach (char c in token)
            {
                if (c >= '0' && c <= '9') digits.Append(c);
                else if (separator == '\0' || separator == c) separator = c;
                else return false;
            }
            return Int32.TryParse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        public static int? Parse(string[] lines, bool durability, out int max)
        {
            int capacity;
            int? value = Read(lines, durability, out capacity);
            max = durability && value.HasValue ? capacity : 0;
            return value;
        }

        static int? Read(string[] lines, bool durability, out int capacity)
        {
            capacity = 0;
            if (lines == null || lines.Length == 0 || lines.Length > 12) return null;
            var text = new StringBuilder();
            foreach (string line in lines)
            {
                if (String.IsNullOrWhiteSpace(line)) continue;
                if (line.Length > 160 || text.Length + line.Length > 160) return null;
                if (text.Length > 0) text.Append(' ');
                text.Append(line.Trim());
            }
            Match match;
            try { match = (durability ? WearForm : CountForm).Match(text.ToString()); }
            catch (RegexMatchTimeoutException) { return null; }
            if (!match.Success) return null;
            string pair = match.Groups["left"].Value + match.Groups["right"].Value;
            if (pair.Length > 0 && pair != "()" && pair != "[]") return null;
            if (match.Groups["x"].Success && match.Groups["suffix"].Success) return null;
            char separator = '\0';
            int value;
            if (!Numeric(match.Groups["value"].Value, ref separator, out value)) return null;
            if (match.Groups["max"].Success)
            {
                if (!Numeric(match.Groups["max"].Value, ref separator, out capacity) ||
                    capacity < 1 || value > capacity) return null;
            }
            if (!durability && (value > 9999 || capacity > 9999)) return null;
            return value;
        }

        public void Reset()
        {
            Value = null;
            Maximum = 0;
            lastTime = lastValid = lastStable = -1;
            previous = previousMax = stableMax = streak = firstSeen = 0;
            beforeRefill = refillTime = lowTime = lastRepair = -1;
            stepped = false;
            canArm = true;
            Warning = "";
        }

        public int Feed(string[] lines, int seconds)
        {
            if (seconds < 0 || seconds == lastTime) return 0;
            if (seconds < lastTime) Reset();
            lastTime = seconds;
            int max;
            int? reading = Read(lines, durability, out max);
            if (!reading.HasValue)
            {
                streak = 0;
                stepped = false;
                Warning = "Sayaç net okunamadı.";
                return 0;
            }
            bool gap = lastValid >= 0 && seconds - lastValid > Gap;
            if (gap || (lastStable >= 0 && seconds - lastStable > Gap))
            {
                // No inference across a hidden panel, a long OCR failure or
                // an extended sequence of changing, unconfirmed numbers.
                int repair = lastRepair;
                Reset();
                lastRepair = repair;
                lastTime = seconds;
            }
            int value = reading.Value;
            bool consecutive = streak > 0 && max == previousMax && seconds - lastValid <= 2;
            if (!consecutive || value != previous)
            {
                stepped = consecutive && Value.HasValue && max == stableMax &&
                    previous < Value.Value && previous > value && previous - value <= MaxCountStep;
                firstSeen = seconds;
                streak = 1;
            }
            else streak++;

            int spent = durability ? ObserveWear(value, max, seconds, consecutive)
                                   : ObserveCount(value, max, seconds);
            previous = value;
            previousMax = max;
            lastValid = seconds;
            return spent;
        }

        void Accept(int value, int max, int seconds, string warning)
        {
            Value = value;
            stableMax = max;
            Maximum = durability ? max : 0;
            lastStable = seconds;
            Warning = warning;
        }

        int ObserveCount(int value, int max, int t)
        {
            if (streak < 2) { Warning = "Adet doğrulanıyor."; return 0; }
            if (!Value.HasValue || max != stableMax)
            {
                beforeRefill = -1;
                Accept(value, max, t, Value.HasValue ? "Sayaç değişti, başlangıç yenilendi." : "");
                return 0;
            }
            int delta = Value.Value - value;
            if (delta < 0)
            {
                if (streak < 4) { Warning = "İkmal doğrulanıyor."; return 0; }
                beforeRefill = Value.Value;
                refillTime = t;
                Accept(value, max, t, "Adet arttı, başlangıç yenilendi.");
                return 0;
            }
            if (delta == 0) { Accept(value, max, t, ""); return 0; }

            // Isolated large jumps usually indicate a missing OCR digit.
            // A succession of small decrements can corroborate a larger batch.
            bool excessive = delta > MaxCountBatch ||
                (delta > MaxCountStep && (!stepped || delta > firstSeen - lastStable + 1));
            if (excessive)
            {
                Warning = "Ani düşüş sayılmadı.";
                if (streak >= 5) Accept(value, max, t, Warning);
                return 0;
            }
            if (delta > 1 && streak < 3 && (!stepped || value == 0))
            {
                Warning = "Çoklu düşüş doğrulanıyor.";
                return 0;
            }
            // A replay of the preceding higher number can resemble a refill.
            if (beforeRefill >= 0 && t - refillTime <= 6 && value <= beforeRefill)
            {
                Accept(value, max, t, "Önceki değere dönüş sayılmadı.");
                beforeRefill = -1;
                return 0;
            }
            beforeRefill = -1;
            Accept(value, max, t, "");
            return delta;
        }

        static bool Low(int value, int max)
        {
            // Absolute 100 is useful on smaller weapons, but can never cover
            // more than 30% of an unusually small scale.
            return (long)value * 100 <= 15L * max || (value <= 100 && (long)value * 100 <= 30L * max);
        }

        static bool Full(int value, int max) { return (long)value * 100 >= 95L * max; }

        int ObserveWear(int value, int max, int t, bool consecutive)
        {
            if (Value.HasValue && stableMax != max)
            {
                lowTime = -1;
                canArm = true;
            }
            if (lowTime >= 0 && t - lowTime > 4) lowTime = -1;
            // A weapon can lose durability between captures. Confirm a pair
            // of similar readings, rather than requiring two identical values.
            bool coherent = consecutive && value <= previous &&
                (long)(previous - value) * 100 <= Math.Max(100L, 15L * max);
            if (!coherent)
            {
                // A lone, unconfirmed high value between two low readings
                // must neither count a repair nor erase confirmed low wear.
                if (consecutive && previous > value && !Low(previous, max) &&
                    (!Value.HasValue || stableMax != max || !Low(Value.Value, max)))
                {
                    lowTime = -1;
                    canArm = false;
                }
                Warning = "Dayanıklılık doğrulanıyor.";
                return 0;
            }
            bool changed = Value.HasValue && stableMax != max;
            Accept(value, max, t, changed ? "Silah sınırı değişti, başlangıç yenilendi." : "");
            if (Full(previous, max) && Full(value, max))
            {
                bool repair = lowTime >= 0 && (lastRepair < 0 || t - lastRepair >= RepairCooldown);
                lowTime = -1;
                canArm = false;
                if (repair) { lastRepair = t; return 1; }
            }
            else if (Low(previous, max) && Low(value, max))
            {
                if (canArm) lowTime = t;
            }
            else if (!Low(value, max))
            {
                lowTime = -1;
                // Require intervening wear before a second transition.
                if (value < previous && !Full(previous, max)) canArm = true;
            }
            return 0;
        }
    }
}
