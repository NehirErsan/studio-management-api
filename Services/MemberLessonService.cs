using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üyenin seçili ders türlerini listeler ve yeni seçimlerin geçerliliğini kontrol eder.
public class MemberLessonService(IStudioRepository repository, MemberService members)
{
    public MemberLessonsDto GetLessons(int id)
    {
        members.GetRequiredMember(id);
        var ids = repository.GetEnrollments(id).Select(x => x.LessonTypeId).ToHashSet();
        var lessons = repository.GetLessonTypes().Where(x => ids.Contains(x.Id))
            .Select(x => new LookupDto(x.Id, x.Name)).ToArray();
        return new MemberLessonsDto(id, lessons);
    }

    public MemberLessonsDto UpdateLessons(int id, MemberLessonsRequest request)
    {
        members.GetRequiredMember(id);
        var ids = request.LessonTypeIds ?? throw new ValidationException("lessonTypeIds dizisi zorunludur.");
        if (ids.Distinct().Count() != ids.Length)
            throw new ValidationException("Aynı ders türü birden fazla kez seçilemez.");
        var validIds = repository.GetLessonTypes().Select(x => x.Id).ToHashSet();
        if (ids.Any(x => !validIds.Contains(x))) throw new ValidationException("Seçilen ders türlerinden biri mevcut değil.");
        // Yeni liste eski seçimlerin yerini alır. Boş liste tüm seçimleri kaldırır.
        repository.ReplaceEnrollments(id, ids);
        return GetLessons(id);
    }
}
