
namespace CollabWorkspace.Application.DTOs.Email;

public sealed record WorkspaceInvitationEmail(
    string ToEmail,
    string WorkspaceName,
    string? InvitedByName,
    Guid InvitationId,
    string RawToken,
    DateTime ExpiresAt
);