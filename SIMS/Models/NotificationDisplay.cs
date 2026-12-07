namespace SIMS.Models;

public static class NotificationDisplay
{
    public static string RelativeTime(DateTimeOffset value)
    {
        var age = DateTimeOffset.UtcNow - value;
        if (age < TimeSpan.Zero || age.TotalDays >= 30) return value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm");
        if (age.TotalDays >= 1) return $"{(int)age.TotalDays} ngày trước";
        if (age.TotalHours >= 1) return $"{(int)age.TotalHours} giờ trước";
        if (age.TotalMinutes >= 1) return $"{(int)age.TotalMinutes} phút trước";
        return "Vừa xong";
    }
}
