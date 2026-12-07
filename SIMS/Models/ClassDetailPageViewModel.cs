namespace SIMS.Models;

// Trang chi tiết lớp (Admin): thông tin lớp + khối xếp sinh viên vào lớp.
public sealed record ClassDetailPageViewModel(ClassDetailDto Detail, EnrollPanelDto Enroll);
