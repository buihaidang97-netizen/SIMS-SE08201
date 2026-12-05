-- Additive schema update for existing SIMS databases. No existing rows are changed.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.student_notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.student_notifications (
        NotificationId bigint IDENTITY NOT NULL CONSTRAINT PK_student_notifications PRIMARY KEY,
        EventId uniqueidentifier NOT NULL,
        AssignmentId int NOT NULL,
        ClassRoomId int NOT NULL,
        StudentId int NOT NULL,
        Kind nvarchar(32) NOT NULL,
        Title nvarchar(500) NOT NULL,
        DueAt datetimeoffset(7) NOT NULL,
        CreatedAt datetimeoffset(7) NOT NULL,
        ReadAt datetimeoffset(7) NULL,
        CONSTRAINT CK_student_notifications_Kind CHECK (
            Kind COLLATE Latin1_General_100_BIN2 IN (N'AssignmentCreated', N'DeadlineReminder', N'DeadlineReminder24Hours', N'DeadlineReminder2Hours')
            AND DATALENGTH(Kind) = 2 * LEN(Kind)),
        CONSTRAINT FK_student_notifications_users_StudentId FOREIGN KEY (StudentId) REFERENCES dbo.users(UserId),
        CONSTRAINT FK_student_notifications_assignments_AssignmentId FOREIGN KEY (AssignmentId) REFERENCES dbo.assignments(AssignmentId),
        CONSTRAINT FK_student_notifications_classrooms_ClassRoomId FOREIGN KEY (ClassRoomId) REFERENCES dbo.classrooms(ClassId)
    );
    CREATE UNIQUE INDEX IX_student_notifications_EventId_Kind_StudentId ON dbo.student_notifications(EventId, Kind, StudentId);
    CREATE INDEX IX_student_notifications_StudentId_CreatedAt_NotificationId ON dbo.student_notifications(StudentId, CreatedAt DESC, NotificationId DESC);
    CREATE INDEX IX_student_notifications_StudentId_ReadAt ON dbo.student_notifications(StudentId, ReadAt);
    CREATE INDEX IX_student_notifications_AssignmentId ON dbo.student_notifications(AssignmentId);
    CREATE INDEX IX_student_notifications_ClassRoomId ON dbo.student_notifications(ClassRoomId);
END
ELSE IF COL_LENGTH(N'dbo.student_notifications', N'Title') <> 1000
    OR COL_LENGTH(N'dbo.student_notifications', N'ReadAt') IS NULL
    OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.student_notifications')
                   AND name = N'IX_student_notifications_EventId_Kind_StudentId' AND is_unique = 1 AND is_disabled = 0)
    THROW 51020, N'Existing student_notifications schema needs review; no data was changed.', 1;

COMMIT TRANSACTION;
