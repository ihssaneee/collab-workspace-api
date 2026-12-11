using CollabWorkspace.Application.DTOs.Email;

namespace CollabWorkspace.Application.Interfaces;

public interface IEmailSender
{
    Task SendInvitationEmailAsync(
        WorkspaceInvitationEmail email,
        CancellationToken cancellationToken = default);
}