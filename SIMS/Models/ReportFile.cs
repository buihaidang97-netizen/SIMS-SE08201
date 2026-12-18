namespace SIMS.Models;

// [FILE BÁO CÁO XUẤT RA] Nội dung + MIME type + tên file; ReportController trả về bằng File(...).
public sealed record ReportFile(byte[] Content, string ContentType, string FileName);
