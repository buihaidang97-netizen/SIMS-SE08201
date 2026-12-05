namespace SIMS.Exceptions;

// Repository EF sẽ ánh xạ lỗi lưu trữ dự kiến sang loại này, giữ inner exception cho log.
public sealed class AttendanceRepositoryException : Exception
{
    public AttendanceRepositoryException(string message, bool isConflict = false, Exception? innerException = null)
        : base(message, innerException)
    {
        IsConflict = isConflict;
    }

    public bool IsConflict { get; }
}
