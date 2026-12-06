using SIMS.Models;
using SIMS.Services;
using Xunit;

namespace SIMS.AttendanceDemo.Tests;

public class DemoRepositoryTests
{
    [Fact]
    public async Task Save_PersistsAcrossRequestScopesAndDoesNotDuplicateMarks()
    {
        using var store = new DemoAttendanceStore();
        Assert.True((await Service(store).SaveAsync(5, Request("P"))).Succeeded);
        Assert.True((await Service(store).SaveAsync(5, Request("A"))).Succeeded);
        Assert.True((await Service(store).SaveAsync(5, Request("A"))).Succeeded);

        var sheet = await Service(store).GetSheetAsync(5, 10, 101);
        Assert.Equal(3, sheet.Data!.Students.Count);
        Assert.All(sheet.Data.Students, student => Assert.Equal("A", student.Status));
        var existing = await Service(store).GetSheetAsync(5, 10, 102);
        Assert.Equal(new[] { "P", "A", "L" }, existing.Data!.Students.OrderBy(student => student.StudentId).Select(student => student.Status));
    }

    [Fact]
    public async Task NewStore_ResetsPreviouslySavedDemoData()
    {
        using var firstStore = new DemoAttendanceStore();
        await Service(firstStore).SaveAsync(5, Request("P"));
        using var restartedStore = new DemoAttendanceStore();

        var sheet = await Service(restartedStore).GetSheetAsync(5, 10, 101);
        Assert.All(sheet.Data!.Students, student => Assert.Null(student.Status));
    }

    [Fact]
    public async Task Transaction_WithoutCommit_DiscardsStagedWrites()
    {
        using var store = new DemoAttendanceStore();
        var repository = new DemoAttendanceRepository(store);
        await using (await repository.BeginTransactionAsync())
        {
            await repository.UpsertAsync(101, new[] { new AttendanceMarkDto(21, "P") });
        }

        Assert.Empty(await new DemoAttendanceRepository(store).GetMarksAsync(101));
    }

    [Fact]
    public async Task Read_DuringTransaction_WaitsAndNeverSeesUncommittedWrites()
    {
        using var store = new DemoAttendanceStore();
        var writer = new DemoAttendanceRepository(store);
        var transaction = await writer.BeginTransactionAsync();
        try
        {
            await writer.UpsertAsync(101, new[] { new AttendanceMarkDto(21, "P") });
            var pendingRead = new DemoAttendanceRepository(store).GetMarksAsync(101);
            Assert.False(pendingRead.IsCompleted);
            await transaction.CommitAsync();
            await transaction.DisposeAsync();

            var marks = await pendingRead.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("P", Assert.Single(marks).Status);
        }
        finally { await transaction.DisposeAsync(); }
    }

    [Fact]
    public async Task ConcurrentSaves_CommitWholeListsWithoutMixingOrDuplicating()
    {
        using var store = new DemoAttendanceStore();
        var requests = Enumerable.Range(0, 12).Select(index => Task.Run(() =>
            Service(store).SaveAsync(5, Request(new[] { "P", "A", "L" }[index % 3])))).ToArray();
        var results = await Task.WhenAll(requests).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(results, result => Assert.True(result.Succeeded));
        var marks = await new DemoAttendanceRepository(store).GetMarksAsync(101);
        Assert.Equal(3, marks.Count);
        Assert.Single(marks.Select(mark => mark.Status).Distinct());
    }

    [Fact]
    public async Task CancelledCommit_RollsBackAndReleasesLock()
    {
        using var store = new DemoAttendanceStore();
        var repository = new DemoAttendanceRepository(store);
        using var cancelled = new CancellationTokenSource();
        await using (var transaction = await repository.BeginTransactionAsync())
        {
            await repository.UpsertAsync(101, new[] { new AttendanceMarkDto(21, "P") });
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transaction.CommitAsync(cancelled.Token));
        }

        Assert.Empty(await new DemoAttendanceRepository(store).GetMarksAsync(101));
        Assert.True((await Service(store).SaveAsync(5, Request("L"))).Succeeded);
    }

    [Fact]
    public async Task CancelledWait_DoesNotReleaseAnotherTransactionsLock()
    {
        using var store = new DemoAttendanceStore();
        var owner = new DemoAttendanceRepository(store);
        await using var transaction = await owner.BeginTransactionAsync();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new DemoAttendanceRepository(store).BeginTransactionAsync(cancelled.Token));
        var read = new DemoAttendanceRepository(store).GetMarksAsync(101);
        Assert.False(read.IsCompleted);
        await transaction.DisposeAsync();
        Assert.Empty(await read.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Transaction_RejectsNestedTransactionsAndRepeatedCommit()
    {
        using var store = new DemoAttendanceStore();
        var repository = new DemoAttendanceRepository(store);
        var transaction = await repository.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.BeginTransactionAsync());
        await transaction.CommitAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => transaction.CommitAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.UpsertAsync(101, new[] { new AttendanceMarkDto(21, "P") }));
        await transaction.DisposeAsync();
        await transaction.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => transaction.CommitAsync());
        Assert.Empty(await new DemoAttendanceRepository(store).GetMarksAsync(101));
    }

    [Fact]
    public async Task ServiceRejection_ReleasesTransactionAndLeavesDataUnchanged()
    {
        using var store = new DemoAttendanceStore();
        Assert.Equal(AttendanceResultCode.Forbidden, (await Service(store).SaveAsync(6, Request("P"))).Code);
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Service(store).SaveAsync(5, Request("INVALID"))).Code);
        Assert.Empty(await new DemoAttendanceRepository(store).GetMarksAsync(101));
        Assert.True((await Service(store).SaveAsync(5, Request("P"))).Succeeded);
    }

    [Fact]
    public async Task Note_CommitPersistsAcrossRepositories_RollbackPreservesOriginal()
    {
        using var store = new DemoAttendanceStore();
        var writer = new DemoAttendanceRepository(store);
        await using (var transaction = await writer.BeginTransactionAsync())
        {
            await writer.UpsertAsync(101, [new(21, "L", "Đến muộn 10 phút")]);
            await transaction.CommitAsync();
        }
        var reader = new DemoAttendanceRepository(store);
        Assert.Equal("Đến muộn 10 phút", Assert.Single(await reader.GetMarksAsync(101)).Note);
        await using (var transaction = await writer.BeginTransactionAsync())
            await writer.UpsertAsync(101, [new(21, "A", "Ghi chú chưa commit")]);
        var mark = Assert.Single(await reader.GetMarksAsync(101));
        Assert.Equal("L", mark.Status);
        Assert.Equal("Đến muộn 10 phút", mark.Note);
    }

    private static AttendanceService Service(DemoAttendanceStore store) => new(new DemoAttendanceRepository(store));

    private static SaveAttendanceRequest Request(string status) => new(10, 101,
        new[] { new SaveAttendanceStudentRequest(21, status), new(22, status), new(23, status) });
}
