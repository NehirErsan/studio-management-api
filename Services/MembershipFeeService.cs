using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Varsayılan aylık aidatı ve her aya ait gerçek ödeme kaydını ayrı yönetir.
// (EKLENDİ) Tüm aidatları listeleme, aidat ekleme, ödendi/bekliyor durumu değiştirme, hatalı kaydı silme.
// (EKLENDİ) Gecikti durumu: ödenmemiş ve Stüdyo Ayarları'ndaki son ödeme günü geçmiş aidat. Ödeme yöntemi: nakit/kart/havale.
public class MembershipFeeService(IStudioRepository repository, MemberService members, SettingsService settings, StudioClock clock)
{
    public MonthlyFeeDto GetMonthlyFee(int id) => new(id, members.GetRequiredMember(id).MonthlyFee, "TRY");

    // Aylık aidat tutarını değiştirir; örneğin Aralık ayına ait bir ödeme kaydı oluşturmaz.
    public MonthlyFeeDto UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        members.GetRequiredMember(id);
        repository.UpdateMonthlyFee(id, InputRules.Money(request.MonthlyFee, "Aylık aidat"));
        return GetMonthlyFee(id);
    }

    public MembershipDueDto GetDue(int id, string period)
    {
        var member = members.GetRequiredMember(id);
        InputRules.Period(period);
        var due = repository.GetDue(id, period);
        // Kayıt yoksa sadece önerilen tutar gösterilir; ödeme yapılmış sayılmaz.
        return new MembershipDueDto(id, period, due?.Amount ?? member.MonthlyFee,
            due?.IsPaid ?? false, due is not null, "TRY", due?.PaidAt);
    }

    public MembershipDueDto UpdateDue(int id, string period, MembershipDueRequest request)
    {
        members.GetRequiredMember(id);
        InputRules.Period(period);
        var amount = InputRules.Money(request.Amount, "Dönem tutarı");
        if (request.IsPaid is null) throw new ValidationException("isPaid alanı zorunludur.");
        var existing = repository.GetDue(id, period);
        repository.SaveDue(WithPaymentDate(new MembershipDue(id, period, amount, request.IsPaid.Value), existing));
        return GetDue(id, period);
    }

    // ---------------- Aidat takibi (EKLENDİ) ----------------
    // status: "paid" (ödendi), "pending" (bekliyor) veya boş (tümü)
    public IReadOnlyList<DueListItemDto> GetDues(string? period, string? status, int? memberId)
    {
        if (!string.IsNullOrWhiteSpace(period)) InputRules.Period(period);
        var filter = status?.ToLowerInvariant();
        bool? isPaid = filter switch
        {
            null or "" or "all" => null,
            "paid" => true,
            "pending" or "overdue" => false,   // EKLENDİ: overdue = gecikti
            _ => throw new ValidationException("status yalnızca 'paid', 'pending', 'overdue' veya 'all' olabilir.")
        };
        // Üye adları tek sorguyla sözlüğe alınır; her aidat için ayrı üye sorgusu yapılmaz.
        var names = repository.GetMembers().ToDictionary(x => x.Id, x => x.Name);
        var dueDay = settings.Get().DueDay;
        var items = repository.GetDues(string.IsNullOrWhiteSpace(period) ? null : period, isPaid, memberId)
            .Select(d => ToItem(d, names.GetValueOrDefault(d.MemberId, $"Üye #{d.MemberId}"), dueDay));
        return (filter == "overdue" ? items.Where(x => x.Status == "overdue") : items).ToArray();
    }

    public DueListItemDto CreateDue(CreateDueRequest request)
    {
        var member = repository.GetMember(request.MemberId) ?? throw new ValidationException("Seçilen üye mevcut değil.");
        var period = InputRules.Period(request.Period);
        var amount = InputRules.Money(request.Amount, "Tutar");
        if (amount == 0) throw new ValidationException("Tutar 0'dan büyük olmalıdır.");
        // Aynı üyeye aynı dönem için ikinci aidat açılmaz; mevcut kaydın durumu güncellenmelidir.
        if (repository.GetDue(member.Id, period) is not null)
            throw new ConflictException($"{member.Name} için {period} dönemine ait aidat kaydı zaten var. Yeni kayıt yerine mevcut kaydın durumunu güncelleyin.");
        var due = WithPaymentDate(new MembershipDue(member.Id, period, amount, request.IsPaid,
            PaymentMethod: request.IsPaid ? Method(request.PaymentMethod) : null), null);
        repository.SaveDue(due);
        return ToItem(due, member.Name, settings.Get().DueDay);
    }

    public DueListItemDto UpdateDueStatus(int memberId, string period, DueStatusRequest request)
    {
        var member = members.GetRequiredMember(memberId);
        InputRules.Period(period);
        if (request.IsPaid is null) throw new ValidationException("isPaid alanı zorunludur.");
        var existing = repository.GetDue(memberId, period) ?? throw new KeyNotFoundException("Bu döneme ait aidat kaydı bulunamadı.");
        var updated = WithPaymentDate(existing with
        {
            IsPaid = request.IsPaid.Value,
            PaymentMethod = request.IsPaid.Value ? Method(request.PaymentMethod) ?? existing.PaymentMethod : null
        }, existing);
        repository.SaveDue(updated);
        return ToItem(updated, member.Name, settings.Get().DueDay);
    }

    // Hatalı aidat kaydını siler. Üye ve diğer dönemlerin kayıtları etkilenmez.
    public void DeleteDue(int memberId, string period)
    {
        members.GetRequiredMember(memberId);
        InputRules.Period(period);
        if (!repository.DeleteDue(memberId, period)) throw new KeyNotFoundException("Bu döneme ait aidat kaydı bulunamadı.");
    }

    // İŞ KURALI: Ödeme tarihi (PaidAt) servis tarafından belirlenir.
    // Bekliyor → Ödendi: şimdiki zaman yazılır. Zaten ödenmişse ilk ödeme tarihi korunur. Bekliyor'a dönünce silinir.
    private MembershipDue WithPaymentDate(MembershipDue due, MembershipDue? existing) => due with
    {
        PaidAt = !due.IsPaid ? null : existing is { IsPaid: true, PaidAt: not null } ? existing.PaidAt : clock.UtcNow
    };

    // (EKLENDİ) Liste satırı: durum (ödendi / bekliyor / gecikti) ve son ödeme günü burada hesaplanır.
    private DueListItemDto ToItem(MembershipDue d, string name, int dueDay)
    {
        var dueDate = NotificationService.DueDate(d.Period, dueDay);
        var status = d.IsPaid ? "paid" : clock.Today > dueDate ? "overdue" : "pending";
        return new DueListItemDto(d.MemberId, name, d.Period, d.Amount, d.IsPaid, d.PaidAt, "TRY", status, d.PaymentMethod, dueDate);
    }

    private static string? Method(string? value)
    {
        var method = value?.Trim().ToLowerInvariant();
        return method switch
        {
            null or "" => null,
            "nakit" or "kart" or "havale" => method,
            _ => throw new ValidationException("Ödeme yöntemi nakit, kart veya havale olmalıdır.")
        };
    }
}
