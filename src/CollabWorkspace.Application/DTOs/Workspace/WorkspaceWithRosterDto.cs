using CollabWorkspace.Application.DTOs.WorkspaceMember;

namespace CollabWorkspace.Application.DTOs.Workspace;

public record WorkspaceWithRosterDto(
    Guid Id,
    string Name,
    Guid OwnerId,
    string CurrentUserRole,
    IReadOnlyList<MemberNicknameDto> Members,
    int TotalMembers,
    DateTime CreatedAt,
    DateTime UpdatedAt
);