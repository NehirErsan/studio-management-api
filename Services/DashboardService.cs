using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Kartlardaki sayıları sabit yazmak yerine o anki kayıtlardan hesaplar.
public class DashboardService(IStudioRepository repository)
{
    public DashboardSummaryDto GetSummary()
    {
        var rooms = repository.GetRooms().Count;
        var members = repository.GetMembers().Count;
        var trainers = repository.GetTrainers().Count;
        return new DashboardSummaryDto(
            rooms,
            members,
            trainers);
    }
}
