using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.SimsDB.Entities;

namespace SIMS.SimsDB.Seed.Members;

// Dữ liệu demo của THẮNG: bài tự luận, bài quiz đủ 3 loại câu hỏi và 1 quiz đã nộp/chấm để bảng điểm có số liệu.
// Gắn vào lớp CLS01 của DbSeeder (teacher@sims.edu dạy, an@sims.edu đang học). Tiêu đề có tiền tố "T-" làm khóa tự nhiên.
public class ThangSeeder : ISeeder
{
    public int Order => 200;

    public void Seed(SimsDbContext db)
    {
        var room = db.ClassRooms.FirstOrDefault(c => c.Code == "CLS01");
        if (room == null)
            return;

        EnsureAssignment(db, room.ClassId, new Assignment
        {
            Title = "T-BT01: Phân tích và thiết kế lớp cho hệ thống thư viện",
            Type = AssignmentTypes.Essay,
            MaxScore = 10,
            Deadline = new DateTime(2027, 1, 31, 23, 59, 0),
            Description = "Vẽ sơ đồ lớp (class diagram) cho hệ thống quản lý thư viện và giải thích quan hệ giữa các lớp.\nNộp 1 file PDF không quá 5MB."
        }, []);

        EnsureAssignment(db, room.ClassId, new Assignment
        {
            Title = "T-QZ01: Kiểm tra nhanh lập trình hướng đối tượng",
            Type = AssignmentTypes.Quiz,
            MaxScore = 10,
            ShowAnswers = true,
            Deadline = new DateTime(2027, 1, 31, 23, 59, 0),
            Description = "4 câu, chấm tự động ngay sau khi nộp."
        }, OopQuestions());

        var review = EnsureAssignment(db, room.ClassId, new Assignment
        {
            Title = "T-QZ00: Ôn tập chương 1 (đã đóng)",
            Type = AssignmentTypes.Quiz,
            MaxScore = 10,
            ShowAnswers = true,
            Deadline = new DateTime(2026, 11, 30, 23, 59, 0),
            Description = "Bài ôn tập đã hết hạn, dùng để xem bảng điểm và phần xem lại đáp án."
        }, OopQuestions());

        var student = db.Users.FirstOrDefault(u => u.Email == "an@sims.edu" && u.Role == Roles.Student);
        if (review != null && student != null)
            EnsureQuizSubmission(db, review, student.UserId, new[] { "B", "D", "C", "virtual" });
    }

    // Có rồi (cùng lớp + tiêu đề) thì trả về bản cũ, không thêm câu hỏi lần nữa.
    private static Assignment? EnsureAssignment(SimsDbContext db, int classId, Assignment assignment, List<Question> questions)
    {
        var existing = db.Assignments.FirstOrDefault(a => a.ClassId == classId && a.Title == assignment.Title);
        if (existing != null)
            return existing;

        assignment.ClassId = classId;
        db.Assignments.Add(assignment);
        db.SaveChanges();

        foreach (var question in questions)
            question.AssignmentId = assignment.AssignmentId;
        db.Questions.AddRange(questions);
        db.SaveChanges();
        return assignment;
    }

    // Bài nộp quiz được chấm bằng chính QuizGrader để điểm seed khớp với cách chấm thật.
    private static void EnsureQuizSubmission(SimsDbContext db, Assignment assignment, int studentId, IReadOnlyList<string> picks)
    {
        if (db.Submissions.Any(s => s.AssignmentId == assignment.AssignmentId && s.UserId == studentId))
            return;

        var questions = db.Questions.Where(q => q.AssignmentId == assignment.AssignmentId).OrderBy(q => q.QuestionId).ToList();
        if (questions.Count == 0)
            return;

        var answers = new Dictionary<int, string?>();
        for (var i = 0; i < questions.Count; i++)
            answers[questions[i].QuestionId] = i < picks.Count ? picks[i] : null;

        var outcome = new QuizGrader().Grade(new GradingInput(assignment.MaxScore,
            Questions: questions.Select(q => new QuizAnswerKey(q.QuestionId, q.QuestionType, q.CorrectAnswer, q.CorrectText)).ToList(),
            Answers: answers));

        var submittedAt = assignment.Deadline.AddDays(-2);
        var submission = new Submission
        {
            AssignmentId = assignment.AssignmentId,
            UserId = studentId,
            Content = $"Trắc nghiệm: {outcome.CorrectCount}/{outcome.QuestionCount} câu đúng",
            SubmittedAt = submittedAt,
            Score = outcome.Score,
            GradedAt = submittedAt
        };
        db.Submissions.Add(submission);
        db.SaveChanges();

        db.SubmissionDetails.AddRange(questions.Select(q => QuestionTypes.IsFillBlank(q.QuestionType)
            ? new SubmissionDetail { SubmissionId = submission.SubmissionId, QuestionId = q.QuestionId, AnswerText = answers[q.QuestionId] }
            : new SubmissionDetail { SubmissionId = submission.SubmissionId, QuestionId = q.QuestionId, SelectedOption = answers[q.QuestionId] }));
        db.SaveChanges();
    }

    private static List<Question> OopQuestions() =>
    [
        new Question
        {
            QuestionType = QuestionTypes.MultipleChoice,
            Content = "Tính chất nào của OOP cho phép ẩn dữ liệu bên trong lớp và chỉ lộ ra qua phương thức?",
            OptionA = "Kế thừa", OptionB = "Đóng gói", OptionC = "Đa hình", OptionD = "Trừu tượng",
            CorrectAnswer = "B",
            Explanation = "Đóng gói (encapsulation) giữ trường private và cung cấp getter/setter hoặc phương thức công khai."
        },
        new Question
        {
            QuestionType = QuestionTypes.MultipleChoice,
            Content = "Từ khóa nào trong C# dùng để kế thừa một lớp?",
            OptionA = "Dấu hai chấm ( : )", OptionB = "extends", OptionC = "implements", OptionD = "inherits",
            CorrectAnswer = "A",
            Explanation = "C# dùng ':' cho cả kế thừa lớp và cài đặt interface; 'extends' là của Java."
        },
        new Question
        {
            QuestionType = QuestionTypes.CodeReading,
            Content = "class A { public virtual string Hi() => \"A\"; }\nclass B : A { public override string Hi() => \"B\"; }\nA x = new B();\nConsole.Write(x.Hi());\n\nĐoạn code in ra gì?",
            OptionA = "A", OptionB = "AB", OptionC = "B", OptionD = "Lỗi biên dịch",
            CorrectAnswer = "C",
            Explanation = "Phương thức override được chọn theo kiểu thực của đối tượng (B) — đó là đa hình lúc chạy."
        },
        new Question
        {
            QuestionType = QuestionTypes.FillBlank,
            Content = "Điền từ khóa C# đánh dấu phương thức ở lớp cha cho phép lớp con ghi đè: public ____ void Draw()",
            CorrectText = "virtual | abstract",
            Explanation = "Phương thức phải là virtual (hoặc abstract) thì lớp con mới override được."
        }
    ];
}
