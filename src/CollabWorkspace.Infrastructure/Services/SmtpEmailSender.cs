using System.Net;
using CollabWorkspace.Application.Interfaces;
using CollabWorkspace.Infrastructure.Settings;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using MailKit;
using CollabWorkspace.Application.DTOs.Email;


namespace CollabWorkspace.Infrastructure.Services;

public class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(
        IOptions<EmailSettings> emailSettings,
        ILogger<SmtpEmailSender> logger) 
    {
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    public async Task SendInvitationEmailAsync(
        WorkspaceInvitationEmail email,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var baseUrl = _emailSettings.FrontendBaseUrl?.TrimEnd('/') ?? throw new InvalidOperationException("Base URL is not configured.");
            var invitationLink = $"{baseUrl}/invite/accept?invId={Uri.EscapeDataString(email.InvitationId.ToString())}&token={Uri.EscapeDataString(email.RawToken)}";
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_emailSettings.FromName, _emailSettings.FromEmail));
            message.To.Add(MailboxAddress.Parse(email.ToEmail));
            
            var sanitizedSubjectWorkspace = email.WorkspaceName.Replace("\r", string.Empty).Replace("\n", string.Empty);
            message.Subject = $"You've been invited to join {sanitizedSubjectWorkspace}";

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = BuildInvitationEmailHtml(email.WorkspaceName, email.InvitedByName ?? "Someone", invitationLink),
                TextBody = BuildInvitationEmailText(email.WorkspaceName, email.InvitedByName ?? "Someone", invitationLink)
            };
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();

            var secureSocketOptions = _emailSettings.EnableSsl
                ? SecureSocketOptions.Auto
                : SecureSocketOptions.None;

            await client.ConnectAsync(
                _emailSettings.SmtpHost,
                _emailSettings.SmtpPort,
                secureSocketOptions,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(_emailSettings.SmtpUsername))
            {
                var password = _emailSettings.SmtpPassword.Replace(" ", string.Empty);
                await client.AuthenticateAsync(
                    _emailSettings.SmtpUsername,
                    password,
                    cancellationToken);
            }

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger.LogInformation(
                "Invitation email sent successfully to {Email} for workspace {Workspace}",
                email.ToEmail,
                email.WorkspaceName);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to send invitation email to {Email} for workspace {Workspace}",
                email.ToEmail,
                email.WorkspaceName);
            throw;
                
        }
    }

    private static string BuildInvitationEmailText(
        string workspaceName,
        string invitedByName,
        string invitationLink)
    {
        return $"""
            You're Invited!

            {invitedByName} has invited you to join the workspace "{workspaceName}".

            Accept your invitation using the link below:
            {invitationLink}

            This invitation will expire in 7 days.

            If you didn't expect this invitation, you can safely ignore this email.
            """;
    }

    private static string BuildInvitationEmailHtml(
        string workspaceName,
        string invitedByName,
        string invitationLink)
    {
        var safeWorkspace = WebUtility.HtmlEncode(workspaceName);
        var safeInviter = WebUtility.HtmlEncode(invitedByName);
        var safeLink = WebUtility.HtmlEncode(invitationLink);

        return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <style>
        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
        .button {{ display: inline-block; padding: 12px 24px; background-color: #007bff; color: #ffffff !important; text-decoration: none; border-radius: 5px; margin: 20px 0; }}
        .footer {{ margin-top: 30px; font-size: 12px; color: #666; }}
    </style>
</head>
<body>
    <div class='container'>
        <h2>You're Invited!</h2>
        <p><strong>{safeInviter}</strong> has invited you to join the workspace <strong>{safeWorkspace}</strong>.</p>
        <p>Click the button below to accept the invitation:</p>
        <a href='{safeLink}' class='button'>Accept Invitation</a>
        <p>Or copy and paste this link into your browser:</p>
        <p style='word-break: break-all; font-size: 12px;'>{safeLink}</p>
        <p>This invitation will expire in 7 days.</p>
        <div class='footer'>
            <p>If you didn't expect this invitation, you can safely ignore this email.</p>
        </div>
    </div>
</body>
</html>";
    }
}
