using CollabWorkspace.Domain.Enums;

namespace CollabWorkspace.Domain.Entities;

public class WorkspaceInvitation
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid InvitedById { get; set; }
    public string InvitedEmail { get; set; } = string.Empty;
    public WorkspaceRole Role { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RespondedAt { get; set; }

  
    public Workspace Workspace { get; set; } = null!;
    
    public bool IsExpired => Status == InvitationStatus.Pending && DateTime.UtcNow > ExpiresAt;
}