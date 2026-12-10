using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class ClassLookupRepository : IClassLookupRepository
{
    private readonly SimsDbContext _db;

    public ClassLookupRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<User?> GetUserAsync(int userId) => _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);

    public Task<Room?> GetRoomAsync(int roomId) => _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.RoomId == roomId);

    public Task<Slot?> GetSlotAsync(int slotNumber) => _db.Slots.AsNoTracking().FirstOrDefaultAsync(s => s.SlotNumber == slotNumber);

    public Task<List<Slot>> GetSlotsAsync() => _db.Slots.AsNoTracking().OrderBy(s => s.SlotNumber).ToListAsync();
}
