using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Ders türlerini yönetir. (EKLENDİ) Ekleme, güncelleme ve güvenli silme.
public class LessonTypeService(IStudioRepository repository)
{
    public IReadOnlyList<LookupDto> GetLessonTypes()
    {
        return repository.GetLessonTypes()
            .Select(x => new LookupDto(x.Id, x.Name))
            .ToArray();
    }

    public LookupDto GetById(int id) => ToDto(GetRequired(id));

    public LookupDto Create(NameRequest request)
    {
        var name = InputRules.Name(request.Name, "Ders türü adı");
        EnsureUniqueName(name, null);
        return ToDto(repository.AddLessonType(name));
    }

    public LookupDto Update(int id, NameRequest request)
    {
        var lesson = GetRequired(id);
        var name = InputRules.Name(request.Name, "Ders türü adı");
        EnsureUniqueName(name, id);
        repository.UpdateLessonType(lesson with { Name = name });
        return GetById(id);
    }

    // İŞ KURALI: Programda kullanılan veya üyelerin kayıtlı olduğu ders türü silinmez (409).
    public void DeleteLessonType(int id)
    {
        var lesson = GetRequired(id);
        var sessions = repository.CountSessionsByLessonType(id);
        if (sessions > 0)
            throw new ConflictException($"\"{lesson.Name}\" ders türü {sessions} oturumda kullanılıyor. Önce bu oturumların ders türünü değiştirin veya oturumları silin.");
        var enrollments = repository.CountEnrollmentsByLessonType(id);
        if (enrollments > 0)
            throw new ConflictException($"\"{lesson.Name}\" ders türüne kayıtlı {enrollments} üye var. Önce Ders Kayıtları ekranından bu kayıtları kaldırın.");
        repository.DeleteLessonType(id);
    }

    private LessonType GetRequired(int id) => repository.GetLessonType(id) ?? throw new KeyNotFoundException("Ders türü bulunamadı.");

    private void EnsureUniqueName(string name, int? exceptId)
    {
        if (repository.GetLessonTypes().Any(x => x.Id != exceptId && InputRules.TurkishIgnoreCase.Equals(x.Name, name)))
            throw new ConflictException($"\"{name}\" adlı bir ders türü zaten var.");
    }

    private static LookupDto ToDto(LessonType lesson) => new(lesson.Id, lesson.Name);
}
