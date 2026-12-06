namespace SIMS.Models;

public sealed record NotificationDeliveryContextDto(bool AssignmentMatchesClass, string? UserRole, string? EnrollmentStatus);
