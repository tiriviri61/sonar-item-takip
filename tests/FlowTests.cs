using System;
using System.Drawing;
using System.Drawing.Text;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using Sonar;

// Synthetic 20 seconds, 20 lines/s, 10 on screen, 5 samples/s.
// Replay is accelerated. No game, display, screenshots, network or real journal.
internal static class FlowTests
{
    const int Visible = 10, Total = 400;
    static readonly string[] Players = {"Nova", "Echo", "Vega", "Luna"};
    static string Entry(int i)
    {
        if (i < 0) return "Attack hits for " + (9100+i) + " damage";
        int n = 1100+i;
        switch (i%10)
        {
            case 0: return "Attack hits for " + n + " damage";
            case 1: return "Nova received " + n + " damage";
            case 2: return "You gained " + n + " EXP";
            case 3: return "Recovered " + n + " HP";
            case 4: return "Used " + n + " MP";
            case 5: return "Enemy took " + n + " damage";
            case 6: return Players[(i/10)%Players.Length] + " has obtained Silver Rod x2";
            case 7: return "Enemy attack failed " + n;
            case 8: return "Luna received " + n + " damage x2";
            default: return "Party bonus " + n + " EXP";
        }
    }
    static string[] Scan(Optics.StreamReader stream, int end)
    {
        using (var bmp = new Bitmap(495, Visible*22+8))
        using (var font = new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(14,21,28));
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                int row = 0;
                foreach (var s in Enumerable.Range(end-Visible,Visible).Select(Entry))
                {
                    var brush = s.Contains("has obtained") ? Brushes.Orange :
                        s.Contains("EXP") ? Brushes.LightSkyBlue : Brushes.IndianRed;
                    g.DrawString(s,font,brush,5,row*22+2);
                    row++;
                }
            }
            return Optics.ReadDropsAsync(bmp,stream).GetAwaiter().GetResult();
        }
    }

    static void Verify(string name, Reader reader, Dictionary<int,string[]> frames)
    {
        int correct = 0, review = 0, missed = 0, errors = 0;
        for (int end=0; end<=Total; end+=4)
        {
            var expected = new List<string>();
            for (int i=end-4; i<end; i++)
                if (i>=0 && i%10==6) expected.Add(Players[(i/10)%Players.Length]);
            foreach (var d in reader.Feed(frames[end]))
            {
                if (d.Review) review++;
                else if (d.Item=="Silver Rod" && d.Qty==2 && expected.Remove(d.Player)) correct++;
                else errors++;
            }
            missed += expected.Count;
        }
        Console.WriteLine("{0}: correct={1}, missed={2}, review={3}, false/duplicate={4}", name, correct, missed, review, errors);
        if (correct!=40 || review!=0 || errors!=0 || missed!=0) throw new Exception("Unexpected flow result");
    }
    static int Main()
    {
        try
        {
            var stream = new Optics.StreamReader();
            var frames = new Dictionary<int,string[]>();
            var times = new List<double>();
            for (int end=0; end<=Total; end+=4)
            {
                var timer = Stopwatch.StartNew();
                frames[end] = Scan(stream,end);
                times.Add(timer.Elapsed.TotalMilliseconds);
            }
            Console.WriteLine("Generated 101 frames. Render + OCR (ms) avg {0:F1}, p95 {1:F1}, max {2:F1}",
                times.Average(), times.OrderBy(v=>v).ElementAt(95), times.Max());
            for (int i=0; i<20; i++)
                if (!Object.ReferenceEquals(frames[Total],Scan(stream,Total))) throw new Exception("No cache hit");
            if (stream.Reads != 101) throw new Exception("Expected exactly one recognition per changed frame");
            Console.WriteLine("Skipped all 20 repeated frames.");
            Verify("Automatic",new Reader(""),frames);
            Verify("Roster and template",new Reader("{player} has obtained {item} x{qty}", String.Join(",",Players)),frames);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
