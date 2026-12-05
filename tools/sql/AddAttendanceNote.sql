-- Bo sung ghi chu tuy chon, khong tao lai bang hoac thay doi cac ban ghi hien co.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.attendances', N'U') IS NULL
    THROW 51010, N'Chua co bang attendances. Khoi tao schema truoc.', 1;

IF COL_LENGTH(N'dbo.attendances', N'Note') IS NULL
    ALTER TABLE dbo.attendances ADD Note nvarchar(500) NULL;

-- Khong tu y thu hep cot neu schema da co Note voi kieu/do dai khac.
IF NOT EXISTS (SELECT 1 FROM sys.columns
               WHERE object_id = OBJECT_ID(N'dbo.attendances') AND name = N'Note'
                 AND system_type_id = TYPE_ID(N'nvarchar') AND max_length = 1000 AND is_nullable = 1)
    THROW 51011, N'Cot Note hien co khong dung nvarchar(500) NULL. Can kiem tra schema.', 1;

COMMIT TRANSACTION;
