namespace StudioManagement.Models;

// (EKLENDİ) Rapor sorgularının repository'den servise taşıdığı toplu (aggregate) sonuçlar.
// Kayıtların tamamı belleğe alınmaz; toplamları veritabanı hesaplar, servise yalnızca sayılar gelir.
public record FinanceTotals(
    decimal WeekCollected, int WeekCollectedCount,
    decimal MonthCollected, int MonthCollectedCount,
    decimal MonthPending, int MonthPendingCount,
    decimal OutstandingPending, int OutstandingCount);

public record TrainerWorkload(int TrainerId, string Name, decimal HourlyFee, int SessionCount);
