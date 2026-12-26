using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using Sonar;

internal static class OpticsTests
{

    static readonly string[] PartyRows = {
        "Picked up 1056 Coins.", "Picked up Potion of Soul", "UnitA got Potion of Soul",
        "Picked up Wrist Cutter", "UnitB got Wrist Cutter", "UnitC got Rainworm"
    };
    static readonly int[] Position = { 2, 3, 4, 14, 15, 28 };
    static void Stroke(Graphics g,Font font,int x,int y,Brush brush,string value)
    {
        using(var outline=new SolidBrush(Color.FromArgb(196,2,3,7)))
            for(int dy=-1;dy<2;dy++) for(int dx=-1;dx<2;dx++)
                g.DrawString(value,font,outline,x+dx,y+dy);
        g.DrawString(value,font,brush,x,y);
    }
    static Bitmap Texture(int palette,int frame,int opacity,int fontSize)
    {
        const int w=430,h=608;
        var image=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        var bg=new byte[4*w*h];
        for(int y=0;y<h;y++) for(int x=0;x<w;x++)
        {
            int u=x+frame*3,v=y+frame;
            int f=Math.Abs((u*2+v*3)%110-55)+Math.Abs((u+3*v)%68-34)/2;
            if((u+2*v)%103<2)f+=20;
            int k=(y*w+x)*4;
            int r=palette==0?42+f:palette==1?60+f:107+f;
            bg[k+2]=(byte)r;
            bg[k+1]=(byte)(r+(palette==0?5:palette==1?12:22));
            bg[k]=(byte)Math.Min(255,r+(palette==0?12:palette==1?41:61));
        }
        var data=image.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.WriteOnly,image.PixelFormat);
        try { System.Runtime.InteropServices.Marshal.Copy(bg,0,data.Scan0,bg.Length); }
        finally { image.UnlockBits(data); }
        using(var g=Graphics.FromImage(image))
        using(var font=new Font("Arial",fontSize,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Color.FromArgb(opacity,170,170,225)))
        {
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            int shift=frame%3-1;
            for(int i=1;i<31;i++)
            {
                int n=Array.IndexOf(Position,i);
                if(n>=0) Stroke(g,font,6+shift,19*i+shift,ink,PartyRows[n]);
                else if(i%3==0) Stroke(g,font,6,19*i,Brushes.White,"Giant Golem received 1426 damage");
                else if(i%3==1) Stroke(g,font,6,19*i,Brushes.Red,"100 SP Used");
                else Stroke(g,font,6,19*i,Brushes.Gold,"You earned 14177 XP");
            }
            Stroke(g,font,6,-9,ink,"UnitD got Iron Bow");
            Stroke(g,font,6,h-9,ink,"UnitE got Iron Bow");
        }
        return image;
    }

    static void VerifyPartyTextures()
    {
        // Gray, blue and frosted surfaces move independently of the outlined lettering.
        for(int palette=0;palette<3;palette++)
        {
            var channel=new Optics.StreamReader(false,true);
            var reader=new PartyReader("UnitA,UnitB,UnitC");
            reader.Feed(new string[0],new int[0],0);
            for(int frame=0;frame<3;frame++)
            using(var image=Texture(palette,frame,166,15))
            {
                string[] rows=Optics.ReadDropsAsync(image,channel).GetAwaiter().GetResult();
                if(rows.Length!=PartyRows.Length || rows.Length!=channel.RowY.Length)
                    throw new Exception("Expected six complete rows and no clipped fragments.");
                for(int i=0;i<rows.Length;i++)
                    if(Math.Abs(channel.RowY[i]-(19*Position[i]+9+frame-1))>3)
                        throw new Exception("Party coordinates were lost during compaction.");
                reader.Feed(rows,channel.RowY,100*(frame+1));
            }
            var result=reader.Collect(3000,true);
            if(result.FindAll(d=>d.Player=="UnitB" && d.Item=="Wrist Cutter").Count!=1 ||
                result.Exists(d=>!d.Review || d.Qty!=0 || d.Item=="Iron Bow"))
                throw new Exception("Jitter duplicated, changed or auto-counted a party drop.");
            if(palette==0 && channel.Reads!=1)
                throw new Exception("Translated text should reuse the original OCR pass.");
        }
        Console.WriteLine("Party OCR: gray, blue and frosted textures, jitter and cut edges passed.");
    }

    // Synthetic fixtures only. Nothing in this test reads a screen or opens a window.
    static int Main()
    {
        try
        {
            using (var image = new Bitmap(640, 104))
            using (var brush = new SolidBrush(Color.FromArgb(244, 167, 41)))
            using (var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                using (var g = Graphics.FromImage(image)) g.Clear(Color.FromArgb(14, 21, 28));
                if (Optics.RecognizeAsync(image).GetAwaiter().GetResult().Length != 0)
                    throw new Exception("Blank image should produce zero lines.");
                using (var g = Graphics.FromImage(image))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString("Nova has obtained Magic Stone x2", font, brush, 8, 8);
                    g.DrawString("Echo has obtained Blue Box x5", font, Brushes.LightGreen, 8, 38);
                    g.DrawString("Vega picked up Red Crystal x3", font, Brushes.LightSkyBlue, 8, 68);
                }
                var timer = Stopwatch.StartNew();
                string[] rows = Optics.RecognizeAsync(image).GetAwaiter().GetResult();
                Console.WriteLine("OCR elapsed: {0} ms", timer.ElapsedMilliseconds);
                foreach (string row in rows) Console.WriteLine(row);
                if (rows.Length != 3 || !rows[0].Contains("Nova") || !rows[0].Contains("Magic Stone")
                    || !rows[1].Contains("Echo") || !rows[1].Contains("Blue Box")
                    || !rows[2].Contains("Vega") || !rows[2].Contains("Red Crystal"))
                    throw new Exception("OCR did not recover all players and items in order.");
                var reader=new Reader("");
                reader.Feed(new[]{rows[0]});
                var append=reader.Feed(rows);
                if(append.Count!=2 || append[0].Review || append[1].Review || append[0].Qty!=5 || append[1].Qty!=3 || reader.Feed(rows).Count!=0)
                    throw new Exception("OCR, parser and scrolling disagree.");
                Console.WriteLine("OCR to ledger: 2 new items, 8 units, no duplicate.");
            }
            using (var image = new Bitmap(610, 240))
            using (var small = new Font("Arial", 14, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                using (var g = Graphics.FromImage(image))
                {
                    g.Clear(Color.FromArgb(15, 24, 32));
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString("Luna has obtained Silver Rod x7", small, Brushes.DarkOrange, 12, 190);
                }
                string[] one = Optics.RecognizeAsync(image).GetAwaiter().GetResult();
                Console.WriteLine("Sparse: {0}", string.Join(" | ", one));
                if (one.Length != 1 || !one[0].Contains("Luna") || !one[0].Contains("Silver Rod"))
                    throw new Exception("Sparse drop row not recognized.");
            }
            using (var image=new Bitmap(430,743))
            using (var g=Graphics.FromImage(image))
            using (var font=new Font("Arial",15,FontStyle.Regular,GraphicsUnit.Pixel))
            using (var lilac=new SolidBrush(Color.FromArgb(155,155,255)))
            {
                var channel=new Optics.StreamReader(false,true);
                g.Clear(Color.FromArgb(89,97,102));
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Action<int,string,Brush> line=(n,text,ink)=>{
                    for(int dy=-1;dy<2;dy++) for(int dx=-1;dx<2;dx++)
                        g.DrawString(text,font,Brushes.Black,5+dx,19*n+dy);
                    g.DrawString(text,font,ink,5,19*n);
                };
                for(int n=0;n<36;n++)
                    line(n,n%2==0?"Giant Golem received 1284 damage":"100 SP Used",n%2==0?Brushes.White:Brushes.Red);
                var reader=new Reader("{player} got {item}");
                reader.Feed(Optics.ReadDropsAsync(image,channel).GetAwaiter().GetResult());
                line(36,"Picked up 1056 Coins.",lilac);
                line(37,"Picked up Potion of Soul",lilac);
                line(38,"Nova got Potion of Soul",lilac);
                var items=Optics.ReadDropsAsync(image,channel).GetAwaiter().GetResult();
                Console.WriteLine("Party: "+String.Join(" | ",items));
                var parsed=reader.Feed(items);
                if(channel.RowY.Length!=3 || Math.Abs(channel.RowY[2]-731)>6 ||
                   parsed.Count!=1 || parsed[0].Player!="Nova" || parsed[0].Item!="Potion of Soul" ||
                   !parsed[0].Review || parsed[0].Qty!=0 || reader.Feed(items).Count!=0)
                    throw new Exception("Party pickup was missed, guessed or counted more than once.");
            }
            VerifyPartyTextures();
            foreach (var number in new [] { "29", "17", "11", "9", "0", "150 / 5000" })
            {
                bool wear = number.Contains("/");
                using (var image=new Bitmap(wear?150:43,32))
                using (var g=Graphics.FromImage(image))
                using (var font=new Font("Arial",18,FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    g.Clear(Color.FromArgb(14,16,28));
                    g.DrawString(number,font,Brushes.Gold,3,4);
                    var lines=Optics.RecognizeAsync(image,true).GetAwaiter().GetResult();
                    int max;
                    Console.WriteLine("Counter OCR: {0}",string.Join(" | ",lines));
                    if (RepairMeter.Parse(lines,wear,out max)!=(wear?150:Int32.Parse(number)) ||
                        (wear && max!=5000)) throw new Exception("Counter recognition");
                }
            }
            try
            {
                using (var image = new Bitmap(30, 10))
                    Optics.RecognizeAsync(image).GetAwaiter().GetResult();
            }
            catch (ArgumentException) { Console.WriteLine("OCR tests passed."); return 0; }
            throw new Exception("Too-small image should be rejected.");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
