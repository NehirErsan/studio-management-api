using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Salon kayıtlarını yönetir. (EKLENDİ) Ekleme, güncelleme, güvenli silme ve oturum taşıma.
public class RoomService(IStudioRepository repository)
{
    public IReadOnlyList<LookupDto> GetRooms()
    {
        return repository.GetRooms()
            .Select(x => new LookupDto(x.Id, x.Name))
            .ToArray();
    }

    public LookupDto GetById(int id) => ToDto(GetRequiredRoom(id));

    public LookupDto Create(NameRequest request)
    {
        var name = InputRules.Name(request.Name, "Salon adı");
        EnsureUniqueName(name, null);
        return ToDto(repository.AddRoom(name));
    }

    public LookupDto Update(int id, NameRequest request)
    {
        var room = GetRequiredRoom(id);
        var name = InputRules.Name(request.Name, "Salon adı");
        EnsureUniqueName(name, id);
        repository.UpdateRoom(room with { Name = name });
        return GetById(id);
    }

    // İŞ KURALI: Salona bağlı oturum varsa salon silinmez (409 Conflict).
    // Kullanıcı önce oturumları başka salona taşımalı (MoveSessions) veya oturumları silmelidir.
    // Veritabanındaki FOREIGN KEY de aynı silmeyi engeller; bu kontrol kullanıcıya anlaşılır mesaj vermek içindir.
    public void DeleteRoom(int id)
    {
        var room = GetRequiredRoom(id);
        var sessionCount = repository.CountSessionsByRoom(id);
        if (sessionCount > 0)
            throw new ConflictException(
                $"\"{room.Name}\" salonuna bağlı {sessionCount} oturum var. Salonu silmeden önce bu oturumları başka bir salona taşıyın veya silin.");
        repository.DeleteRoom(id);
    }

    public MoveSessionsResultDto MoveSessions(int id, MoveSessionsRequest request)
    {
        GetRequiredRoom(id);
        if (request.TargetRoomId == id)
            throw new System.ComponentModel.DataAnnotations.ValidationException("Hedef salon, taşınan salondan farklı olmalıdır.");
        if (repository.GetRoom(request.TargetRoomId) is null)
            throw new System.ComponentModel.DataAnnotations.ValidationException("Hedef salon mevcut değil.");
        var moved = repository.MoveSessionsToRoom(id, request.TargetRoomId);
        return new MoveSessionsResultDto(id, request.TargetRoomId, moved);
    }

    private Room GetRequiredRoom(int id) => repository.GetRoom(id) ?? throw new KeyNotFoundException("Salon bulunamadı.");

    private void EnsureUniqueName(string name, int? exceptId)
    {
        if (repository.GetRooms().Any(x => x.Id != exceptId && InputRules.TurkishIgnoreCase.Equals(x.Name, name)))
            throw new ConflictException($"\"{name}\" adlı bir salon zaten var.");
    }

    private static LookupDto ToDto(Room room) => new(room.Id, room.Name);
}
