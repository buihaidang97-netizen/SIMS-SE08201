namespace SIMS.SimsDB.Entities;

// Bảng nối ngành - môn (majors_subjects của LMS): một môn có thể thuộc nhiều ngành.
public class MajorSubject
{
    public int MajorSubjectId { get; set; }
    public int MajorId { get; set; }
    public int SubjectId { get; set; }
}
