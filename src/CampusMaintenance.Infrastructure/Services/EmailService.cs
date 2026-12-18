using System.Net;
using System.Net.Mail;
using CampusMaintenance.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CampusMaintenance.Infrastructure.Services;

public sealed class EmailService : IMaintenanceEmailNotifier
{
    private readonly string? _host;
    private readonly int _port;
    private readonly string? _userName;
    private readonly string? _password;
    private readonly string? _from;
    private readonly bool _enableSsl;
    private readonly bool _logOnlyMode;
    private readonly ILogger<EmailService>? _logger;

    public EmailService(IConfiguration configuration, ILogger<EmailService>? logger = null)
    {
        _logger = logger;
        var section = configuration.GetSection("Email");
        _host = section["SmtpHost"];
        _port = int.TryParse(section["SmtpPort"], out var port) ? port : 587;
        _userName = section["UserName"];
        _password = section["Password"];
        _from = section["From"];
        _enableSsl = !bool.TryParse(section["EnableSsl"], out var enableSsl) || enableSsl;
        _logOnlyMode = bool.TryParse(section["LogOnlyMode"], out var logOnly) && logOnly;
    }

    public bool IsConfigured => _logOnlyMode || (!string.IsNullOrWhiteSpace(_host) && !string.IsNullOrWhiteSpace(_from));

    public async Task NotifyStatusUpdateAsync(
        string? recipientEmail,
        string recipientName,
        string ticketCode,
        string roomLabel,
        string statusLabel,
        string? detailNote,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recipientEmail) || !IsConfigured)
            return;

        if (_logOnlyMode)
        {
            _logger?.LogInformation(
                "LogOnlyMode email notification: Ticket {TicketCode} ({RoomLabel}) -> {StatusLabel} for {Email}. Note: {Note}",
                ticketCode, roomLabel, statusLabel, recipientEmail, detailNote ?? "-");
            return;
        }

        try
        {
            using var message = new MailMessage(_from!, recipientEmail)
            {
                Subject = $"[ICTU Campus Maintenance] Cập nhật phiếu {ticketCode}: {statusLabel}",
                Body =
                    $"Xin chào {recipientName},\r\n\r\n" +
                    $"Phiếu báo hỏng {ticketCode} tại {roomLabel} đã được cập nhật trạng thái: {statusLabel}.\r\n" +
                    (string.IsNullOrWhiteSpace(detailNote) ? string.Empty : $"Ghi chú: {detailNote}\r\n") +
                    "\r\nBạn có thể mở hệ thống Campus Maintenance Requests để theo dõi chi tiết tiến độ.\r\n" +
                    "Trân trọng,\r\nBộ phận Điều phối Cơ sở vật chất ICTU",
                IsBodyHtml = false
            };

            using var client = new SmtpClient(_host!, _port)
            {
                EnableSsl = _enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = string.IsNullOrWhiteSpace(_userName),
                Credentials = string.IsNullOrWhiteSpace(_userName)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(_userName, _password)
            };
            await client.SendMailAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            // Email failure must never break persisted maintenance state transitions.
            _logger?.LogWarning(ex, "Failed to send status email for ticket {TicketCode} to {Email}.", ticketCode, recipientEmail);
        }
    }
}
