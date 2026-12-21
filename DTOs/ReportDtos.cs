namespace StudioManagement.DTOs;

// (EKLENDİ) Raporlar ekranının yanıtı. Tahsilat (ödenmiş) ve bekleyen (ödenmemiş) tutarlar ayrı alanlardır.
public record FinanceReportDto(
    DateOnly ReferenceDate,
    string Currency,
    WeekTotalsDto Week,
    MonthTotalsDto Month,
    AmountCountDto Outstanding,
    IReadOnlyList<MonthlyFinanceDto> Trend,
    IReadOnlyList<TrainerWorkloadDto> TrainerWorkload);

public record WeekTotalsDto(DateOnly Start, DateOnly End, decimal Collected, int CollectedCount);

public record MonthTotalsDto(
    string Period, DateOnly Start, DateOnly End,
    decimal Collected, int CollectedCount,
    decimal Pending, int PendingCount);

public record AmountCountDto(decimal Amount, int Count);

public record MonthlyFinanceDto(string Period, decimal Collected, decimal Pending);

public record TrainerWorkloadDto(int TrainerId, string Trainer, int SessionCount, decimal HourlyFee, decimal EstimatedPayout);
