namespace SIMS.Models;

public sealed class AttendanceResult<T>
{
    private AttendanceResult(AttendanceResultCode code, T? data, IReadOnlyList<AttendanceError> errors)
    {
        Code = code;
        Data = data;
        Errors = errors;
    }

    public AttendanceResultCode Code { get; }
    public bool Succeeded => Code == AttendanceResultCode.Success;
    public T? Data { get; }
    public IReadOnlyList<AttendanceError> Errors { get; }

    public static AttendanceResult<T> Success(T data) => new(AttendanceResultCode.Success, data, Array.Empty<AttendanceError>());

    public static AttendanceResult<T> Failure(AttendanceResultCode code, params AttendanceError[] errors)
    {
        if (code == AttendanceResultCode.Success) throw new ArgumentException("Use Success for successful results.", nameof(code));
        return new(code, default, Array.AsReadOnly(errors.ToArray()));
    }
}
