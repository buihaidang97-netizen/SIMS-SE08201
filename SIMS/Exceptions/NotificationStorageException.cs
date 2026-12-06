namespace SIMS.Exceptions;

public sealed class NotificationStorageException : Exception
{
    public NotificationStorageException(Exception innerException)
        : base("Không thể truy cập dữ liệu thông báo.", innerException) { }
}
