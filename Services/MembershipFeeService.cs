using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Varsayılan aylık aidatı ve her aya ait gerçek ödeme kaydını ayrı yönetir.
// (EKLENDİ) Tüm aidatları listeleme, aidat ekleme, ödendi/bekliyor durumu değiştirme, hatalı kaydı silme.
public class MembershipFeeService(IStudioRepository repository, MemberService members, StudioClock clock)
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
        bool? isPaid = status?.ToLowerInvariant() switch
        {
            null or "" or "all" => null,
            "paid" => true,
            "pending" => false,
            _ => throw new ValidationException("status yalnızca 'paid', 'pending' veya 'all' olabilir.")
        };
        // Üye adları tek sorguyla sözlüğe alınır; her aidat için ayrı üye sorgusu yapılmaz.
        var names = repository.GetMembers().ToDictionary(x => x.Id, x => x.Name);
        return repository.GetDues(string.IsNullOrWhiteSpace(period) ? null : period, isPaid, memberId)
            .Select(d => new DueListItemDto(d.MemberId, names.GetValueOrDefault(d.MemberId, $"Üye #{d.MemberId}"),
                d.Period, d.Amount, d.IsPaid, d.PaidAt, "TRY"))
            .ToArray();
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
        var due = WithPaymentDate(new MembershipDue(member.Id, period, amount, request.IsPaid), null);
        repository.SaveDue(due);
        return new DueListItemDto(member.Id, member.Name, period, amount, due.IsPaid, due.PaidAt, "TRY");
    }

    public DueListItemDto UpdateDueStatus(int memberId, string period, DueStatusRequest request)
    {
        var member = members.GetRequiredMember(memberId);
        InputRules.Period(period);
        if (request.IsPaid is null) throw new ValidationException("isPaid alanı zorunludur.");
        var existing = repository.GetDue(memberId, period) ?? throw new KeyNotFoundException("Bu döneme ait aidat kaydı bulunamadı.");
        var updated = WithPaymentDate(existing with { IsPaid = request.IsPaid.Value }, existing);
        repository.SaveDue(updated);
        return new DueListItemDto(member.Id, member.Name, period, updated.Amount, updated.IsPaid, updated.PaidAt, "TRY");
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
}
