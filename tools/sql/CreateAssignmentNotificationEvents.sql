-- Durable identity and recipient snapshot for the assignment-created integration.
-- Additive: never rebuild existing tables or change business rows.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.assignment_notification_events', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.assignment_notification_events (
        EventId uniqueidentifier NOT NULL CONSTRAINT PK_assignment_notification_events PRIMARY KEY,
        AssignmentId int NOT NULL,
        ClassRoomId int NOT NULL,
        Title nvarchar(500) NOT NULL,
        CreatedAt datetimeoffset(7) NOT NULL,
        DueAt datetimeoffset(7) NOT NULL,
        PublishedAt datetimeoffset(7) NULL,
        CONSTRAINT CK_assignment_notification_events_Deadline CHECK (DueAt > CreatedAt),
        CONSTRAINT FK_assignment_notification_events_assignments_AssignmentId FOREIGN KEY (AssignmentId) REFERENCES dbo.assignments(AssignmentId),
        CONSTRAINT FK_assignment_notification_events_classrooms_ClassRoomId FOREIGN KEY (ClassRoomId) REFERENCES dbo.classrooms(ClassId)
    );
    CREATE UNIQUE INDEX IX_assignment_notification_events_AssignmentId ON dbo.assignment_notification_events(AssignmentId);
    CREATE INDEX IX_assignment_notification_events_ClassRoomId ON dbo.assignment_notification_events(ClassRoomId);
END
ELSE IF COL_LENGTH(N'dbo.assignment_notification_events', N'Title') <> 1000
    OR COL_LENGTH(N'dbo.assignment_notification_events', N'PublishedAt') IS NULL
    OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.assignment_notification_events')
                   AND name = N'IX_assignment_notification_events_AssignmentId' AND is_unique = 1 AND is_disabled = 0)
    THROW 51030, N'Existing assignment notification event schema needs review.', 1;

IF OBJECT_ID(N'dbo.assignment_notification_recipients', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.assignment_notification_recipients (
        EventId uniqueidentifier NOT NULL,
        StudentId int NOT NULL,
        CONSTRAINT PK_assignment_notification_recipients PRIMARY KEY (EventId, StudentId),
        CONSTRAINT FK_assignment_notification_recipients_assignment_notification_events_EventId
            FOREIGN KEY (EventId) REFERENCES dbo.assignment_notification_events(EventId),
        CONSTRAINT FK_assignment_notification_recipients_users_StudentId FOREIGN KEY (StudentId) REFERENCES dbo.users(UserId)
    );
    CREATE INDEX IX_assignment_notification_recipients_StudentId ON dbo.assignment_notification_recipients(StudentId);
END
ELSE IF COL_LENGTH(N'dbo.assignment_notification_recipients', N'EventId') IS NULL
    OR COL_LENGTH(N'dbo.assignment_notification_recipients', N'StudentId') <> 4
    THROW 51031, N'Existing assignment notification recipient schema needs review.', 1;

COMMIT TRANSACTION;
