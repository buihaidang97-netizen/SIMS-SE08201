-- Durable, independent 24-hour / 2-hour reminders. Re-runnable, no business rows changed.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.student_notifications', N'U') IS NULL
    THROW 51040, N'Run CreateStudentNotifications.sql first.', 1;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.student_notifications') AND name = N'CK_student_notifications_Kind')
    ALTER TABLE dbo.student_notifications DROP CONSTRAINT CK_student_notifications_Kind;
ALTER TABLE dbo.student_notifications WITH CHECK ADD CONSTRAINT CK_student_notifications_Kind CHECK (
    Kind COLLATE Latin1_General_100_BIN2 IN (N'AssignmentCreated', N'DeadlineReminder', N'DeadlineReminder24Hours', N'DeadlineReminder2Hours')
    AND DATALENGTH(Kind) = 2 * LEN(Kind));

IF OBJECT_ID(N'dbo.assignment_deadline_reminders', N'U') IS NULL
BEGIN
    -- Intentionally independent of source FKs: retain history / cancel orphaned schedules.
    CREATE TABLE dbo.assignment_deadline_reminders (
        ReminderId uniqueidentifier NOT NULL CONSTRAINT PK_assignment_deadline_reminders PRIMARY KEY,
        SourceEventId uniqueidentifier NOT NULL,
        AssignmentId int NOT NULL,
        ClassRoomId int NOT NULL,
        Kind nvarchar(32) NOT NULL,
        DueAt datetimeoffset(7) NOT NULL,
        NotifyAt datetimeoffset(7) NOT NULL,
        Status nvarchar(16) NOT NULL,
        CompletedAt datetimeoffset(7) NULL,
        CONSTRAINT CK_assignment_deadline_reminders_Kind CHECK (
            Kind COLLATE Latin1_General_100_BIN2 IN (N'DeadlineReminder24Hours', N'DeadlineReminder2Hours') AND DATALENGTH(Kind) = 2 * LEN(Kind)),
        CONSTRAINT CK_assignment_deadline_reminders_Status CHECK (
            Status COLLATE Latin1_General_100_BIN2 IN (N'Pending', N'Sent', N'Cancelled', N'Skipped') AND DATALENGTH(Status) = 2 * LEN(Status)),
        CONSTRAINT CK_assignment_deadline_reminders_NotifyAt CHECK (
            (Kind = N'DeadlineReminder24Hours' AND NotifyAt = DATEADD(hour, -24, DueAt))
            OR (Kind = N'DeadlineReminder2Hours' AND NotifyAt = DATEADD(hour, -2, DueAt)))
    );
    CREATE UNIQUE INDEX IX_assignment_deadline_reminders_SourceEventId_DueAt_Kind
        ON dbo.assignment_deadline_reminders(SourceEventId, DueAt, Kind);
    CREATE INDEX IX_assignment_deadline_reminders_Status_NotifyAt ON dbo.assignment_deadline_reminders(Status, NotifyAt);
END
ELSE IF COL_LENGTH(N'dbo.assignment_deadline_reminders', N'Status') <> 32
    OR COL_LENGTH(N'dbo.assignment_deadline_reminders', N'CompletedAt') IS NULL
    OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.assignment_deadline_reminders')
                   AND name = N'IX_assignment_deadline_reminders_SourceEventId_DueAt_Kind' AND is_unique = 1 AND is_disabled = 0)
    THROW 51041, N'Existing deadline reminder schema needs review; transaction will roll back.', 1;

COMMIT TRANSACTION;
