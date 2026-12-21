using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Haftalık / aylık tahsilat ve bekleyen aidat raporu.
//
// Hesap kuralları:
//  - Tahsilat = ödendi işaretlenmiş aidatların tutarı; ödeme tarihine (paid_at) göre haftaya / aya yazılır (kasa esası).
//  - Bekleyen = ödenmemiş aidatlar; dönemine (period) göre gruplanır. Tahsilata asla eklenmez.
//    Örnek: aynı ay 1.000 TL ödenmiş + 1.000 TL bekleyen → tahsilat 1.000 TL, bekleyen 1.000 TL.
//  - Hafta pazartesi 00.00 – pazar 23.59 (Europe/Istanbul).
//
// Performans kararı: Toplamlar API belleğinde LINQ ile değil, veritabanında SUM/COUNT ile hesaplanır.
// Kayıt sayısı büyüse de API'ye yalnızca birkaç sayı taşınır; tüm rapor 4 sorguda hazırlanır.
public class ReportService(IStudioRepository repository, StudioClock clock)
{
    private const int TrendMonths = 6;

    public FinanceReportDto GetFinanceReport(DateOnly? date)
    {
        var day = date ?? clock.Today;
        var weekStart = StudioClock.StartOfWeek(day);
        var monthStart = new DateOnly(day.Year, day.Month, 1);
        var nextMonth = monthStart.AddMonths(1);
        var period = ToPeriod(monthStart);

        // 1) Hafta, ay ve toplam bekleyen: tek sorgu
        var totals = repository.GetFinanceTotals(
            clock.StartOfDayUtc(weekStart), clock.StartOfDayUtc(weekStart.AddDays(7)),
            clock.StartOfDayUtc(monthStart), clock.StartOfDayUtc(nextMonth), period);

        // 2-3) Son 6 ayın tahsilat / bekleyen dağılımı: iki GROUP BY sorgusu
        var trendStart = monthStart.AddMonths(-(TrendMonths - 1));
        var collected = repository.GetCollectedByMonth(clock.StartOfDayUtc(trendStart), clock.StartOfDayUtc(nextMonth));
        var pending = repository.GetPendingByPeriod(ToPeriod(trendStart), period);
        var trend = Enumerable.Range(0, TrendMonths)
            .Select(i => ToPeriod(trendStart.AddMonths(i)))
            .Select(p => new MonthlyFinanceDto(p, collected.GetValueOrDefault(p), pending.GetValueOrDefault(p)))
            .ToArray();

        // 4) Eğitmen başına bu ayki oturum sayısı ve tahmini ücret (oturum = 1 saat kabulü)
        var workload = repository.GetTrainerWorkload(monthStart, nextMonth)
            .Select(w => new TrainerWorkloadDto(w.TrainerId, w.Name, w.SessionCount, w.HourlyFee, w.SessionCount * w.HourlyFee))
            .ToArray();

        return new FinanceReportDto(
            day, "TRY",
            new WeekTotalsDto(weekStart, weekStart.AddDays(6), totals.WeekCollected, totals.WeekCollectedCount),
            new MonthTotalsDto(period, monthStart, nextMonth.AddDays(-1), totals.MonthCollected, totals.MonthCollectedCount,
                totals.MonthPending, totals.MonthPendingCount),
            new AmountCountDto(totals.OutstandingPending, totals.OutstandingCount),
            trend, workload);
    }

    private static string ToPeriod(DateOnly date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
