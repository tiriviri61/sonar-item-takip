using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sonar
{
    public sealed class Drop
    {
        public string Id { get; set; }
        public string Player { get; set; }
        public string Item { get; set; }
        public string Text { get; set; }
        public DateTime At { get; set; }
        public int Qty { get; set; }
        public long? Price { get; set; }
        public bool Review { get; set; }
        // Local detection state. The original OCR text remains untouched.
        internal string Alert;
        internal bool Excluded { get { return Alert == "unclear" || Alert == "repeat"; } }
    }

    public sealed class Run
    {
        string monster = "", location = "", note = "";
        public string Monster { get { return monster; } set { monster = value ?? ""; } }
        public string Location { get { return location; } set { location = value ?? ""; } }
        public string Note { get { return note; } set { note = value ?? ""; } }
        public string Id { get; set; }
        public DateTime Start { get; set; }
        public DateTime? End { get; set; }
        public int Seconds { get; set; }
        internal FarmCosts Costs;
        public List<Drop> Drops { get; set; }
        public Run() { Drops = new List<Drop>(); }
    }

    // Compare visible rows in scroll order. A set of item names would lose real,
    // consecutive drops. No frame pixels or unrelated rows are written to disk.
    public sealed class Reader
    {
        const string PlayerPattern = @"(?<player>[\p{L}\p{Nd}_-]{1,40})";
        static readonly Regex PlayerName = Rx(@"\A" + PlayerPattern + @"\z");
        static readonly Regex PlayerSeparators = Rx(@"[,\s]+");
        const string Prefix = @"^(?:\[?\d{1,2}:\d{2}(?::\d{2})?\]?\s+)?";
        const string Who = @"(?:\[\s*" + PlayerPattern + @"\s*\]|" + PlayerPattern + @")\s+";
        static readonly Regex English = Rx(Prefix + Who +
            @"(?:has\s+)?(?:obtained|acquired|received|picked\s+up|looted|got)\s+(?<body>.+?)\s*[.!]?$");
        static readonly Regex Turkish = Rx(Prefix + Who +
            @"(?<body>.+?)\s+(?:ald[ıi]|elde\s+etti|kazand[ıi])\s*[.!]?$");
        static readonly Regex Trading = Rx(@"(?:^|\s)(?:buy|sell|wtb|wts|purchased|merchant|sat[ıi]n|sat[ıi]ş)(?:\s|$|:)");
        // Match a status unit at the start or after a numeric amount, not
        // arbitrary substrings in names such as "Damage Scroll" or "HP Potion".
        const string Stat = @"(?:damage|dmg|hit|hp(?: ?/ ?mp)?|mp|health|mana|healing|hit points?|magic points?|"
            + @"xp|exp|experience|combat|hasar[ıi]?|zarar|can|tecr[üu]be|deney[İi]m|darbe|[İi]sabet)";
        const string Modifier = @"(?:points? of|points?|bonus|combat|critical|physical|magic(?:al)?|fire|"
            + @"poison|ice|lightning|extra|attack|puan(?:l[ıi]k)?|krit[İi]k|f[İi]z[İi]ksel|b[üu]y[üu]|ek|sava[şs])";
        static readonly Regex Combat = Rx(
            @"(?:^|(?<=\d)[ %\]\)]*)(?:" + Modifier + @" ){0,3}" + Stat +
            @"(?: (?:points?|puan[ıi]?|bonusu?|healing|restored|recovery|recovered))?" +
            @"(?:[ \d.,%+\-()/\[\]]*| (?:from|by|for|due to|against|via|ile|nedeniyle) .+| \((?:critical|critical hit|krit[İi]k)\))$");
        static readonly Regex CountSuffix = Rx(@"^(?<item>.+?)(?:\s+|(?<=\]))(?:[x×]\s*(?<qty>[\d?+.,\-oIl][^\s]{0,15})|(?<qty>\d{1,12})\s*[x×]|\([x×]\s*(?<qty>\d{1,12})\))$");
        static readonly Regex CountPrefix = Rx(@"^(?:(?<qty>\d{1,12})\s*[x×]|[x×]\s*(?<qty>\d{1,12}))(?:\s+|(?=\[))(?<item>.+)$");
        static readonly Regex Singular = Rx(@"^(?:an?|bir)\s+(?<item>.+)$");
        static readonly Regex Spaces = Rx(@"\s+");
        static readonly Regex Placeholder = Rx(@"\{(?:player|item|qty)\}");
        readonly Regex custom;
        // These OCR variants of "got" are candidates only in the party
        // profile. Keep the original text and never infer a stack count.
        readonly Regex partyCandidate;
        readonly HashSet<string> tracked;
        string[] previous;

        static Regex Rx(string pattern)
        {
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                             TimeSpan.FromMilliseconds(60));
        }

        static string Clean(string s)
        {
            return Spaces.Replace((s ?? "").Trim(), " ");
        }

        public Reader(string template) : this(template, null) { }

        public Reader(string template, string trackedPlayers)
        {
            if (!String.IsNullOrWhiteSpace(trackedPlayers))
            {
                string[] names = PlayerSeparators.Split(trackedPlayers).Where(s => s.Length != 0).ToArray();
                if (names.Length == 0 || names.Length > 8 || names.Any(s => !PlayerName.IsMatch(s)))
                    throw new FormatException("Virgül veya boşlukla en fazla 8 karakter adı girin. Her ad 1–40 harf, rakam, alt çizgi veya tire içerebilir.");
                tracked = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            }
            template = Clean(template);
            if (template.Length == 0) return;
            if (template.Length > 240) throw new FormatException("Şablon en fazla 240 karakter olabilir.");
            StringBuilder pattern = new StringBuilder("^");
            int pos = 0;
            HashSet<string> seen = new HashSet<string>();
            foreach (Match m in Placeholder.Matches(template))
            {
                string key = m.Value.ToLowerInvariant();
                if (!seen.Add(key) || (pos != 0 && m.Index == pos))
                    throw new FormatException("Her alanı bir kez yazın ve alanların arasına ayraç koyun.");
                pattern.Append(Regex.Escape(template.Substring(pos, m.Index - pos)));
                pattern.Append(key == "{player}" ? PlayerPattern :
                    key == "{qty}" ? @"(?<qty>\S{1,16}?)" : @"(?<item>.{1,150}?)");
                pos = m.Index + m.Length;
            }
            pattern.Append(Regex.Escape(template.Substring(pos))).Append("$");
            string literal = Placeholder.Replace(template, "");
            if (!seen.Contains("{player}") || !seen.Contains("{item}") ||
                literal.IndexOfAny(new char[] { '{', '}' }) != -1 ||
                !literal.Any(Char.IsLetter))
                throw new FormatException("Şablonda {player}, {item} ve drop mesajına özgü bir sözcük olmalı. Adet için {qty} kullanın.");
            custom = Rx(pattern.ToString());
            if (String.Equals(template,"{player} got {item}",StringComparison.OrdinalIgnoreCase))
                partyCandidate=Rx("^"+PlayerPattern+@" (?:qot|aot|çıot|g0t) (?<item>.{1,150})$");
        }

        public bool LostOverlap { get; private set; }
        public void Reset() { previous = null; LostOverlap = false; }
        public static Drop Parse(string line, string template) { return new Reader(template).Read(line); }
        public static Drop Parse(string line, string template, string trackedPlayers)
        {
            return new Reader(template, trackedPlayers).Read(line);
        }

        internal Drop Read(string input)
        {
            if (String.IsNullOrWhiteSpace(input) || input.Length > 320) return null;
            string line = Clean(input);
            if (Trading.IsMatch(line)) return null;
            Match match = (custom ?? English).Match(line);
            if (!match.Success && partyCandidate!=null) match=partyCandidate.Match(line);
            if (custom == null && !match.Success) match = Turkish.Match(line);
            if (!match.Success) return null;
            string player = match.Groups["player"].Value;
            string item = custom == null ? match.Groups["body"].Value : match.Groups["item"].Value;
            string number = match.Groups["qty"].Value;
            if (custom == null)
            {
                Match count = CountSuffix.Match(item);
                if (!count.Success) count = CountPrefix.Match(item);
                if (count.Success)
                {
                    item = count.Groups["item"].Value;
                    number = count.Groups["qty"].Value;
                }
                else
                {
                    Match one = Singular.Match(item);
                    if (one.Success) { item = one.Groups["item"].Value; number = "1"; }
                }
            }
            item = item.Trim();
            if (item.StartsWith("[") && item.EndsWith("]"))
                item = item.Substring(1, item.Length - 2).Trim();
            if (item.Length == 0 || item.Length > 150 || !item.Any(Char.IsLetterOrDigit) ||
                item.Contains(":") || item.Contains("@") || item.Contains("://")) return null;
            if ((custom == null || partyCandidate != null) && Combat.IsMatch(item)) return null;
            int qty;
            if (!Int32.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out qty) ||
                qty <= 0 || CountSuffix.IsMatch(item) || CountPrefix.IsMatch(item))
                qty = 0;
            return new Drop {
                At = DateTime.Now, Player = player, Item = item, Text = line, Qty = qty,
                Review = qty == 0 || (tracked != null && !tracked.Contains(player)) ||
                    item.IndexOfAny(new char[] { '[', ']', '?', '\uFFFD' }) >= 0
            };
        }

        static bool Same(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public List<Drop> Feed(string[] lines)
        {
            LostOverlap = false;
            var result = new List<Drop>();
            string[] frame = (lines ?? new string[0]).Where(s => !String.IsNullOrWhiteSpace(s))
                .Select(Clean).ToArray();
            string[] old = previous;
            if (old == null) { previous = frame; return result; }
            // A transient blank (occlusion or failed OCR) is not proof of a scroll.
            if (frame.Length == 0) return result;
            previous = frame;
            int overlap = Math.Min(old.Length, frame.Length);
            while (overlap > 0)
            {
                int k = 0;
                while (k < overlap && Same(old[old.Length - overlap + k], frame[k])) k++;
                if (k == overlap) break;
                overlap--;
            }
            if (overlap == frame.Length) return result;
            // If a row flickered, a fixed-position match farther down proves the
            // preceding rows are still old. Do not re-add those on the next frame.
            bool uncertain = overlap == 0 && old.Length != 0;
            if (uncertain)
            {
                for (int i = Math.Min(old.Length, frame.Length) - 1; i >= 0; --i)
                    if (Same(old[i], frame[i])) { overlap = i + 1; break; }
                LostOverlap = overlap == 0;
            }
            for (int i = overlap; i < frame.Length; i++)
            {
                Drop d = Read(frame[i]);
                if (d == null) continue;
                if (uncertain)
                {
                    if (old.Any(row => Same(row, frame[i]))) continue;
                    d.Review = true;
                }
                result.Add(d);
            }
            return result;
        }
    }

    // One complete UTF-8 journal record per change. Text fields are encoded so
    // user input cannot inject another record. Only the open session is repriced.
    public sealed partial class Book
    {
        internal string[] PartyRoster = new string[0];
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        readonly string path;
        readonly Dictionary<string, Run> index = new Dictionary<string, Run>();
        readonly HashSet<string> ids = new HashSet<string>();
        bool writeFailed;
        int checkpoint;
        public long Revision { get; private set; }
        public List<Run> Runs { get; private set; }
        public Dictionary<string, long> Prices { get; private set; }
        public Book(string directory) : this(directory,false) {}
        internal Book(string directory, bool snapshot)
        {
            path = Path.Combine(directory, "sonar-v1.log");
            Runs = new List<Run>();
            Prices = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (snapshot)
            {
                // The running tracker can append while the read-only report is open.
                // A partial record belongs to the next refresh, never truncate it.
                using (var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using (var ms=new MemoryStream())
                {
                    f.CopyTo(ms);
                    var bytes=ms.ToArray();
                    int n=Array.LastIndexOf(bytes,(byte)10);
                    if(n>=0)foreach(string line in Utf8.GetString(bytes,0,n).Split('\n'))Replay(line.TrimEnd('\r').Split('|'));
                }
                return;
            }
            Directory.CreateDirectory(directory);
            if (!File.Exists(path)) return;
            // A crash can cut off the final line. Never join it to the next event.
            using (var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                if (file.Length > 0)
                {
                    file.Position = file.Length - 1;
                    if (file.ReadByte() != 10)
                    {
                        long pos = file.Length;
                        while (pos > 0)
                        {
                            file.Position = --pos;
                            if (file.ReadByte() == 10) { pos++; break; }
                        }
                        file.SetLength(pos);
                        file.Flush(true);
                    }
                }
            }
            foreach (string line in File.ReadLines(path, Utf8)) Replay(line.Split('|'));
            if (Runs.Count > 0) checkpoint = Runs[Runs.Count - 1].Seconds;
        }

        static string Encode(string s) { return Convert.ToBase64String(Utf8.GetBytes(s ?? "")); }
        static string Decode(string s) { return Utf8.GetString(Convert.FromBase64String(s)); }
        static string Key() { return Guid.NewGuid().ToString("N"); }
        static string Coin(long? value) { return value.HasValue ? value.Value.ToString(Inv) : ""; }
        static long? ReadCoin(string s) { return s.Length == 0 ? (long?)null : Int64.Parse(s, Inv); }
        static DateTime Time(string s) { return new DateTime(Int64.Parse(s, Inv), DateTimeKind.Local); }
        void Write(params object[] fields)
        {
            if (fields[0].ToString() != "T" && fields[0].ToString() != "O") Revision++;
            if (writeFailed) throw new IOException("Kayıt yarıda kaldı. Uygulamayı yeniden açın.");
            string line = String.Join("|", fields.Select(x => Convert.ToString(x, Inv))) + "\n";
            byte[] bytes = Utf8.GetBytes(line);
            try
            {
                using (var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
            }
            catch (IOException) { writeFailed = true; throw; }
        }
        void Register(Run run) { index.Add(run.Id, run); Runs.Add(run); }
        void Check(Run run)
        {
            Run stored;
            if (run == null || run.Id == null || !index.TryGetValue(run.Id, out stored) || stored != run)
                throw new ArgumentException("Oturum bu deftere ait değil.");
        }
        void Put(Run run, Drop d)
        {
            // A long session mostly consists of appends, including during replay.
            if (ids.Add(d.Id)) { run.Drops.Add(d); return; }
            int i = run.Drops.FindIndex(x => x.Id == d.Id);
            if (i < 0) run.Drops.Add(d); else run.Drops[i] = d;
        }
        void SetPrice(string item, long? price)
        {
            if (price.HasValue) Prices[item] = price.Value; else Prices.Remove(item);
            Run active = Runs.LastOrDefault();
            if (active != null && !active.End.HasValue)
                foreach (Drop d in active.Drops)
                    if (String.Equals(d.Item, item, StringComparison.OrdinalIgnoreCase)) d.Price = price;
        }
        void Replay(string[] f)
        {
            switch (f[0])
            {
                case "S":
                    // Original S records have three fields. Labeled starts keep
                    // the same prefix, with all three labels in the same write.
                    var run = new Run { Id = f[1], Start = Time(f[2]) };
                    if (f.Length == 6 || f.Length == 9) RestoreLabel(run, f, 3);
                    else if (f.Length != 3) throw new InvalidDataException("Oturum başlığı okunamadı.");
                    if (f.Length == 9) run.Costs = new FarmCosts(Int32.Parse(f[6], Inv), Int64.Parse(f[7], Inv), Int64.Parse(f[8], Inv));
                    Register(run);
                    break;
                case "C": case "H": case "O": RestoreCosts(index[f[1]], f); break;
                case "L": RestoreLabel(index[f[1]], f, 2); break;
                case "T":
                    var tick = index[f[1]];
                    int seconds = Int32.Parse(f[2], Inv);
                    if (f.Length == 5 && f[3] == "resume-v1")
                    {
                        if (seconds != tick.Seconds || !CanResume(tick, Int64.Parse(f[4], Inv)))
                            throw new InvalidDataException("Oturum devam kaydı kapanışla eşleşmedi.");
                        tick.End = null;
                    }
                    tick.Seconds = seconds;
                    break;
                case "F":
                    index[f[1]].End = Time(f[2]);
                    index[f[1]].Seconds = Int32.Parse(f[3], Inv);
                    break;
                case "P": SetPrice(Decode(f[1]), ReadCoin(f[2])); break;
                case "R": index[f[1]].Drops.RemoveAll(d => d.Id == f[2]); break;
                case "D":
                    Put(index[f[1]], new Drop {
                        Id = f[2], At = Time(f[3]), Player = Decode(f[4]), Item = Decode(f[5]),
                        Qty = Int32.Parse(f[6], Inv), Price = ReadCoin(f[7]), Review = f[8] == "1",
                        Text = Decode(f[9]), Alert = f.Length>10 ? f[10] : null
                    });
                    break;
                default: throw new InvalidDataException("Oturum dosyası okunamadı.");
            }
        }
        static void RestoreLabel(Run run, string[] fields, int offset)
        {
            run.Monster = Decode(fields[offset]);
            run.Location = Decode(fields[offset + 1]);
            run.Note = Decode(fields[offset + 2]);
        }
        static string LabelField(string value, int limit, bool multiline)
        {
            value = (value ?? "").Trim();
            if (value.Length > limit || value.Any(c => Char.IsControl(c) &&
                !(multiline && (c == '\n' || c == '\r' || c == '\t'))))
                throw new ArgumentException("Farm bilgileri geçersiz. Yaratık 64, bölge 80, not 200 karakteri aşamaz.");
            Utf8.GetByteCount(value);
            return value;
        }
        static void ValidateLabel(ref string monster, ref string location, ref string note)
        {
            monster = LabelField(monster, 64, false);
            location = LabelField(location, 80, false);
            note = LabelField(note, 200, true);
            if (monster.Length == 0 && location.Length == 0)
                throw new ArgumentException("Yaratık adı veya bölge girin.");
        }
        public void Label(Run run, string monster, string location, string note)
        {
            Check(run);
            ValidateLabel(ref monster, ref location, ref note);
            if (run.Monster == monster && run.Location == location && run.Note == note) return;
            Write("L", run.Id, Encode(monster), Encode(location), Encode(note));
            run.Monster = monster;
            run.Location = location;
            run.Note = note;
        }
        public Run Begin() { return StartRun(new Run()); }
        public Run Begin(string monster, string location, string note)
        {
            // Invalid input must not implicitly finish an interrupted session.
            ValidateLabel(ref monster, ref location, ref note);
            return StartRun(new Run { Monster = monster, Location = location, Note = note });
        }
        Run StartRun(Run run)
        {
            Run old = Runs.LastOrDefault();
            if (old != null && !old.End.HasValue)
                Close(old, old.Seconds, old.Start.AddSeconds(old.Seconds));
            run.Id = Key();
            run.Start = DateTime.Now;
            run.Costs = defaults.ForNextRun();
            Write("S", run.Id, run.Start.Ticks, Encode(run.Monster), Encode(run.Location), Encode(run.Note),
                run.Costs.Characters, run.Costs.GeniePrice, run.Costs.HammerPrice);
            Register(run);
            checkpoint = 0;
            return run;
        }
        public void Tick(Run run, int activeSeconds)
        {
            Check(run);
            if (run.End.HasValue) return;
            run.Seconds = Math.Max(run.Seconds, activeSeconds);
            if (run.Seconds - checkpoint >= 10)
            {
                Write("T", run.Id, run.Seconds);
                checkpoint = run.Seconds;
            }
        }
        void Close(Run run, int activeSeconds, DateTime at)
        {
            FlushCoverage(run);
            int seconds = Math.Max(run.Seconds, activeSeconds);
            Write("F", run.Id, at.Ticks, seconds);
            run.Seconds = seconds;
            run.End = at;
        }
        public void Finish(Run run, int activeSeconds)
        {
            Check(run);
            if (!run.End.HasValue) Close(run, activeSeconds, DateTime.Now);
        }
        bool CanResume(Run run, long closedAt)
        {
            return run != null && run == Runs.LastOrDefault() && run.End.HasValue &&
                run.End.Value.Ticks == closedAt && !Runs.Any(r => !r.End.HasValue);
        }
        // Only the exact final closure can be continued. Old readers understand
        // the checkpoint and see the original closure until the next Finish.
        internal Run ResumeLast(string id, long closedAt)
        {
            Run last = Runs.LastOrDefault();
            if (!CanResume(last, closedAt) || last.Id != id)
                throw new InvalidOperationException("Son kapanan oturum değişti. Otomatik devam iptal edildi.");
            Write("T", last.Id, last.Seconds, "resume-v1", closedAt);
            last.End = null;
            checkpoint = last.Seconds;
            Revision++;
            return last;
        }
        public void Save(Run run, Drop d)
        {
            Check(run);
            if (d == null || String.IsNullOrWhiteSpace(d.Item) || String.IsNullOrWhiteSpace(d.Player) ||
                d.Qty < 0 || d.Price < 0) throw new ArgumentException("Geçersiz drop kaydı.");
            d.Player = d.Player.Trim();
            d.Item = d.Item.Trim();
            if (d.Qty == 0) d.Review = true;
            if (d.At == default(DateTime)) d.At = DateTime.Now;
            bool fresh = String.IsNullOrEmpty(d.Id);
            if (fresh) d.Id = Key();
            Guid id;
            if (!Guid.TryParseExact(d.Id, "N", out id)) throw new ArgumentException("Geçersiz kayıt kimliği.");
            long price;
            if (!d.Price.HasValue && (fresh || !run.End.HasValue) && Prices.TryGetValue(d.Item, out price))
                d.Price = price;
            Write("D", run.Id, d.Id, d.At.Ticks, Encode(d.Player), Encode(d.Item), d.Qty,
                  Coin(d.Price), d.Review ? "1" : "0", Encode(d.Text), d.Alert ?? "");
            Put(run, d);
        }
        public void Remove(Run run, Drop d)
        {
            Check(run);
            if (d == null || !run.Drops.Any(x => x.Id == d.Id)) return;
            Write("R", run.Id, d.Id);
            run.Drops.RemoveAll(x => x.Id == d.Id);
        }
        public void Price(string item, long? price)
        {
            if (String.IsNullOrWhiteSpace(item) || price < 0) throw new ArgumentException("Geçersiz fiyat.");
            item = item.Trim();
            Write("P", Encode(item), Coin(price));
            SetPrice(item, price);
        }
        static string Cell(string text)
        {
            string s = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            if (s.Length != 0 && "=+-@＝＋－＠".IndexOf(s[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        public static void Export(Run run, string path)
        {
            if (run == null) throw new ArgumentNullException("run");
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                Export(run, stream);
        }
        public static void Export(Run run, Stream stream)
        {
            if (run == null) throw new ArgumentNullException("run");
            using (var writer = new StreamWriter(stream, new UTF8Encoding(true), 4096, true))
            {
                writer.WriteLine("Tarih;Karakter;Item;Adet;Birim coin;Toplam coin;Durum;Yaratık;Bölge;Not");
                string labels = String.Join(";", Cell(run.Monster), Cell(run.Location), Cell(run.Note));
                foreach (Drop d in run.Drops)
                {
                    string total = (d.Review || !d.Price.HasValue || d.Qty <= 0) ? "" :
                        ((decimal)d.Qty * d.Price.Value).ToString(Inv);
                    writer.WriteLine(String.Join(";", d.At.ToString("yyyy-MM-dd HH:mm:ss", Inv),
                        Cell(d.Player), Cell(d.Item), d.Qty == 0 ? "" : d.Qty.ToString(Inv),
                        Coin(d.Price), total, d.Excluded ? (d.Alert=="repeat"?"Olası tekrar":"Belirsiz") :
                          d.Review ? "İnceleme" : "Onaylı", labels));
                }
            }
        }
    }
}
