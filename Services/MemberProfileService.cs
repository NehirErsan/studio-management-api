using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Ders/salon/eğitmen adlarını tek seferde sözlüğe alır; listelerde her satır için ayrı sorgu atılmaz.
public record StudioNames(IReadOnlyDictionary<int, string> Lessons, IReadOnlyDictionary<int, string> Rooms, IReadOnlyDictionary<int, string> Trainers)
{
    public static StudioNames Load(IStudioRepository studio) => new(
        studio.GetLessonTypes().ToDictionary(x => x.Id, x => x.Name),
        studio.GetRooms().ToDictionary(x => x.Id, x => x.Name),
        studio.GetTrainers().ToDictionary(x => x.Id, x => x.Name));

    public BookingDto Booking(BookingRecord b, string status) => new(b.SessionId, b.Date, b.Time.ToString("HH.mm", CultureInfo.InvariantCulture),
        Lessons.GetValueOrDefault(b.LessonTypeId, "Ders"), Rooms.GetValueOrDefault(b.RoomId, "Salon"), Trainers.GetValueOrDefault(b.TrainerId, "Eğitmen"), status);
}

// (EKLENDİ) Yönetici için üye profili: iletişim, aktif/pasif, üyelik tarihleri, ders hakkı, giriş şifresi,
// ders geçmişi ve ödeme geçmişi. Üye adı ve aidat tutarı mevcut members tablosunda kalır.
public class MemberProfileService(IStudioRepository studio, IPlatformRepository platform, MembershipFeeService fees, StudioClock clock)
{
    public IReadOnlyList<MemberProfileDto> GetProfiles()
    {
        var profiles = platform.GetProfiles().ToDictionary(p => p.MemberId);
        return studio.GetMembers().Select(m => ToDto(m, profiles.GetValueOrDefault(m.Id)
            ?? new MemberProfile(m.Id, null, null, true, null, null, null, null, null))).ToArray();
    }

    public MemberProfileDto GetProfile(int id) => ToDto(RequiredMember(id), platform.GetProfile(id));

    public MemberDetailDto GetDetail(int id)
    {
        var member = RequiredMember(id);
        var names = StudioNames.Load(studio);
        var now = clock.ToLocal(clock.UtcNow);
        var bookings = platform.GetMemberBookings(id);
        var upcoming = bookings.Where(b => b.Date.ToDateTime(b.Time) > now).Select(b => names.Booking(b, "yaklasan")).ToArray();
        var history = bookings.Where(b => b.Date.ToDateTime(b.Time) <= now).Reverse()
            .Select(b => names.Booking(b, b.Attended == false ? "gelmedi" : "katildi")).ToArray();
        var activity = platform.GetMemberActivity(now, clock.UtcNow.AddDays(-3650)).FirstOrDefault(a => a.MemberId == id);
        var lessons = studio.GetEnrollments(id).Select(e => names.Lessons.GetValueOrDefault(e.LessonTypeId, "")).Where(x => x != "").ToArray();
        return new MemberDetailDto(ToDto(member, platform.GetProfile(id)), history.Count(h => h.Status == "katildi"),
            activity?.CancellationsSince ?? 0, lessons, upcoming, history, fees.GetDues(null, null, id));
    }

    public MemberProfileDto Create(MemberProfileRequest request)
    {
        var (profile, password) = Validate(0, request, requirePassword: true);
        var member = studio.AddMember(InputRules.Name(request.Name, "Üye adı"));
        platform.SaveProfile(profile with { MemberId = member.Id });
        platform.SetMemberPassword(member.Id, Passwords.Hash(password!));
        return GetProfile(member.Id);
    }

    public MemberProfileDto Update(int id, MemberProfileRequest request)
    {
        RequiredMember(id);
        var (profile, password) = Validate(id, request, requirePassword: false);
        studio.UpdateMemberName(id, InputRules.Name(request.Name, "Üye adı"));
        platform.SaveProfile(profile);
        if (password is not null) platform.SetMemberPassword(id, Passwords.Hash(password));
        return GetProfile(id);
    }

    public MemberProfileDto SetActive(int id, SetActiveRequest request)
    {
        RequiredMember(id);
        if (request.IsActive is null) throw new ValidationException("isActive alanı zorunludur.");
        platform.SaveProfile(platform.GetProfile(id) with { IsActive = request.IsActive.Value });
        return GetProfile(id);
    }

    public MessageDto SetPassword(int id, SetPasswordRequest request)
    {
        RequiredMember(id);
        platform.SetMemberPassword(id, Passwords.Hash(InputRules.Password(request.Password, 6)));
        return new MessageDto("Üyenin giriş şifresi güncellendi.");
    }

    private (MemberProfile Profile, string? Password) Validate(int id, MemberProfileRequest request, bool requirePassword)
    {
        InputRules.Name(request.Name, "Üye adı");
        if (request.MembershipStart is { } start && request.MembershipEnd is { } end && end < start)
            throw new ValidationException("Üyelik bitiş tarihi başlangıç tarihinden önce olamaz.");
        if (request.LessonCredits is < 0 or > 1000) throw new ValidationException("Ders hakkı 0-1000 arasında olmalıdır.");
        string? password = null;
        if (requirePassword || !string.IsNullOrEmpty(request.Password))
            password = InputRules.Password(request.Password, 6, "Giriş şifresi");
        var existing = platform.GetProfile(id);
        return (existing with
        {
            Email = InputRules.Email(request.Email), Phone = InputRules.Phone(request.Phone), IsActive = request.IsActive,
            MembershipStart = request.MembershipStart, MembershipEnd = request.MembershipEnd, LessonCredits = request.LessonCredits
        }, password);
    }

    private Member RequiredMember(int id) => studio.GetMember(id) ?? throw new KeyNotFoundException("Üye bulunamadı.");

    public MemberProfileDto ToDto(Member member, MemberProfile profile)
    {
        var today = clock.Today;
        var status = !profile.IsActive ? "pasif"
            : profile.MembershipEnd is { } end && end < today ? "suresi-doldu"
            : profile.MembershipEnd is { } soon && soon.DayNumber - today.DayNumber <= 7 ? "bitiyor"
            : "aktif";
        return new MemberProfileDto(member.Id, member.Name, profile.Email, profile.Phone, profile.IsActive,
            profile.MembershipStart, profile.MembershipEnd, profile.LessonCredits, profile.PasswordHash is not null, status, member.MonthlyFee);
    }
}
