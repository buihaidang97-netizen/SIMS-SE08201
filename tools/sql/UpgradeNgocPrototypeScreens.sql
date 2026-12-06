-- Preserve existing data. Add optional schedule metadata and manual announcements.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.class_sessions', N'SlotNumber') IS NULL ALTER TABLE dbo.class_sessions ADD SlotNumber int NULL;
IF COL_LENGTH(N'dbo.class_sessions', N'StartTime') IS NULL ALTER TABLE dbo.class_sessions ADD StartTime time(7) NULL;
IF COL_LENGTH(N'dbo.class_sessions', N'EndTime') IS NULL ALTER TABLE dbo.class_sessions ADD EndTime time(7) NULL;
IF COL_LENGTH(N'dbo.class_sessions', N'Room') IS NULL ALTER TABLE dbo.class_sessions ADD Room nvarchar(50) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.class_sessions') AND name = N'CK_class_sessions_Schedule')
    EXEC(N'ALTER TABLE dbo.class_sessions WITH CHECK ADD CONSTRAINT CK_class_sessions_Schedule CHECK (
        (SlotNumber IS NULL AND StartTime IS NULL AND EndTime IS NULL) OR
        (SlotNumber IS NOT NULL AND SlotNumber BETWEEN 1 AND 6 AND StartTime IS NOT NULL AND EndTime IS NOT NULL AND StartTime < EndTime));');

IF OBJECT_ID(N'dbo.announcements',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.announcements (
        AnnouncementId uniqueidentifier NOT NULL CONSTRAINT PK_announcements PRIMARY KEY,
        SenderId int NOT NULL,
        SenderName nvarchar(255) NOT NULL,
        Title nvarchar(500) NOT NULL,
        Body nvarchar(4000) NOT NULL,
        Audience nvarchar(16) NOT NULL,
        AudienceLabel nvarchar(500) NOT NULL,
        ClassId int NULL,
        MajorId int NULL,
        CreatedAt datetimeoffset(7) NOT NULL,
        DeletedAt datetimeoffset(7) NULL,
        CONSTRAINT CK_announcements_Audience CHECK (
            (Audience COLLATE Latin1_General_100_BIN2 = N'School' AND DATALENGTH(Audience)=12 AND ClassId IS NULL AND MajorId IS NULL) OR
            (Audience COLLATE Latin1_General_100_BIN2 = N'Class' AND DATALENGTH(Audience)=10 AND ClassId IS NOT NULL AND MajorId IS NULL) OR
            (Audience COLLATE Latin1_General_100_BIN2 = N'Major' AND DATALENGTH(Audience)=10 AND MajorId IS NOT NULL AND ClassId IS NULL)),
        CONSTRAINT FK_announcements_users_SenderId FOREIGN KEY(SenderId) REFERENCES dbo.users(UserId),
        CONSTRAINT FK_announcements_classrooms_ClassId FOREIGN KEY(ClassId) REFERENCES dbo.classrooms(ClassId),
        CONSTRAINT FK_announcements_majors_MajorId FOREIGN KEY(MajorId) REFERENCES dbo.majors(MajorId)
    );
    CREATE INDEX IX_announcements_SenderId_CreatedAt ON dbo.announcements(SenderId,CreatedAt);
    CREATE INDEX IX_announcements_ClassId ON dbo.announcements(ClassId);
    CREATE INDEX IX_announcements_MajorId ON dbo.announcements(MajorId);
END
ELSE IF COL_LENGTH(N'dbo.announcements',N'Body')<>8000 OR COL_LENGTH(N'dbo.announcements',N'DeletedAt') IS NULL
    THROW 51060,N'Existing announcements schema needs review.',1;

IF OBJECT_ID(N'dbo.announcement_recipients',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.announcement_recipients (
        AnnouncementId uniqueidentifier NOT NULL,
        StudentId int NOT NULL,
        ReadAt datetimeoffset(7) NULL,
        CONSTRAINT PK_announcement_recipients PRIMARY KEY(AnnouncementId,StudentId),
        CONSTRAINT FK_announcement_recipients_announcements_AnnouncementId FOREIGN KEY(AnnouncementId) REFERENCES dbo.announcements(AnnouncementId),
        CONSTRAINT FK_announcement_recipients_users_StudentId FOREIGN KEY(StudentId) REFERENCES dbo.users(UserId)
    );
    CREATE INDEX IX_announcement_recipients_StudentId_ReadAt ON dbo.announcement_recipients(StudentId,ReadAt);
END
ELSE IF COL_LENGTH(N'dbo.announcement_recipients',N'ReadAt') IS NULL
    THROW 51061,N'Existing announcement recipient schema needs review.',1;
COMMIT TRANSACTION;
