using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Eğitmen listesini ve saatlik ücret bilgisini yönetir.
// (EKLENDİ) Eğitmen ekleme, ad + ücret güncelleme ve güvenli silme.
public class TrainerService(IStudioRepository repository)
{
    // DEĞİŞTİ: Liste artık saatlik ücreti de döndürür (kartlarda gösterilir). id/name alanları aynı kaldı.
    public IReadOnlyList<TrainerDto> GetTrainers()
    {
        return repository.GetTrainers()
            .Select(ToDto)
            .ToArray();
    }

    public TrainerDto GetById(int id) => ToDto(GetRequired(id));

    public TrainerDto Create(TrainerRequest request)
    {
        var name = InputRules.Name(request.Name, "Eğitmen adı");
        var fee = InputRules.Money(request.HourlyFee, "Saatlik ücret");
        return ToDto(repository.AddTrainer(name, fee));
    }

    public TrainerDto Update(int id, TrainerRequest request)
    {
        var trainer = GetRequired(id);
        var name = InputRules.Name(request.Name, "Eğitmen adı");
        var fee = InputRules.Money(request.HourlyFee, "Saatlik ücret");
        repository.UpdateTrainer(trainer with { Name = name, HourlyFee = fee });
        return GetById(id);
    }

    // İŞ KURALI: Programda dersi olan eğitmen silinmez (409).
    public void DeleteTrainer(int id)
    {
        var trainer = GetRequired(id);
        var sessions = repository.CountSessionsByTrainer(id);
        if (sessions > 0)
            throw new ConflictException($"{trainer.Name} adlı eğitmenin programda {sessions} oturumu var. Silmeden önce bu oturumlara başka eğitmen atayın veya oturumları silin.");
        repository.DeleteTrainer(id);
    }

    public TrainerFeeDto GetTrainerFee(int id)
    {
        var trainer = GetRequired(id);
        return new TrainerFeeDto(trainer.Id, trainer.HourlyFee, "TRY");
    }

    public TrainerFeeDto UpdateTrainerFee(int id, TrainerFeeRequest request)
    {
        var trainer = GetRequired(id);
        var amount = InputRules.Money(request.HourlyFee, "Saatlik ücret");
        repository.UpdateTrainer(trainer with { HourlyFee = amount });
        return GetTrainerFee(id);
    }

    private Trainer GetRequired(int id) => repository.GetTrainer(id) ?? throw new KeyNotFoundException("Eğitmen bulunamadı.");
    private static TrainerDto ToDto(Trainer trainer) => new(trainer.Id, trainer.Name, trainer.HourlyFee);
}
