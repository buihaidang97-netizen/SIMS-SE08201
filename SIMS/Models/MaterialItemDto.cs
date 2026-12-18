namespace SIMS.Models;

// [DTO 1 HỌC LIỆU] Kèm môn + người đăng; FileName/FileType tính từ đường dẫn file để hiển thị.
public sealed record MaterialItemDto(
    int MaterialId,
    string Title,
    string? Description,
    int SubjectId,
    string SubjectCode,
    string SubjectName,
    int UploaderId,
    string UploaderName,
    string FilePath)
{
    public string FileName => StoredFileName.Display(FilePath);
    public string FileType => StoredFileName.Extension(FilePath).TrimStart('.').ToUpperInvariant();
}
