using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// (EKLENDİ) Pilates Hafıza Haritası: üyenin gerçek ders kayıtlarından kişisel yolculuk özeti.
// Katılım kuralı: saati geçmiş rezervasyon "katıldı" sayılır; yönetici "gelmedi" işaretlediyse sayılmaz.
// Rozetler ve kilometre taşları her istekte kayıtlardan hesaplanır, ayrıca saklanmaz (veri tutarsızlığı oluşmaz).
public class JourneyService(IStudioRepository studio, IPlatformRepository platform, StudioClock clock)
{
    private static readonly int[] Milestones = [1, 5, 10, 20, 25, 30, 40, 50, 75, 100, 150, 200, 300, 500];
    private static readonly CultureInfo Turkish = new("tr-TR");

    public JourneyDto GetJourney(int memberId)
    {
        var member = studio.GetMember(memberId) ?? throw new KeyNotFoundException("Üye bulunamadı.");
        var profile = platform.GetProfile(memberId);
        var now = clock.ToLocal(clock.UtcNow);
        var today = clock.Today;
        var bookings = platform.GetMemberBookings(memberId);
        var attendedBookings = bookings.Where(b => b.Date.ToDateTime(b.Time) <= now && b.Attended != false)
            .OrderBy(b => b.Date).ThenBy(b => b.Time).ToArray();
        var attended = attendedBookings.Select(b => b.Date).ToArray();
        var upcoming = bookings.Count(b => b.Date.ToDateTime(b.Time) > now);
        var total = attended.Length;

        var start = profile.MembershipStart ?? (attended.Length > 0 ? attended[0] : null as DateOnly?)
                    ?? (profile.CreatedAt is { } created ? DateOnly.FromDateTime(clock.ToLocal(created)) : today);
        if (start > today) start = today;
        var monthNumber = Math.Max(1, (today.Year - start.Year) * 12 + today.Month - start.Month + (today.Day >= start.Day ? 1 : 0));

        // Son 6 ayın katılım grafiği
        var monthly = Enumerable.Range(0, 6).Select(i => today.AddMonths(-5 + i)).Select(d =>
            new MonthlyCountDto(d.ToString("yyyy-MM", CultureInfo.InvariantCulture), attended.Count(a => a.Year == d.Year && a.Month == d.Month))).ToArray();

        // Hedefler: hedef ders sayısına ulaşılınca otomatik tamamlanmış sayılır
        var goals = platform.GetGoals(memberId).Select(g =>
        {
            DateOnly? autoDone = g.TargetLessons is { } target && total >= target ? attended[target - 1] : null;
            DateOnly? doneAt = g.CompletedAt is { } c ? DateOnly.FromDateTime(clock.ToLocal(c)) : autoDone;
            return new GoalDto(g.Id, g.Title, g.TargetLessons, g.TargetLessons is { } t ? Math.Min(total, t) : 0, doneAt is not null, doneAt);
        }).ToArray();

        DateOnly? Nth(int n) => total >= n ? attended[n - 1] : null;
        var regularAt = RegularSince(attended);
        var firstGoal = goals.Where(g => g.Completed).Select(g => g.CompletedAt).Min();
        var badges = new[]
        {
            new BadgeDto("ilk-ders", "İlk Ders", "Pilates yolculuğundaki ilk dersin", Nth(1) is not null, Nth(1)),
            new BadgeDto("10-ders", "10 Ders Tamamlandı", "On derse katıldın", Nth(10) is not null, Nth(10)),
            new BadgeDto("25-ders", "25 Ders Tamamlandı", "Yirmi beş ders, güçlü bir alışkanlık", Nth(25) is not null, Nth(25)),
            new BadgeDto("50-ders", "50 Ders Tamamlandı", "Elli ders: gerçek bir pilatesçi", Nth(50) is not null, Nth(50)),
            new BadgeDto("duzenli", "Düzenli Katılım", "Art arda 4 hafta, her hafta en az bir ders", regularAt is not null, regularAt),
            new BadgeDto("hedef", "Hedef Tamamlandı", "Kişisel hedeflerinden birini tamamladın", firstGoal is not null, firstGoal),
        };

        var next = Milestones.FirstOrDefault(m => m > total, total + 50);
        var previous = Milestones.LastOrDefault(m => m <= total, 0);
        var percent = next == previous ? 100 : (int)Math.Round(100.0 * (total - previous) / (next - previous));
        var trainers = studio.GetTrainers().ToDictionary(t => t.Id, t => t.Name);
        var notes = platform.GetNotes(memberId).Select(n => new NoteDto(n.Id, n.Note,
            n.TrainerId is { } id ? trainers.GetValueOrDefault(id) : null, n.CreatedAt)).ToArray();

        var highlights = new List<string> { $"Pilates yolculuğunda {monthNumber}. ayın!" };
        highlights.Add(total == 0 ? "İlk dersin seni bekliyor." : $"Bugüne kadar {total} derse katıldın.");
        var remaining = next - total;
        highlights.Add($"Bir sonraki hedefin {next} ders. {(remaining == 1 ? "Sadece 1 ders kaldı!" : $"{remaining} ders kaldı.")}");

        // (EKLENDİ) İlk katıldığı ders, ulaşılan kilometre taşları ve son 8 haftanın etkinlik grafiği
        var firstLesson = attendedBookings.Length > 0 ? StudioNames.Load(studio).Booking(attendedBookings[0], "katildi") : null;
        var reached = Milestones.Where(m => m <= total).Select(m => new MilestoneReachedDto(m, attended[m - 1])).ToArray();
        var thisWeek = StudioClock.StartOfWeek(today);
        var weekly = Enumerable.Range(0, 8).Select(i => thisWeek.AddDays(-7 * (7 - i)))
            .Select(w => new WeeklyCountDto(w, attended.Count(a => a >= w && a < w.AddDays(7)))).ToArray();
        var thisMonth = attended.Count(a => a.Year == today.Year && a.Month == today.Month);

        return new JourneyDto(memberId, member.Name, start, monthNumber, total, upcoming, monthly, badges, goals, notes,
            new MilestoneDto(next, remaining, Math.Clamp(percent, 0, 100), previous), highlights,
            firstLesson, reached, weekly, goals.Count(g => g.Completed), thisMonth);
    }

    public string Headline(int memberId)
    {
        var journey = GetJourney(memberId);
        return string.Join(" ", journey.Highlights);
    }

    public GoalDto AddGoal(int memberId, GoalRequest request)
    {
        if (studio.GetMember(memberId) is null) throw new KeyNotFoundException("Üye bulunamadı.");
        if (request.TargetLessons is < 1 or > 1000) throw new ValidationException("Hedef ders sayısı 1-1000 arasında olmalıdır.");
        var goal = platform.AddGoal(memberId, InputRules.Text(request.Title, "Hedef başlığı", 2, 120), request.TargetLessons);
        return GetJourney(memberId).Goals.First(g => g.Id == goal.Id);
    }

    public void SetGoalCompleted(int goalId, GoalStatusRequest request)
    {
        _ = platform.GetGoal(goalId) ?? throw new KeyNotFoundException("Hedef bulunamadı.");
        if (request.Completed is null) throw new ValidationException("completed alanı zorunludur.");
        platform.SetGoalCompleted(goalId, request.Completed.Value ? clock.UtcNow : null);
    }

    public void DeleteGoal(int goalId)
    {
        if (!platform.DeleteGoal(goalId)) throw new KeyNotFoundException("Hedef bulunamadı.");
    }

    public NoteDto AddNote(int memberId, NoteRequest request)
    {
        if (studio.GetMember(memberId) is null) throw new KeyNotFoundException("Üye bulunamadı.");
        if (request.TrainerId is { } trainerId && studio.GetTrainer(trainerId) is null) throw new ValidationException("Seçilen eğitmen mevcut değil.");
        var note = platform.AddNote(memberId, request.TrainerId, InputRules.Text(request.Note, "Not", 2, 1000));
        return new NoteDto(note.Id, note.Note, request.TrainerId is { } id ? studio.GetTrainer(id)?.Name : null, note.CreatedAt);
    }

    public void DeleteNote(int noteId)
    {
        if (!platform.DeleteNote(noteId)) throw new KeyNotFoundException("Not bulunamadı.");
    }

    // Art arda 4 hafta (pazartesi başlangıçlı), her birinde en az bir ders → rozetin kazanıldığı gün.
    private static DateOnly? RegularSince(IReadOnlyList<DateOnly> attended)
    {
        var weeks = attended.GroupBy(StudioClock.StartOfWeek).OrderBy(g => g.Key).ToArray();
        var streak = 0;
        DateOnly? previous = null;
        foreach (var week in weeks)
        {
            streak = previous is { } p && week.Key == p.AddDays(7) ? streak + 1 : 1;
            previous = week.Key;
            if (streak == 4) return week.Min();
        }
        return null;
    }
}
