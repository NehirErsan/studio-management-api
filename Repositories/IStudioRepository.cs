using StudioManagement.Models;

namespace StudioManagement.Repositories;

// Veri okumak veya yazmak için hangi metotların kullanılacağını tanımlar.
// Servis aynı metotları çağırır; verinin bellekten mi veritabanından mı geldiğini bilmez.
// Repository iş kuralı uygulamaz: "salonda oturum varsa silme" kararı servistedir,
// repository yalnızca sayar / okur / yazar.
public interface IStudioRepository
{
    // ---------------- Salon ----------------
    IReadOnlyList<Room> GetRooms();
    Room? GetRoom(int id);                                    // EKLENDİ
    Room AddRoom(string name);                                // EKLENDİ
    void UpdateRoom(Room room);                               // EKLENDİ
    void DeleteRoom(int id);                                  // EKLENDİ
    int MoveSessionsToRoom(int fromRoomId, int toRoomId);     // EKLENDİ

    // ---------------- Eğitmen ----------------
    IReadOnlyList<Trainer> GetTrainers();
    Trainer? GetTrainer(int id);
    Trainer AddTrainer(string name, decimal hourlyFee);       // EKLENDİ
    void UpdateTrainer(Trainer trainer);                      // DEĞİŞTİ: artık ad + ücret güncellenir
    void DeleteTrainer(int id);                               // EKLENDİ

    // ---------------- Ders türü ----------------
    IReadOnlyList<LessonType> GetLessonTypes();
    LessonType? GetLessonType(int id);                        // EKLENDİ
    LessonType AddLessonType(string name);                    // EKLENDİ
    void UpdateLessonType(LessonType lessonType);             // EKLENDİ
    void DeleteLessonType(int id);                            // EKLENDİ

    // ---------------- Bağlı kayıt sayıları (silme kuralları için) — EKLENDİ ----------------
    int CountSessionsByRoom(int roomId);
    int CountSessionsByTrainer(int trainerId);
    int CountSessionsByLessonType(int lessonTypeId);
    int CountEnrollmentsByLessonType(int lessonTypeId);

    // ---------------- Ders programı ----------------
    // from/to (EKLENDİ): haftalık takvim için tarih aralığı, to hariç.
    IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null, DateOnly? from = null, DateOnly? to = null);
    Session? GetSession(int id);
    Session AddSession(Session session);
    void UpdateSession(Session session);
    void DeleteSession(int id);                               // EKLENDİ: oturumun üye kayıtları da aynı transaction'da silinir

    // ---------------- Üye–oturum kayıtları — EKLENDİ ----------------
    IReadOnlyList<SessionBooking> GetSessionBookings(int sessionId);
    IReadOnlyDictionary<int, int> GetBookingCounts(IReadOnlyCollection<int> sessionIds);
    // Kapasite dolmadıysa kaydı ekler ve true döner; eşzamanlı isteklerde kapasite aşılmaz.
    bool TryAddSessionBooking(int sessionId, int memberId, int capacity);
    bool RemoveSessionBooking(int sessionId, int memberId);

    // ---------------- Üye ve aylık aidat tutarı ----------------
    IReadOnlyList<Member> GetMembers();
    Member? GetMember(int id);
    Member AddMember(string name);
    void UpdateMemberName(int id, string name);
    void UpdateMonthlyFee(int id, decimal amount);
    void DeleteMember(int id);                                // EKLENDİ: yalnızca bu kimlik + ona bağlı kayıtlar

    // ---------------- Üye ders kayıtları ----------------
    IReadOnlyList<Enrollment> GetEnrollments(int memberId);
    void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds);

    // ---------------- Aylık ödeme kayıtları ----------------
    MembershipDue? GetDue(int memberId, string period);
    void SaveDue(MembershipDue due);
    IReadOnlyList<MembershipDue> GetDues(string? period, bool? isPaid, int? memberId);   // EKLENDİ
    bool DeleteDue(int memberId, string period);                                      // EKLENDİ

    // ---------------- Raporlar — EKLENDİ ----------------
    // Toplamlar veritabanında (SUM / COUNT ... FILTER) hesaplanır; satırlar API'ye taşınmaz.
    FinanceTotals GetFinanceTotals(DateTimeOffset weekFrom, DateTimeOffset weekTo,
        DateTimeOffset monthFrom, DateTimeOffset monthTo, string period);
    IReadOnlyDictionary<string, decimal> GetCollectedByMonth(DateTimeOffset fromUtc, DateTimeOffset toUtc);
    IReadOnlyDictionary<string, decimal> GetPendingByPeriod(string fromPeriod, string toPeriod);
    IReadOnlyList<TrainerWorkload> GetTrainerWorkload(DateOnly from, DateOnly to);
}
