namespace SIMS.Models;

/// <summary>
/// Kết quả xếp nhiều SV vào lớp. <see cref="Result"/> khác Success nghĩa là cả lô bị chặn
/// (lớp không tồn tại / đã đóng / dữ liệu vừa đổi); ngược lại xem từng SV trong <see cref="Outcomes"/>.
/// </summary>
public sealed record EnrollBatchResult(EnrollmentResult Result, IReadOnlyList<EnrollmentOutcomeDto> Outcomes)
{
    public int AcceptedCount => Outcomes.Count(o => o.Result == EnrollmentResult.Success);
    public IReadOnlyList<EnrollmentOutcomeDto> Rejected => Outcomes.Where(o => o.Result != EnrollmentResult.Success).ToList();
    public static EnrollBatchResult Fail(EnrollmentResult result) => new(result, []);
}
