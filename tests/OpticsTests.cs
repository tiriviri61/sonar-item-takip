using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using Sonar;

internal static class OpticsTests
{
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
