using SIMS.Models;

namespace SIMS.Interfaces;

public interface IStudentLearningRepository
{
    Task<string?> GetRoleAsync(int actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentSessionDto>> GetSessionsAsync(int student, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentScheduleSlotDto>> GetSlotsAsync(CancellationToken cancellationToken);
}
