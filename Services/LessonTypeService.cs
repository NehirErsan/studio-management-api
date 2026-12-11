using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Ders türü kayıtlarını, seçim kutusuna uygun kimlik ve ad verisine dönüştürür.
public class LessonTypeService(IStudioRepository repository)
{
    public IReadOnlyList<LookupDto> GetLessonTypes()
    {
        return repository.GetLessonTypes()
            .Select(x => new LookupDto(x.Id, x.Name))
            .ToArray();
    }
}
