using CollabWorkspace.Application.DTOs.Workspace;
using MediatR;
using CollabWorkspace.Domain.Enums;

namespace CollabWorkspace.Application.Features.Workspaces.Commands.SendInvitation;

public record SendInvitationCommand(
    Guid WorkspaceId,
    string InvitedUserEmail,
    Guid InvitationSenderId,
    WorkspaceRole Role
) : IRequest<Guid>;