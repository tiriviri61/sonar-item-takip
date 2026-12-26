using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using RectI = System.Drawing.Rectangle;

namespace Sonar
{
    internal partial class Dashboard
    {
        RectI? meterArea;
        bool meterWear;
        RepairMeter meter;
        int lastObservation = -1;
        string meterStatus = "";

        void BreakMeter()
        {
            if (meter != null) meter.Reset();
            lastObservation = -1;
            if (live != null && live.Costs != null) live.Costs.Segment++;
            meterStatus = "";
        }

        void ChooseMeter()
        {
            if (active) { Pause(); warning = ""; Render(); }
            if (!area.HasValue || screenOwner == IntPtr.Zero)
            {
                hint = "Önce bu açılışta oyundaki drop alanını seç. İki alan aynı pencerede olmalı.";
                Render();
                return;
            }
            var pane = Stack();
            var w = Dialog("Tamir alanı", pane);
            pane.Children.Add(Wrap("Tek bir sayacı takip et. İki yöntem aynı tamiri iki kere saymasın diye yalnızca biri çalışır.",13));
            int mode = 0;
            var stock = Btn("Kalan Hammer adedi",delegate{ mode = 1; w.Close(); },"hammer","primary");
            var wear = Btn("Silah dayanıklılığı",delegate{ mode = 2; w.Close(); },"shield");
            stock.HorizontalAlignment = wear.HorizontalAlignment = HorizontalAlignment.Stretch;
            pane.Children.Add(Pad(stock,0,18));
            pane.Children.Add(Pad(Wrap("Yalnızca kalan sayıyı seç. Örneğin 30 → 29 değişimi bir kullanımdır.",13),0,6));
            pane.Children.Add(Pad(wear,0,16));
            pane.Children.Add(Pad(Wrap("Örneğin 150 / 5000 satırını seç. Düşükten doluya dönüş tahmini bir tamirdir. Manuel tamir de sayılabilir.",13),0,6));
            pane.Children.Add(Pad(Wrap("Seçimden sonra sayıyı göstermek için 3 saniyen var. Takip boyunca sayaç görünür kalmalı.",13,Gold),0,18));
            if (meterArea.HasValue)
                pane.Children.Add(Pad(Btn("Takibi kaldır",delegate{ mode = 3; w.Close(); },"close","ghost"),0,14));
            w.ShowDialog();
            if (mode == 0) return;
            if (mode == 3)
            {
                ClearMeter();
                hint = "Tamir sayacı kapalı. Önceki ölçümler korundu.";
                Render();
                return;
            }
            SelectMeter(mode == 2);
        }

        void ClearMeter()
        {
            BreakMeter();
            meterArea = null;
            meterCrop = null;
            meter = null;
        }

        async void SelectMeter(bool durability)
        {
            try
            {
                Hide();
                await Task.Delay(280);
                if (closing) return;
                var chosen = Optics.SelectRegion(durability ? "Mevcut / maksimum dayanıklılığı çevrele" : "Kalan Hammer sayısını çevrele");
                if (!chosen.HasValue) return;
                await Task.Delay(3000);
                if (closing) return;
                var a = chosen.Value;
                if (SourceFor(a) != screenOwner) throw new InvalidOperationException("İki alan da aynı oyun penceresinde ve görünür olmalı.");
                var lines = await Optics.ReadAsync(a,true);
                if (closing) return;
                int max;
                var value = RepairMeter.Parse(lines,durability,out max);
                if (SourceFor(a) != screenOwner || !value.HasValue)
                    throw new InvalidOperationException("Sayaç okunamadı. Tek sayıyı veya mevcut / maksimum satırını seç. Diğer yazıları dışarıda bırak.");
                Show(); Activate();
                var read = durability ? "Dayanıklılık   " + value + " / " + max : "Kalan Hammer   " + value;
                if (!Confirm("Sayaç önizlemesi",read + "\nBu değeri oyunla karşılaştır. Takip başladığında ilk kararlı okuma başlangıç kabul edilir.", "Alanı kullan")) return;
                if(windowMode)meterCrop=WindowCapture.Relative(WindowCapture.BoundsOf(screenOwner),a);
                meterWear = durability;
                meterArea = a;
                meter = new RepairMeter(durability);
                BreakMeter();
                hint = read + (windowMode?"   ·   Oyun penceresine bağlandı.":"   ·   Takip sırasında görünür bırak.");
            }
            catch (Exception ex) { if (!closing) { Show(); Activate(); Error(ex); } }
            finally { if (!closing) { Show(); Activate(); Render(); } }
        }

        async Task SampleMeter(int generation, IntPtr owner, System.Drawing.Bitmap image)
        {
            if (!meterArea.HasValue || meter == null) return;
            var a = meterArea.Value;
            string[] lines;
            try
            {
                if (windowMode) {
                    if (image==null) { MeterHidden(); return; }
                    lines = await Optics.RecognizeAsync(image,true);
                } else {
                    if (SourceFor(a) != owner) { MeterHidden(); return; }
                    lines = await Optics.ReadAsync(a,true);
                }
                if (generation != epoch || !active || closing) return;
                if (windowMode ? capture==null || !capture.Valid : SourceFor(a) != owner) { MeterHidden(); return; }
            }
            catch (Exception ex)
            {
                if (!(ex is InvalidOperationException || ex is ArgumentException)) throw;
                if (generation == epoch && active && !closing) MeterHidden();
                return;
            }
            int t = live.Seconds;
            int? previous = meter.Value;
            int qty = meter.Feed(lines,t);
            int max;
            if (!RepairMeter.Parse(lines,meterWear,out max).HasValue)
            {
                lastObservation = -1;
                meterStatus = "Sayaç okunamadı";
                return;
            }
            if (meter.Value.HasValue)
            {
                int elapsed = lastObservation >= 0 && t - lastObservation <= 4 ? t - lastObservation : 0;
                if (elapsed == 0 && lastObservation != t) live.Costs.Segment++;
                book.ObserveMeter(live,meterWear,elapsed,qty,previous.GetValueOrDefault(),meter.Value.Value);
                lastObservation = t;
            }
            meterStatus = meter.Warning != "" ? meter.Warning :
                (meterWear ? "Dayanıklılık " + meter.Value + "/" + meter.Maximum : "Kalan Hammer " + meter.Value) +
                "   ·   " + live.Costs.Repairs.Count + " kayıt";
        }

        void MeterHidden()
        {
            if (lastObservation >= 0 || meter.Value.HasValue) BreakMeter();
            meterStatus = "Tamir alanı görünmüyor";
        }
    }
}
