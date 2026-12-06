namespace SIMS.Exceptions;

public sealed class NotificationEventConcurrencyException : Exception
{
    public NotificationEventConcurrencyException(Exception innerException)
        : base("Một yêu cầu khác đang chuẩn bị cùng sự kiện bài tập.", innerException) { }
}
