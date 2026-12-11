using CollabWorkspace.Domain.Entities;
using CollabWorkspace.Domain.Enums;
using FluentValidation;

namespace CollabWorkspace.Application.Features.Workspaces.Commands.SendInvitation;

public class SendInvitationCommandValidator : AbstractValidator<SendInvitationCommand>
{
    public SendInvitationCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.InvitedUserEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.Role)
            .IsInEnum()
            .Must(role => role == WorkspaceRole.Editor || role == WorkspaceRole.Member)
            .WithMessage("Can only invite as Editor or Viewer. Owner role cannot be invited.");
    }
}