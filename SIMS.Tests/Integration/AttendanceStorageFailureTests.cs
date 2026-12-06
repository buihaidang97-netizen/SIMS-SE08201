using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class AttendanceStorageFailureTests : IAsyncLifetime
{
    private readonly AttendanceSqlServerFixture _fixture = new();
    public Task InitializeAsync() => _fixture.InitializeAsync();
    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Theory]
    [InlineData(547, AttendanceResultCode.DataConflict)]
    [InlineData(50000, AttendanceResultCode.SaveFailed)]
    public async Task EfWrappedSqlFailure_ReturnsExpectedResult_AndRollsBackAllMarks(int sqlNumber, AttendanceResultCode expected)
    {
        var data = await _fixture.SeedAsync();
        await using var source = _fixture.CreateContext();
        await source.Database.OpenConnectionAsync();
        await using var command = source.Database.GetDbConnection().CreateCommand();
        // Lỗi FK thật đi qua cùng chuỗi wrapper với deadlock; không giả SqlException bằng reflection.
        // Ca Save_ConcurrentRequests trong AttendanceSqlServerTests kiểm tra cuộc đua SQL thực tế.
        command.CommandText = sqlNumber == 547
            ? "INSERT INTO dbo.attendances (ClassSessionId, UserId, Status) VALUES (-1, -1, N'P');"
            : "RAISERROR (N'Injected test storage failure', 16, 1);";
        var sql = await Assert.ThrowsAsync<SqlException>(async () => await command.ExecuteNonQueryAsync());
        Assert.Equal(sqlNumber, sql.Number);
        var wrapped = new InvalidOperationException("Execution strategy wrapper", new DbUpdateException("Save failed", sql));
        await using var db = CreateInterruptedContext(source, wrapped);
        var result = await AttendanceSqlServerFixture.Service(db).SaveAsync(data.TeacherId, data.Request());
        Assert.Equal(expected, result.Code);
        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync());
    }

    [Fact]
    public async Task PlainProgrammingFailure_IsNotTranslatedIntoAStorageResult()
    {
        var data = await _fixture.SeedAsync();
        await using var source = _fixture.CreateContext();
        var failure = new InvalidOperationException("Programming failure without a SQL inner exception");
        await using var db = CreateInterruptedContext(source, failure);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AttendanceSqlServerFixture.Service(db).SaveAsync(data.TeacherId, data.Request()));
        Assert.Same(failure, thrown);
        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync());
    }

    private static SimsDbContext CreateInterruptedContext(SimsDbContext source, Exception failure)
        => new(new DbContextOptionsBuilder<SimsDbContext>().UseSqlServer(source.Database.GetConnectionString())
            .AddInterceptors(new FailBeforeSave(failure)).Options);

    private sealed class FailBeforeSave(Exception failure) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) => throw failure;
    }
}
