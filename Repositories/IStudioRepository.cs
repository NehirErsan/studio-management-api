using StudioManagement.Models;

namespace StudioManagement.Repositories;

public interface IStudioRepository
{
    IReadOnlyList<Room> GetRooms();
    IReadOnlyList<Trainer> GetTrainers();
    Trainer? GetTrainer(int id);
    void UpdateTrainer(Trainer trainer);
    IReadOnlyList<LessonType> GetLessonTypes();
    IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null);
    Session? GetSession(int id);
    Session AddSession(Session session);
    void UpdateSession(Session session);
    IReadOnlyList<Member> GetMembers();
    Member? GetMember(int id);
    Member AddMember(string name);
    void UpdateMemberName(int id, string name);
    void UpdateMonthlyFee(int id, decimal amount);
    IReadOnlyList<Enrollment> GetEnrollments(int memberId);
    void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds);
    MembershipDue? GetDue(int memberId, string period);
    void SaveDue(MembershipDue due);
}
