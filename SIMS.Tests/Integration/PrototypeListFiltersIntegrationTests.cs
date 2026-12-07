using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

public sealed partial class PrototypeScreensIntegrationTests
{
    [Fact]
    public async Task SentFilters_SearchAndScopeBeforePaging_ExcludeOtherSendersAndDeletedMessages()
    {
        var data = await SeedAsync();
        await using var db = _fixture.CreateContext();
        var majorId = await db.Subjects.Where(item => item.SubjectId == db.ClassRooms
            .Where(room => room.ClassId == data.Data.Class.ClassId).Select(room => room.SubjectId).First()).Select(item => item.MajorId).SingleAsync();
        for (var index = 0; index < 25; index++)
            db.Announcements.Add(SentMessage(data.AdminId, "Ôn tập [100%_]", "Class", data.Data.Class.ClassId, index));
        db.Announcements.Add(SentMessage(data.AdminId, "Thông báo toàn trường", "School", null));
        var major = SentMessage(data.AdminId, "Ôn tập chuyên ngành", "Major", null);
        major.MajorId = majorId;
        db.Announcements.Add(major);
        db.Announcements.Add(SentMessage(data.Data.Class.OtherTeacherId, "Ôn tập [100%_]", "Class", data.Data.Class.ClassId));
        var deleted = SentMessage(data.AdminId, "Ôn tập [100%_]", "Class", data.Data.Class.ClassId);
        deleted.DeletedAt = Now;
        db.Announcements.Add(deleted);
        await db.SaveChangesAsync();

        var service = Announcements(db);
        var first = (await service.GetAsync(data.AdminId, true, 1, "  ÔN TẬP [100%_]  ", "Class")).Data!;
        var second = (await service.GetAsync(data.AdminId, true, 2, "ÔN TẬP [100%_]", "Class")).Data!;
        Assert.Equal(25, first.TotalCount);
        Assert.Equal(20, first.Sent.Count);
        Assert.True(first.HasNext);
        Assert.Equal(5, second.Sent.Count);
        Assert.False(second.HasNext);
        Assert.Empty(first.Sent.Select(item => item.Id).Intersect(second.Sent.Select(item => item.Id)));
        Assert.Equal(2, (await service.GetAsync(data.AdminId, true, 100, "ÔN TẬP [100%_]", "Class")).Data!.Page);
        Assert.Single((await service.GetAsync(data.AdminId, true, 1, "ôn tập", "Major")).Data!.Sent);
        Assert.Empty((await service.GetAsync(data.AdminId, true, 1, "không tồn tại", null)).Data!.Sent);
        Assert.Empty((await service.GetAsync(data.Data.Class.TeacherId, false, 1, "ôn tập", null)).Data!.Sent);
        Assert.False((await service.GetAsync(data.AdminId, true, 1, null, "Everyone")).Succeeded);
    }

    [Fact]
    public async Task TeacherSentSearch_MatchesClassCode_AndOnlyOwnMessages()
    {
        var data = await SeedAsync();
        await using var db = _fixture.CreateContext();
        var own = SentMessage(data.Data.Class.TeacherId, "Lịch học mới", "Class", data.Data.Class.ClassId);
        own.AudienceLabel = "CLS-FILTER";
        db.Announcements.Add(own);
        var other = SentMessage(data.Data.Class.OtherTeacherId, "Lịch học mới", "Class", data.Data.Class.ClassId);
        other.AudienceLabel = own.AudienceLabel;
        db.Announcements.Add(other);
        await db.SaveChangesAsync();

        var result = (await Announcements(db).GetAsync(data.Data.Class.TeacherId, false, 1, " cls-filter ", null)).Data!;
        Assert.Equal(own.AnnouncementId, Assert.Single(result.Sent).Id);
        Assert.Equal("cls-filter", result.Search);
    }

    [Fact]
    public async Task InboxFilters_CombineAutomaticAndManualBeforePaging_KeepGlobalCountsAndReadTimes()
    {
        var data = await SeedAsync();
        await SeedFilterInboxAsync(data);
        await using var db = _fixture.CreateContext();
        var service = NotificationTestData.Service(db);
        var actor = data.Data.Class.StudentIds[0];
        var first = (await service.GetInboxAsync(actor, "  ÔN TẬP [100%_]  ", "", 1)).Data!;
        var second = (await service.GetInboxAsync(actor, "ÔN TẬP [100%_]", "", 2)).Data!;
        Assert.Equal(48, first.TotalCount);
        Assert.Equal(40, first.UnreadCount);
        Assert.Equal(23, first.FilteredCount);
        Assert.Equal(20, first.Items.Count);
        Assert.Equal(3, second.Items.Count);
        Assert.Equal(23, first.Items.Concat(second.Items).Distinct().Count());
        Assert.Contains(first.Items, item => item.AnnouncementId != null);
        Assert.Contains(first.Items, item => item.AnnouncementId == null);
        var read = (await service.GetInboxAsync(actor, "ôn tập [100%_]", "read", 99)).Data!;
        var unread = (await service.GetInboxAsync(actor, "ôn tập [100%_]", "unread", 1)).Data!;
        Assert.Equal(8, read.FilteredCount);
        Assert.All(read.Items, item => Assert.Equal(Now, item.ReadAt));
        Assert.Equal(15, unread.FilteredCount);
        Assert.All(unread.Items, item => Assert.Null(item.ReadAt));
        Assert.Equal(1, read.Page);
        Assert.Equal(40, read.UnreadCount);
        Assert.Empty((await service.GetInboxAsync(actor, "<script>nothing</script>", "read", 1)).Data!.Items);
        Assert.Empty((await service.GetInboxAsync(data.Data.Class.StudentIds[1], "ôn tập", "", 1)).Data!.Items);
        Assert.False((await service.GetInboxAsync(actor, null, "invalid", 1)).Succeeded);
    }

    [Fact]
    public async Task InboxHttp_MarkReadPreservesSearchStatusAndPage_AndLegacyUnreadLinkWorks()
    {
        var data = await SeedAsync();
        await SeedFilterInboxAsync(data);
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);
        var query = "/Notifications?search=" + Uri.EscapeDataString("Ôn tập [100%_]") + "&status=unread";
        var html = await client.GetStringAsync(query);
        var id = Regex.Match(html, "name=\"notificationId\"[^>]*value=\"([1-9][0-9]*)\"").Groups[1].Value;
        Assert.NotEmpty(id);
        var response = await client.PostAsync("/Notifications/MarkRead", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["notificationId"] = id, ["search"] = "Ôn tập [100%_]", ["status"] = "unread", ["page"] = "1",
            ["__RequestVerificationToken"] = TokenValue(html, "__RequestVerificationToken")
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = WebUtility.UrlDecode(response.Headers.Location!.ToString());
        Assert.Contains("search=Ôn tập [100%_]", location);
        Assert.Contains("status=unread", location);
        var reload = await client.GetStringAsync(response.Headers.Location);
        Assert.Contains("14 thông báo phù hợp", WebUtility.HtmlDecode(reload));
        Assert.Contains("notification-filter-status", reload);
        Assert.DoesNotContain($"data-notification-id=\"{id}\"", reload);
        var manualRead = await client.PostAsync("/Notifications/MarkAnnouncementRead", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["announcementId"] = TokenValue(reload, "announcementId"), ["search"] = "Ôn tập [100%_]", ["status"] = "unread", ["page"] = "1",
            ["__RequestVerificationToken"] = TokenValue(reload, "__RequestVerificationToken")
        }));
        Assert.Equal(HttpStatusCode.Redirect, manualRead.StatusCode);
        Assert.Contains("status=unread", manualRead.Headers.Location!.ToString());
        Assert.Contains("13 thông báo phù hợp", WebUtility.HtmlDecode(await client.GetStringAsync(manualRead.Headers.Location)));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Notifications?unreadOnly=true")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Notifications?status=invalid")).StatusCode);
    }

    [Fact]
    public async Task AttendanceFilters_CombineRoomClassAndStatus_PreserveNumbersAndNavigation()
    {
        var data = await SeedAsync();
        int laterSessionId;
        await using (var db = _fixture.CreateContext())
        {
            db.ClassSessions.Add(new ClassSession { ClassId = data.Data.Class.ClassId, Date = new(2026, 12, 4), Room = "LAB-FILTER" });
            var later = new ClassSession { ClassId = data.Data.Class.ClassId, Date = new(2026, 12, 6), Room = "LAB-FILTER" };
            db.ClassSessions.Add(later);
            await db.SaveChangesAsync();
            laterSessionId = later.SessionId;
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.TeacherEmail);
        var html = await client.GetStringAsync("/Attendance?search=lab-filter&status=open");
        Assert.Equal(2, Regex.Matches(html, "data-session-id=").Count);
        Assert.Contains($"data-session-id=\"{laterSessionId}\"", html);
        Assert.DoesNotContain($"data-session-id=\"{data.Data.Class.SessionId}\"", html);
        var numbered = await client.GetStringAsync("/Attendance?search=" + Uri.EscapeDataString("Buổi 3") + "&status=open");
        Assert.Single(Regex.Matches(numbered, "data-session-id="));
        Assert.Contains($"data-session-id=\"{laterSessionId}\"", numbered);
        var sheet = await client.GetStringAsync($"/Attendance?classRoomId={data.Data.Class.ClassId}&classSessionId={laterSessionId}&search=lab-filter&status=open&allClasses=true");
        var backTag = Regex.Match(sheet, "<a[^>]*data-attendance-navigation[^>]*>").Value;
        var back = WebUtility.HtmlDecode(Regex.Match(backTag, "href=\"([^\"]+)\"").Groups[1].Value);
        Assert.Contains("search=lab-filter", back);
        Assert.Contains("status=open", back);
        Assert.DoesNotContain("classRoomId", back);
        Assert.Equal("lab-filter", TokenValue(sheet, "Search"));
        Assert.Equal("True", TokenValue(sheet, "AllClasses"), ignoreCase: true);
        Assert.Contains("Không có buổi học phù hợp", WebUtility.HtmlDecode(await client.GetStringAsync("/Attendance?search=lab-filter&status=done")));
        var save = new Dictionary<string, string>
        {
            ["ClassRoomId"] = data.Data.Class.ClassId.ToString(), ["ClassSessionId"] = laterSessionId.ToString(),
            ["Search"] = "lab-filter", ["Status"] = "open", ["AllClasses"] = "true",
            ["__RequestVerificationToken"] = TokenValue(sheet, "__RequestVerificationToken")
        };
        for (var index = 0; index < data.Data.Class.StudentIds.Length; index++)
        {
            save[$"Students[{index}].StudentId"] = data.Data.Class.StudentIds[index].ToString();
            save[$"Students[{index}].Status"] = "P";
        }
        var saved = await client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(save));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Contains("search=lab-filter", saved.Headers.Location!.ToString());
        Assert.Contains("allClasses=True", saved.Headers.Location.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Single(Regex.Matches(await client.GetStringAsync("/Attendance?search=lab-filter&status=open"), "data-session-id="));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Attendance?status=invalid")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Attendance?search=" + new string('x', 101))).StatusCode);
    }

    [Fact]
    public async Task SentHttp_SendAndDeletePreserveFilters_AndEmptyPagesClampAfterDelete()
    {
        var data = await SeedAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.AdminEmail);
        var html = await client.GetStringAsync("/Admin/Notifications?search=Filter&audience=Class");
        var form = new Dictionary<string, string>
        {
            ["Form.RequestId"] = TokenValue(html, "Form.RequestId"), ["Form.Title"] = "Filter thông báo", ["Form.Body"] = "Nội dung",
            ["Form.Audience"] = "Class", ["Form.TargetId"] = data.Data.Class.ClassId.ToString(),
            ["search"] = "Filter", ["audience"] = "Class", ["page"] = "1", ["__RequestVerificationToken"] = TokenValue(html, "__RequestVerificationToken")
        };
        var sent = await client.PostAsync("/Admin/Notifications/Send", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
        Assert.Contains("search=Filter", sent.Headers.Location!.ToString());
        Assert.Contains("audience=Class", sent.Headers.Location.ToString());
        html = await client.GetStringAsync(sent.Headers.Location);
        var deleted = await client.PostAsync("/Admin/Notifications/Delete", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = form["Form.RequestId"], ["search"] = "Filter", ["audience"] = "Class", ["page"] = "2",
            ["__RequestVerificationToken"] = TokenValue(html, "__RequestVerificationToken")
        }));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Contains("audience=Class", deleted.Headers.Location!.ToString());
        html = await client.GetStringAsync(deleted.Headers.Location);
        Assert.Contains("Không có thông báo phù hợp", WebUtility.HtmlDecode(html));
        Assert.Contains("value=\"Filter\"", html);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Admin/Notifications?audience=invalid")).StatusCode);
    }

    private static Announcement SentMessage(int sender, string title, string audience, int? classId, int minute = 0) => new()
    {
        AnnouncementId = Guid.NewGuid(), SenderId = sender, SenderName = "Người gửi test", Title = title, Body = "Nội dung kiểm thử",
        Audience = audience, AudienceLabel = audience == "Class" ? "CLS-FILTER" : "Toàn trường", ClassId = classId, CreatedAt = Now.AddMinutes(minute)
    };

    [Fact]
    public async Task ScheduleHttp_SelectsRequestedYear_AndDisplaysOnlyOwnStoredAttendanceTime()
    {
        var data = await SeedAsync();
        await using (var db = _fixture.CreateContext())
        {
            (await db.Attendances.SingleAsync(item => item.UserId == data.Data.Class.StudentIds[0])).AttendanceTime = new(2026, 12, 5, 9, 27, 0);
            (await db.Attendances.SingleAsync(item => item.UserId == data.Data.Class.StudentIds[1])).AttendanceTime = new(2026, 12, 5, 10, 48, 0);
            db.ClassSessions.Add(new ClassSession { ClassId = data.Data.Class.ClassId, Date = new(2027, 1, 6), SlotNumber = 1, StartTime = new(7, 15), EndTime = new(9, 15), Room = "NEXT-YEAR" });
            await db.SaveChangesAsync();
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);
        var current = await client.GetStringAsync("/Student/Schedule?week=2026-12-05");
        Assert.Contains("id=\"schedule-year\"", current);
        Assert.Contains("datetime=\"2026-12-05T09:27:00\"", current);
        Assert.DoesNotContain("datetime=\"2026-12-05T10:48:00\"", current);
        var next = await client.GetStringAsync("/Student/Schedule?year=2027&week=2026-12-05");
        Assert.Contains("NEXT-YEAR", next);
        Assert.Contains("2027-01-04", next);
        Assert.DoesNotContain("datetime=\"2026-12-05T09:27:00\"", next);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Student/Schedule?year=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/Student/Schedule?year=10000")).StatusCode);
    }

    private async Task SeedFilterInboxAsync(ScreenData data)
    {
        await using var db = _fixture.CreateContext();
        for (var index = 0; index < 48; index++)
        {
            var title = index < 23 ? $"Ôn tập [100%_] {index}" : $"Thông báo khác {index}";
            DateTimeOffset? readAt = index < 23 && index % 3 == 0 ? Now : null;
            if (index % 2 == 0)
                db.StudentNotifications.Add(new StudentNotification
                {
                    EventId = Guid.NewGuid(), AssignmentId = data.Data.AssignmentId, ClassRoomId = data.Data.Class.ClassId,
                    StudentId = data.Data.Class.StudentIds[0], Kind = AssignmentNotificationKind.AssignmentCreated,
                    Title = title, DueAt = Now.AddDays(5), CreatedAt = Now.AddMinutes(index), ReadAt = readAt
                });
            else
            {
                var message = SentMessage(data.Data.Class.TeacherId, title, "Class", data.Data.Class.ClassId, index);
                db.Announcements.Add(message);
                db.AnnouncementRecipients.Add(new AnnouncementRecipient { AnnouncementId = message.AnnouncementId, StudentId = data.Data.Class.StudentIds[0], ReadAt = readAt });
            }
        }
        var deleted = SentMessage(data.AdminId, "Ôn tập [100%_] đã thu hồi", "Class", data.Data.Class.ClassId);
        deleted.DeletedAt = Now;
        db.Announcements.Add(deleted);
        db.AnnouncementRecipients.Add(new AnnouncementRecipient { AnnouncementId = deleted.AnnouncementId, StudentId = data.Data.Class.StudentIds[0] });
        await db.SaveChangesAsync();
    }
}
