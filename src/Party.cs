using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sonar {
    // Restrict substitutions to likely font/OCR confusions. Never infer a
    // quantity, enhancement, price, or second player from an isolated word.
    internal sealed class PartyNames {
        static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
        internal readonly HashSet<string> Roster;
        static readonly string[] Vocabulary = {
            "Potion of Soul", "Potion of Crisis", "Potion of Life", "Rainworm", "Large Breaker",
            "Iron Bow", "Crimson Robe", "Priest Hacker", "Elemental Staff", "Rapier",
            "Mage Staff", "Alchemy Staff", "Priest Breaker", "Priest Bone Crasher", "Priest Chitin Armor Pants",
            "Green Treasure Chest", "Blue Treasure Chest", "Red Treasure Chest", "Silvery Gem", "Spell Stone Powder", "Tomahawk",
            "Wrist Cutter", "Grim Scythe", "Pike", "Viper Staff", "Great Axe", "Double Blade",
            "Blessed Upgrade Scroll", "Upgrade Scroll", "Abyss Gem", "Magic Hammer",
            "Transformation Scroll", "Armor Enchant Scroll", "Weapon Enchant Scroll",
            "Spell Stone", "Decoration Jewel", "Refined Gemstone", "Tail of Shaula"
        };
        static readonly Dictionary<string,string> Catalog=Vocabulary.ToDictionary(Fold,x=>x,CI);
        static readonly Regex Words = new Regex(@"^[\p{L}\p{Nd}][\p{L}\p{Nd} '\-()&+.]*$", RegexOptions.CultureInvariant);
        static readonly Regex Plus = new Regex(@"\s*(\(\+\d{1,2}\)|\+\d{1,2})$",RegexOptions.CultureInvariant);
        internal PartyNames(string roster) {
            Roster=new HashSet<string>(Regex.Split(roster??"",@"[,\s]+").Where(n=>n.Length>0),CI);
        }
        static string Fold(string text) {
            var key=new StringBuilder();
            foreach(char c in text.Normalize(NormalizationForm.FormD)){
                if(Char.IsWhiteSpace(c)||Char.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark)continue;
                key.Append(c=='ı'?'i':Char.ToLowerInvariant(c));
            }
            return key.ToString();
        }
        static string Strokes(string value) {
            return Fold(value.Replace('I','l'));
        }
        internal string Player(string raw,out bool safe) {
            safe=true;
            if(Roster.Count==0)return raw;
            var exact=Roster.FirstOrDefault(n=>CI.Equals(n,raw));
            if(exact!=null)return exact;
            string key=Strokes(raw);
            var picks=Roster.Where(n=>Strokes(n)==key).Take(2).ToArray();
            if(picks.Length==1)return picks[0];
            // A clipped or prefixed name must be long and unambiguous. Require
            // a strong supporting observation before it contributes to a total.
            safe=false;
            if(picks.Length>1 || key.Length<4)return raw;
            var candidates=Roster.Where(n=>{
                var f=Strokes(n);
                return f.Length>=5 && (Distance(f,key,1)<=1 ||
                    (f.Length>=7 && (key.EndsWith(f,StringComparison.Ordinal)&&key.Length<=f.Length+2)));
            }).Take(2).ToArray();
            return candidates.Length==1?candidates[0]:raw;
        }
        internal static int Distance(string a,string b,int max) {
            if(Math.Abs(a.Length-b.Length)>max)return max+1;
            if(a==b)return 0;
            var row=Enumerable.Range(0,b.Length+1).ToArray();
            for(int i=1;i<=a.Length;i++){
                int prev=row[0],min=i;row[0]=i;
                for(int j=1;j<=b.Length;j++){
                    int old=row[j];
                    row[j]=Math.Min(prev+(a[i-1]==b[j-1]?0:1),Math.Min(old,row[j-1])+1);
                    min=Math.Min(min,row[j]);prev=old;
                }
                if(min>max)return max+1;
            }
            return row[b.Length];
        }
        internal static string Item(string raw,out bool safe,out bool known) {
            string s=raw.Trim();
            // OCR frequently drops spaces or reads j for i and q for g.
            // Restrict these aliases to the exact full word, never a prefix.
            var level=Plus.Match(s);
            var core=level.Success?s.Substring(0,level.Index).Trim():s;
            var suffix=level.Success?" "+level.Groups[1].Value:"";
            string key=Fold(core),hit;
            if(!Catalog.TryGetValue(key,out hit)){
                string alias=key.Replace("potjon","potion").Replace("potionqf","potionof")
                    .Replace("potionoftsoul","potionofsoul").Replace("larqebreaker","largebreaker")
                    .Replace("rainworrn","rainworm").Replace("rainwqrm","rainworm")
                    .Replace("rainvvorrn","rainworm").Replace("maqestaff","magestaff");
                Catalog.TryGetValue(alias,out hit);
            }
            known=hit!=null;
            safe=known || (Words.IsMatch(s) && s.Length>=2 && !s.Any(Char.IsControl)
                && s.Any(Char.IsLetter) && Char.IsLetterOrDigit(s[0]));
            // A near spelling is not evidence for a new item or for a particular
            // existing one. Keep the original for review unless corroborated.
            if(!known && safe && key.Length>=5 && key.Length<=32){
                if(Vocabulary.Any(x=>Distance(Fold(x),key,key.Length>=10?2:1)<=(key.Length>=10?2:1)))
                    safe=false;
            }
            return known?hit+suffix:s;
        }
        internal sealed class Hit {
            internal Drop Value;
            internal bool PlayerOK,ItemOK,Known;
            internal int Weight { get { return (PlayerOK?8:0)+(Known?4:ItemOK?2:0)+(Value.Text.Contains(" got ")?1:0); } }
        }
        internal Hit Read(Drop row) {
            var hit=new Hit{Value=row};
            string oldName=row.Player,oldItem=row.Item;
            row.Player=Player(oldName,out hit.PlayerOK);
            row.Item=Item(oldItem,out hit.ItemOK,out hit.Known);
            row.Alert=!(hit.PlayerOK&&hit.ItemOK)?"unclear":
                (oldName==row.Player&&oldItem==row.Item?"party":"fixed");
            row.Review=true;row.Qty=0;
            return hit;
        }
    }

    // One track per moving row. A row can only match one observation in each
    // frame. A new lower row or a different item is independent, even within ms.
    internal sealed class PartyReader {
        sealed class Track {
            internal int Y;
            internal long First,Last;
            internal bool Done;
            internal readonly List<PartyNames.Hit> Seen=new List<PartyNames.Hit>();
            internal PartyNames.Hit Anchor;
        }
        readonly List<Track> tracks=new List<Track>();
        readonly PartyNames labels;
        readonly Reader parser;
        bool initial=true;
        internal PartyReader(string roster) {
            parser=new Reader("{player} got {item}",roster);
            labels=new PartyNames(roster);
        }
        internal string PlayerLabel(string raw){
            bool sure;
            var value=labels.Player(raw,out sure);
            return sure?value:raw;
        }
        static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        static bool Compatible(PartyNames.Hit a,PartyNames.Hit b) {
            var p=a.Value; var q=b.Value;
            bool samePlayer=Same(p.Player,q.Player),sameItem=Same(p.Item,q.Item);
            if(!samePlayer && a.PlayerOK && b.PlayerOK)return false;
            if(!sameItem && a.Known && b.Known)return false;
            if(sameItem)return samePlayer ||
                PartyNames.Distance(p.Player.ToLowerInvariant(),q.Player.ToLowerInvariant(),2)<=2;
            if(!samePlayer||p.Item.Contains("+")||q.Item.Contains("+"))return false;
            int max=Math.Min(p.Item.Length,q.Item.Length)>=9?2:1;
            return PartyNames.Distance(p.Item.ToLowerInvariant(),q.Item.ToLowerInvariant(),max)<=max;
        }
        internal List<Drop> Feed(string[] lines,int[] ys,long ms) {
            var result=Collect(ms,false);
            var used=new HashSet<Track>();
            for(int i=0;i<lines.Length&&i<ys.Length;i++){
                int y=ys[i];if(y<0)continue;
                Drop d=parser.Read(lines[i]);if(d==null)continue;
                var hit=labels.Read(d);
                var track=tracks.Where(t=>!used.Contains(t)&&y<=t.Y+4&&Compatible(t.Anchor,hit))
                    .OrderBy(t=>Math.Abs(t.Y-y)).ThenByDescending(t=>t.Last).FirstOrDefault();
                if(track==null) {
                    track=new Track{First=ms,Done=initial,Anchor=hit};
                    tracks.Add(track);
                }
                used.Add(track);
                track.Last=ms;track.Y=y;
                if(hit.Weight>track.Anchor.Weight)track.Anchor=hit;
                if(!track.Done && track.Seen.Count<36)track.Seen.Add(hit);
            }
            initial=false;
            return result;
        }
        internal List<Drop> Collect(long ms,bool flush) {
            var saved=new List<Drop>();
            foreach(var t in tracks) {
                if(t.Done||(!flush&&ms-t.First<2000&&ms-t.Last<1200))continue;
                var group=t.Seen.GroupBy(x=>x.Value.Player+"\n"+x.Value.Item,StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(g=>g.Any(h=>h.PlayerOK&&h.ItemOK))
                    .ThenByDescending(g=>g.Count()).ThenByDescending(g=>g.Max(h=>h.Weight)).First();
                var best=group.OrderByDescending(h=>h.Weight).First();
                Drop row=best.Value;
                row.At=t.Seen[0].Value.At;
                if(!best.Known && group.Count()<2)row.Alert="unclear";
                saved.Add(row);t.Done=true;t.Seen.Clear();
            }
            tracks.RemoveAll(t=>flush || ms-t.Last>2500);
            return saved;
        }
    }

    // v0.14/0.15 had no row positions in the journal. Apply this conservative
    // projection only to old, unconfirmed party notices, never to a manual edit,
    // a paid item, or a new track with spatial evidence. No journal write.
    internal static class PartyHistory {
        internal static void Resolve(IEnumerable<Run> runs,string roster){
            var parser=new Reader("{player} got {item}");
            var configured=new PartyNames(roster);
            foreach(var run in runs) {
                if(!run.Drops.Any(d=>d.Qty==0&&d.Review&&d.Alert==null))continue;
                var labels=run.Drops.Any(d=>configured.Roster.Contains(d.Player))?configured:new PartyNames("");
                var recent=new Dictionary<string,Drop>(StringComparer.OrdinalIgnoreCase);
                var last=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
                var since=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
                foreach(var d in run.Drops.OrderBy(x=>x.At)){
                    if(d.Qty!=0||!d.Review||d.Alert!=null||String.IsNullOrEmpty(d.Text))continue;
                    var parsed=parser.Read(d.Text);
                    if(parsed==null) {
                        if(Regex.IsMatch(d.Text,@"^\S+ (?:got|qot|aot|g0t|çıot) ",RegexOptions.IgnoreCase)) d.Alert="unclear";
                        continue;
                    }
                    if(!String.Equals(d.Item,parsed.Item,StringComparison.OrdinalIgnoreCase))continue;
                    var hit=labels.Read(parsed);
                    d.Alert=parsed.Alert;
                    if(hit.PlayerOK)d.Player=parsed.Player;
                    if(hit.ItemOK)d.Item=parsed.Item;
                    if(!hit.PlayerOK||!hit.ItemOK)continue;
                    var key=d.Player+"\n"+d.Item;
                    // Historical data cannot prove whether two identical records
                    // were separate. Keep suspected repeats available for review.
                    if(recent.ContainsKey(key) && (d.At-last[key]).TotalMilliseconds<=4000 &&
                        (d.At-since[key]).TotalMilliseconds<=6500) d.Alert="repeat";
                    else {recent[key]=d;since[key]=d.At;}
                    last[key]=d.At;
                }
            }
        }
    }
}
