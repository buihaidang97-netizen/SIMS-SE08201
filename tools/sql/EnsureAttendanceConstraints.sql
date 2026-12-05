-- Chạy trên database SIMS đã có schema từ main trước khi bật luồng lưu điểm danh.
-- Không xóa/sửa bản ghi; dừng và rollback nếu dữ liệu cũ chưa hợp lệ.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.attendances', N'U') IS NULL
    THROW 51000, N'Chưa có bảng attendances. Khởi tạo schema trước.', 1;

IF EXISTS (SELECT 1 FROM dbo.attendances WITH (TABLOCKX, HOLDLOCK)
           GROUP BY ClassSessionId, UserId HAVING COUNT(*) > 1)
    THROW 51001, N'Có điểm danh trùng buổi/sinh viên. Cần kiểm tra dữ liệu trước.', 1;

IF EXISTS (SELECT 1 FROM dbo.attendances
           WHERE Status IS NULL OR Status COLLATE Latin1_General_100_BIN2 NOT IN (N'P', N'A', N'L')
              OR DATALENGTH(Status) <> 2)
    THROW 51002, N'Có trạng thái điểm danh ngoài P/A/L. Cần kiểm tra dữ liệu trước.', 1;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.attendances')
               AND name = N'IX_attendances_ClassSessionId_UserId')
    CREATE UNIQUE INDEX IX_attendances_ClassSessionId_UserId ON dbo.attendances(ClassSessionId, UserId);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.attendances')
               AND name = N'CK_attendances_Status')
    ALTER TABLE dbo.attendances WITH CHECK ADD CONSTRAINT CK_attendances_Status
        CHECK (Status COLLATE Latin1_General_100_BIN2 IN (N'P', N'A', N'L') AND DATALENGTH(Status) = 2);

ALTER TABLE dbo.attendances WITH CHECK CHECK CONSTRAINT CK_attendances_Status;
COMMIT TRANSACTION;
