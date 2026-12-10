namespace SIMS.SimsDB.Entities;

public class Enrollment
{
    public int EnrollmentId { get; set; }
    public int UserId { get; set; }
    public int ClassId { get; set; }
    public DateTime EnrolledAt { get; set; } = DateTime.Now;
    public string Status { get; set; } = EnrollmentStatuses.Active;
}

public static class EnrollmentStatuses
{
    public const string Active = "Active";
}
