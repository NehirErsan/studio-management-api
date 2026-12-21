using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üye profillerini yönetir; oluşturma veya güncellemede üye adını doğrular.
// (EKLENDİ) DeleteMember: üyeyi kimliğiyle siler.
public class MemberService(IStudioRepository repository, IPlatformRepository platform)
{
    // Repository'den gelen üye kayıtlarını, ekrana gereken alanları taşıyan DTO'lara çevirir.
    public IReadOnlyList<MemberDto> GetMembers() => repository.GetMembers().Select(ToDto).ToArray();
    public MemberDto GetById(int id) => ToDto(GetRequiredMember(id));
    public MemberDto Create(MemberRequest request) => ToDto(repository.AddMember(InputRules.Name(request.Name, "Üye adı")));

    public MemberDto Update(int id, MemberRequest request)
    {
        GetRequiredMember(id);
        repository.UpdateMemberName(id, InputRules.Name(request.Name, "Üye adı"));
        return GetById(id);
    }

    // Silme ADA göre değil KİMLİĞE (id) göre yapılır. Aynı adlı iki üyeden yalnızca seçilen kalkar.
    // Üyenin ders türü kayıtları, oturum kayıtları ve aidat kayıtları da aynı transaction'da silinir;
    // böylece veritabanında sahipsiz kayıt kalmaz ve sayfa yenilenince üye geri gelmez.
    public void DeleteMember(int id)
    {
        GetRequiredMember(id);
        repository.DeleteMember(id);
        platform.DeleteMemberData(id);   // EKLENDİ: profil, bildirim, hedef ve notlar (Postgres'te ON DELETE CASCADE)
    }

    internal Member GetRequiredMember(int id) => repository.GetMember(id) ?? throw new KeyNotFoundException("Üye bulunamadı.");
    private static MemberDto ToDto(Member member) => new(member.Id, member.Name);
}
