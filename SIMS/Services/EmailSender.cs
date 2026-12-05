using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

public class EmailSender : IEmailSender
{
    private readonly SmtpOptions _opt;
    private readonly ILogger<EmailSender> _log;

    public EmailSender(IOptions<SmtpOptions> opt, ILogger<EmailSender> log)
    {
        _opt = opt.Value;
        _log = log;
    }

    public bool IsConfigured => _opt.Enabled;

    public async Task<bool> SendAsync(string toEmail, string subject, string htmlBody)
    {
        if (!_opt.Enabled)
        {
            _log.LogWarning("SMTP chưa cấu hình — email tới {To} không được gửi (chế độ dev).", toEmail);
            return false;
        }

        using var msg = new MailMessage
        {
            From = new MailAddress(_opt.From, _opt.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        msg.To.Add(toEmail);

        using var client = new SmtpClient(_opt.Host, _opt.Port)
        {
            Credentials = new NetworkCredential(_opt.User, _opt.Password),
            EnableSsl = true
        };
        await client.SendMailAsync(msg);
        return true;
    }
}
