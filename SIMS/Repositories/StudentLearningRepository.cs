using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;

namespace SIMS.Repositories;

public sealed class StudentLearningRepository(SimsDbContext db) : IStudentLearningRepository
{
    public Task<string?> GetRoleAsync(int actor, CancellationToken cancellationToken)
        => db.Users.AsNoTracking().Where(user => user.UserId == actor).Select(user => user.Role).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<StudentScheduleSlotDto>> GetSlotsAsync(CancellationToken cancellationToken)
        => await db.Slots.AsNoTracking().OrderBy(slot => slot.SlotNumber)
            .Select(slot => new StudentScheduleSlotDto(slot.SlotNumber, slot.StartTime, slot.EndTime))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StudentSessionDto>> GetSessionsAsync(int student, CancellationToken cancellationToken)
    {
        var rows = await (from session in db.ClassSessions.AsNoTracking()
                          join room in db.ClassRooms.AsNoTracking() on session.ClassId equals room.ClassId
                          join subject in db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
                          join teacher in db.Users.AsNoTracking() on room.TeacherId equals teacher.UserId into teachers
                          from teacher in teachers.DefaultIfEmpty()
                          join mark in db.Attendances.AsNoTracking().Where(item => item.UserId == student)
                              on session.SessionId equals mark.ClassSessionId into marks
                          from mark in marks.DefaultIfEmpty()
                          let enrolled = db.Enrollments.Any(item => item.UserId == student && item.ClassId == room.ClassId
                              && EF.Functions.Collate(item.Status, "Latin1_General_100_BIN2") == "Active" && EF.Functions.DataLength(item.Status) == 12)
                          where enrolled || mark != null
                          orderby session.Date descending, session.SessionId descending
                          select new StudentSessionDto(session.SessionId, room.ClassId, room.Code, subject.Name,
                              teacher == null ? "Chưa phân công" : teacher.FullName, session.Date, session.SlotNumber,
                              session.StartTime, session.EndTime, session.Room, mark == null ? null : mark.Status,
                              mark == null ? null : mark.Note, enrolled) { AttendanceTime = mark == null ? null : mark.AttendanceTime })
            .ToListAsync(cancellationToken);
        return rows;
    }
}
