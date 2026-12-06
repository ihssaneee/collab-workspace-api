using System.ComponentModel.DataAnnotations;
using CollabWorkspace.Domain.Enums;
namespace CollabWorkspace.Api.DTOs.WorkspaceInvitation
{
    public sealed record SendInvitationRequest(
        [param: Required(AllowEmptyStrings = false, ErrorMessage = "Invited user email cannot be empty.")]
        [param: EmailAddress(ErrorMessage = "Invalid email address format.")]
        string InvitedUserEmail,

        [param: Required(ErrorMessage = "Role is required.")]
        WorkspaceRole Role
    );
}