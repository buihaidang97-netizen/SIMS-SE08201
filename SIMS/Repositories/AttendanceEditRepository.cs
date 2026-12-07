using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class AttendanceEditRepository : IAttendanceEditRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly SimsDbContext _db;

    public AttendanceEditRepository(SimsDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(AttendanceEditRecord record, CancellationToken cancellationToken = default)
    {
        _db.AttendanceEdits.Add(new AttendanceEdit
        {
            ClassSessionId = record.ClassSessionId,
            ClassId = record.ClassId,
            EditorId = record.EditorId,
            EditedAt = record.EditedAt,
            ChangedCount = record.Changes.Count,
            Details = JsonSerializer.Serialize(record.Changes, Json)
        });
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            // Để AttendanceService xử lý như lỗi lưu điểm danh (rollback cả phiếu).
            throw new AttendanceRepositoryException("Không ghi được nhật ký sửa điểm danh.", innerException: exception);
        }
    }

    public async Task<List<AttendanceEditLogRow>> GetRecentAsync(string? search, int limit, CancellationToken cancellationToken = default)
    {
        var query = from e in _db.AttendanceEdits.AsNoTracking()
                    join u in _db.Users on e.EditorId equals u.UserId
                    join c in _db.ClassRooms on e.ClassId equals c.ClassId
                    join sub in _db.Subjects on c.SubjectId equals sub.SubjectId
                    join s in _db.ClassSessions on e.ClassSessionId equals s.SessionId
                    select new { e, u.FullName, u.Email, c.Code, SubjectName = sub.Name, s.Date, s.SlotNumber, s.StartTime };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.Code.Contains(term) || r.SubjectName.Contains(term) || r.FullName.Contains(term) || r.Email.Contains(term));
        }

        var rows = await query.OrderByDescending(r => r.e.EditedAt).ThenByDescending(r => r.e.EditId).Take(limit).ToListAsync(cancellationToken);
        return rows.Select(r => new AttendanceEditLogRow(r.e.EditId, r.e.EditedAt, r.FullName, r.Email, r.e.ClassId, r.Code, r.SubjectName,
            r.Date, r.SlotNumber, r.StartTime, r.e.ChangedCount,
            JsonSerializer.Deserialize<List<AttendanceEditChange>>(r.e.Details, Json) ?? [])).ToList();
    }
}
