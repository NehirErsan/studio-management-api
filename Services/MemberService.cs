using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

public class MemberService(IStudioRepository repository)
{
    public IReadOnlyList<MemberDto> GetMembers() => repository.GetMembers().Select(ToDto).ToArray();
    public MemberDto GetById(int id) => ToDto(FindMember(id));
    public MemberDto Create(MemberRequest request) => ToDto(repository.AddMember(ValidateName(request.Name)));

    public MemberDto Update(int id, MemberRequest request)
    {
        FindMember(id);
        repository.UpdateMemberName(id, ValidateName(request.Name));
        return GetById(id);
    }

    public MemberLessonsDto GetLessons(int id)
    {
        FindMember(id);
        var ids = repository.GetEnrollments(id).Select(x => x.LessonTypeId).ToHashSet();
        var lessons = repository.GetLessonTypes().Where(x => ids.Contains(x.Id))
            .Select(x => new LookupDto(x.Id, x.Name)).ToArray();
        return new MemberLessonsDto(id, lessons);
    }

    public MemberLessonsDto UpdateLessons(int id, MemberLessonsRequest request)
    {
        FindMember(id);
        var ids = request.LessonTypeIds ?? throw new ValidationException("lessonTypeIds dizisi zorunludur.");
        if (ids.Distinct().Count() != ids.Length)
            throw new ValidationException("Aynı ders türü birden fazla kez seçilemez.");
        var validIds = repository.GetLessonTypes().Select(x => x.Id).ToHashSet();
        if (ids.Any(x => !validIds.Contains(x))) throw new ValidationException("Seçilen ders türlerinden biri mevcut değil.");
        repository.ReplaceEnrollments(id, ids);
        return GetLessons(id);
    }

    public MonthlyFeeDto GetMonthlyFee(int id) => new(id, FindMember(id).MonthlyFee, "TRY");

    public MonthlyFeeDto UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        FindMember(id);
        repository.UpdateMonthlyFee(id, InputRules.Money(request.MonthlyFee, "Aylık aidat"));
        return GetMonthlyFee(id);
    }

    public MembershipDueDto GetDue(int id, string period)
    {
        var member = FindMember(id);
        ValidatePeriod(period);
        var due = repository.GetDue(id, period);
        // Kayıt yoksa sadece önerilen tutar gösterilir; ödeme yapılmış sayılmaz.
        return new MembershipDueDto(id, period, due?.Amount ?? member.MonthlyFee,
            due?.IsPaid ?? false, due is not null, "TRY");
    }

    public MembershipDueDto UpdateDue(int id, string period, MembershipDueRequest request)
    {
        FindMember(id);
        ValidatePeriod(period);
        var amount = InputRules.Money(request.Amount, "Dönem tutarı");
        if (request.IsPaid is null) throw new ValidationException("isPaid alanı zorunludur.");
        repository.SaveDue(new MembershipDue(id, period, amount, request.IsPaid.Value));
        return GetDue(id, period);
    }

    private Member FindMember(int id) => repository.GetMember(id) ?? throw new KeyNotFoundException("Üye bulunamadı.");
    private static MemberDto ToDto(Member member) => new(member.Id, member.Name);

    private static string ValidateName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length < 2 || trimmed.Length > 100)
            throw new ValidationException("Üye adı boş olamaz; 2-100 karakter olmalıdır.");
        return trimmed;
    }

    private static void ValidatePeriod(string period)
    {
        if (period.Length != 7 || !DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ValidationException("Dönem yyyy-MM biçiminde olmalıdır; örnek: 2026-12.");
    }
}
