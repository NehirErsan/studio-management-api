using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Programı filtreler, yeni oturumun tarihini ve ilişkili kayıtlarını doğrular.
// (EKLENDİ) Oturum silme, kapasite ve üye–oturum kayıtları.
// (EKLENDİ) Rezervasyon kuralları BookingService'te; katılım ve bekleme listesi IPlatformRepository'de.
public class SessionService(IStudioRepository repository, IPlatformRepository platform, BookingService booking, StudioClock clock)
{
    public IReadOnlyList<TodaySessionDto> GetToday()
    {
        var sessions = repository.GetSessions(clock.Today);
        var lookups = LoadLookups(sessions);
        return sessions.Select(x => ToDto(x, lookups))
            .Select(x => new TodaySessionDto(x.Id, x.Time, x.Lesson, x.Room, x.Trainer))
            .ToArray();
    }

    // from/to (EKLENDİ): haftalık takvim. to hariçtir, en fazla 62 günlük aralık istenebilir.
    public IReadOnlyList<SessionDto> GetSessions(DateOnly? date, int? roomId, DateOnly? from = null, DateOnly? to = null)
    {
        if (roomId.HasValue && roomId <= 0)
            throw new ValidationException("Salon kimliği pozitif olmalıdır.");
        if (roomId.HasValue && repository.GetRoom(roomId.Value) is null)
            throw new KeyNotFoundException("Salon bulunamadı.");
        if (from.HasValue && to.HasValue && (to <= from || to.Value.DayNumber - from.Value.DayNumber > 62))
            throw new ValidationException("Tarih aralığı geçersiz: 'to', 'from' tarihinden sonra olmalı ve aralık 62 günü geçmemelidir.");
        var sessions = repository.GetSessions(date, roomId, from, to);
        var lookups = LoadLookups(sessions);
        return sessions.Select(x => ToDto(x, lookups)).ToArray();
    }

    public SessionDto GetById(int id)
    {
        var session = GetRequired(id);
        return ToDto(session, LoadLookups([session]));
    }

    public SessionDto Create(SessionRequest request)
    {
        var session = ValidateAndMap(0, request);
        return GetById(repository.AddSession(session).Id);
    }

    public SessionDto Update(int id, SessionRequest request)
    {
        GetRequired(id);
        var session = ValidateAndMap(id, request);
        var booked = repository.GetSessionBookings(id).Count;
        if (session.Capacity < booked)
            throw new ConflictException($"Bu oturuma {booked} üye kayıtlı. Kapasite {booked} değerinin altına düşürülemez.");
        repository.UpdateSession(session);
        booking.PromoteWaitlist(id);   // EKLENDİ: kapasite arttıysa bekleme listesindeki üyeler derse alınır
        return GetById(id);
    }

    // Oturum silinir; yalnızca bu oturuma ait üye kayıtları da kaldırılır. Üyeler, salon, eğitmen etkilenmez.
    public void DeleteSession(int id)
    {
        GetRequired(id);
        booking.BeforeSessionDeleted(id);   // EKLENDİ: ders hakkı iadesi + üyelere bildirim
        repository.DeleteSession(id);
    }

    // ---------------- Üye–oturum kayıtları ----------------
    public SessionMembersDto GetMembers(int id)
    {
        var session = GetRequired(id);
        var bookings = repository.GetSessionBookings(id);
        var members = repository.GetMembers().ToDictionary(x => x.Id);
        var attendance = platform.GetAttendance(id);
        var list = bookings.Where(b => members.ContainsKey(b.MemberId))
            .Select(b => new SessionMemberItemDto(b.MemberId, members[b.MemberId].Name, attendance.GetValueOrDefault(b.MemberId))).ToArray();
        return new SessionMembersDto(id, session.Capacity, list.Length, list);
    }

    public SessionMembersDto AddMember(int id, SessionMemberRequest request)
    {
        GetRequired(id);
        // DEĞİŞTİ: kontenjan, aynı saatte ikinci ders, ders hakkı ve üyelik durumu BookingService'te tek kilitli işlemde kontrol edilir.
        booking.Reserve(id, request.MemberId, byMember: false);
        return GetMembers(id);
    }

    // Yanlış üye–oturum kaydını kaldırır. Üye, oturum ve diğer kayıtlar (aidat, ders türü kaydı) korunur.
    public void RemoveMember(int id, int memberId)
    {
        GetRequired(id);
        // DEĞİŞTİ: kayıt kaldırılır, iptal geçmişine yazılır, gelecekteki derste ders hakkı iade edilir,
        // boşalan yere bekleme listesindeki ilk üye alınır.
        booking.Cancel(id, memberId, byMember: false);
    }

    // ---------------- (EKLENDİ) Katılım ve bekleme listesi ----------------
    public SessionMembersDto SetAttendance(int id, int memberId, AttendanceRequest request)
    {
        var session = GetRequired(id);
        if (session.Date > clock.Today) throw new ConflictException("Henüz yapılmamış bir ders için katılım işaretlenemez.");
        if (!platform.SetAttendance(id, memberId, request.Attended))
            throw new KeyNotFoundException("Bu üyenin bu oturumda kaydı bulunamadı.");
        return GetMembers(id);
    }

    public IReadOnlyList<WaitlistItemDto> GetWaitlist(int id)
    {
        GetRequired(id);
        return ToWaitlistDtos(platform.GetWaitlist(id));
    }

    public IReadOnlyList<WaitlistItemDto> AddToWaitlist(int id, SessionMemberRequest request)
    {
        booking.JoinWaitlist(id, request.MemberId, byMember: false);
        return GetWaitlist(id);
    }

    public void RemoveFromWaitlist(int id, int memberId)
    {
        GetRequired(id);
        booking.LeaveWaitlist(id, memberId);
    }

    public IReadOnlyList<WaitlistItemDto> GetWaitlistFrom(DateOnly from) => ToWaitlistDtos(platform.GetUpcomingWaitlist(from));

    private IReadOnlyList<WaitlistItemDto> ToWaitlistDtos(IReadOnlyList<WaitlistEntry> entries)
    {
        var members = repository.GetMembers().ToDictionary(x => x.Id, x => x.Name);
        var labels = new Dictionary<int, string>();
        string Label(int sessionId)
        {
            if (labels.TryGetValue(sessionId, out var label)) return label;
            var session = repository.GetSession(sessionId);
            return labels[sessionId] = session is null ? $"Oturum #{sessionId}" : booking.Label(session);
        }
        return entries.GroupBy(e => e.SessionId).SelectMany(g => g.OrderBy(e => e.JoinedAt).Select((e, i) =>
            new WaitlistItemDto(e.SessionId, Label(e.SessionId), e.MemberId, members.GetValueOrDefault(e.MemberId, $"Üye #{e.MemberId}"), i + 1, e.JoinedAt)))
            .ToArray();
    }

    private Session GetRequired(int id) => repository.GetSession(id) ?? throw new KeyNotFoundException("Oturum bulunamadı.");

    private Session ValidateAndMap(int id, SessionRequest request)
    {
        if (request.Date is null || request.Date == DateOnly.MinValue)
            throw new ValidationException("Geçerli bir tarih girin (yyyy-MM-dd).");
        if (!TimeOnly.TryParseExact(request.Time, "HH.mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new ValidationException("Saat HH.mm biçiminde olmalıdır; örnek: 17.00.");
        if (request.Capacity is < 1 or > 100)
            throw new ValidationException("Kapasite 1 ile 100 arasında olmalıdır.");
        if (repository.GetLessonType(request.LessonTypeId) is null)
            throw new ValidationException("Seçilen ders türü mevcut değil.");
        if (repository.GetRoom(request.RoomId) is null)
            throw new ValidationException("Seçilen salon mevcut değil.");
        if (repository.GetTrainer(request.TrainerId) is null)
            throw new ValidationException("Seçilen eğitmen mevcut değil.");
        return new Session(id, request.Date.Value, time, request.LessonTypeId, request.RoomId, request.TrainerId, request.Capacity);
    }

    // PERFORMANS (DEĞİŞTİ): Hazır sürüm her oturum için ders/salon/eğitmen sorgusu atıyordu (N oturum → 3N sorgu).
    // Şimdi liste başına sabit sayıda sorgu: 3 lookup + 1 GROUP BY doluluk sorgusu.
    private record Lookups(
        IReadOnlyDictionary<int, LessonType> Lessons,
        IReadOnlyDictionary<int, Room> Rooms,
        IReadOnlyDictionary<int, Trainer> Trainers,
        IReadOnlyDictionary<int, int> BookingCounts);

    private Lookups LoadLookups(IReadOnlyCollection<Session> sessions) => new(
        repository.GetLessonTypes().ToDictionary(x => x.Id),
        repository.GetRooms().ToDictionary(x => x.Id),
        repository.GetTrainers().ToDictionary(x => x.Id),
        repository.GetBookingCounts(sessions.Select(x => x.Id).ToArray()));

    private static SessionDto ToDto(Session session, Lookups lookups)
    {
        // Oturum kimliklerle saklanır; ekranda ders, salon ve eğitmen adları da gerekir.
        var lesson = lookups.Lessons[session.LessonTypeId];
        var room = lookups.Rooms[session.RoomId];
        var trainer = lookups.Trainers[session.TrainerId];
        return new SessionDto(session.Id, session.Date, session.Time.ToString("HH.mm", CultureInfo.InvariantCulture),
            lesson.Id, lesson.Name, room.Id, room.Name, trainer.Id, trainer.Name,
            session.Capacity, lookups.BookingCounts.GetValueOrDefault(session.Id));
    }
}
