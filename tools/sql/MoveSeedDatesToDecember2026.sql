-- Explicit maintenance for the original CLS01..CLS15 sample data, never called at startup.
-- Run only after a verified database backup. Does not delete/recreate any database or row.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

SELECT n.Number, c.ClassId, s.SessionId, e.EnrollmentId, a.AssignmentId, sub.SubmissionId,
       DATEADD(day, (n.Number - 1) * 7, CONVERT(datetime2, '20250901', 112)) AS OldSession,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20261202', 112)) AS NewSession,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20250825', 112)) AS OldEnrollment,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20261201', 112)) AS NewEnrollment,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20250915', 112)) AS OldDeadline,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20261216', 112)) AS NewDeadline,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20250916', 112)) AS OldSubmission,
       DATEADD(day, n.Number - 1, CONVERT(datetime2, '20261217', 112)) AS NewSubmission,
       CASE WHEN n.Number % 2 = 1 THEN N'2025.1' ELSE N'2025.2' END AS OldSemester,
       CASE WHEN n.Number % 2 = 1 THEN N'2026.1' ELSE N'2026.2' END AS NewSemester
INTO #SeedDateMap
FROM (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15)) n(Number)
JOIN dbo.classrooms c WITH (UPDLOCK, HOLDLOCK) ON c.Code = N'CLS' + RIGHT(N'0' + CONVERT(nvarchar(2), n.Number), 2)
JOIN dbo.subjects subject ON subject.SubjectId=c.SubjectId
    AND subject.Code = N'SUB' + RIGHT(N'0' + CONVERT(nvarchar(2), n.Number), 2)
JOIN dbo.class_sessions s WITH (UPDLOCK, HOLDLOCK) ON s.ClassId=c.ClassId
JOIN dbo.enrollments e WITH (UPDLOCK, HOLDLOCK) ON e.ClassId=c.ClassId
JOIN dbo.assignments a WITH (UPDLOCK, HOLDLOCK) ON a.ClassId=c.ClassId
JOIN dbo.submissions sub WITH (UPDLOCK, HOLDLOCK) ON sub.AssignmentId=a.AssignmentId AND sub.UserId=e.UserId;

-- Refuse ambiguous/modified sample records instead of overwriting user changes.
IF (SELECT COUNT(*) FROM #SeedDateMap) <> 15 OR (SELECT COUNT(DISTINCT Number) FROM #SeedDateMap) <> 15
    THROW 51000, 'Expected exactly one original sample session/enrollment/assignment/submission for each CLS01..CLS15.', 1;
IF EXISTS (
    SELECT 1 FROM #SeedDateMap m
    JOIN dbo.class_sessions s ON s.SessionId=m.SessionId
    JOIN dbo.enrollments e ON e.EnrollmentId=m.EnrollmentId
    JOIN dbo.assignments a ON a.AssignmentId=m.AssignmentId
    JOIN dbo.submissions sub ON sub.SubmissionId=m.SubmissionId
    JOIN dbo.classrooms c ON c.ClassId=m.ClassId
    WHERE s.Date NOT IN (m.OldSession,m.NewSession) OR e.EnrolledAt NOT IN (m.OldEnrollment,m.NewEnrollment)
       OR a.Deadline NOT IN (m.OldDeadline,m.NewDeadline) OR sub.SubmittedAt NOT IN (m.OldSubmission,m.NewSubmission)
       OR c.Semester NOT IN (m.OldSemester,m.NewSemester))
    THROW 51001, 'Sample dates/semester have been edited. Review them before running this maintenance.', 1;
IF EXISTS (SELECT 1 FROM dbo.assignment_notification_events ev JOIN #SeedDateMap m ON m.AssignmentId=ev.AssignmentId)
   OR EXISTS (SELECT 1 FROM dbo.assignment_deadline_reminders r JOIN #SeedDateMap m ON m.AssignmentId=r.AssignmentId)
   OR EXISTS (SELECT 1 FROM dbo.student_notifications nt JOIN #SeedDateMap m ON m.AssignmentId=nt.AssignmentId)
    THROW 51002, 'Sample assignments already have notification history. Review historical snapshots before moving dates.', 1;

UPDATE s SET Date=m.NewSession FROM dbo.class_sessions s JOIN #SeedDateMap m ON s.SessionId=m.SessionId WHERE s.Date=m.OldSession;
DECLARE @Sessions int=@@ROWCOUNT;
UPDATE e SET EnrolledAt=m.NewEnrollment FROM dbo.enrollments e JOIN #SeedDateMap m ON e.EnrollmentId=m.EnrollmentId WHERE e.EnrolledAt=m.OldEnrollment;
DECLARE @Enrollments int=@@ROWCOUNT;
UPDATE a SET Deadline=m.NewDeadline FROM dbo.assignments a JOIN #SeedDateMap m ON a.AssignmentId=m.AssignmentId WHERE a.Deadline=m.OldDeadline;
DECLARE @Assignments int=@@ROWCOUNT;
UPDATE sub SET SubmittedAt=m.NewSubmission FROM dbo.submissions sub JOIN #SeedDateMap m ON sub.SubmissionId=m.SubmissionId WHERE sub.SubmittedAt=m.OldSubmission;
DECLARE @Submissions int=@@ROWCOUNT;
UPDATE c SET Semester=m.NewSemester FROM dbo.classrooms c JOIN #SeedDateMap m ON c.ClassId=m.ClassId WHERE c.Semester=m.OldSemester;
DECLARE @Classes int=@@ROWCOUNT;

DROP TABLE #SeedDateMap;
COMMIT TRANSACTION;
SELECT @Sessions AS UpdatedSessions,@Enrollments AS UpdatedEnrollments,@Assignments AS UpdatedAssignments,
       @Submissions AS UpdatedSubmissions,@Classes AS UpdatedSemesters;
