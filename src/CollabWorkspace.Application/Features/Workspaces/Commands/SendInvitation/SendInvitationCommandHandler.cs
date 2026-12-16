using CollabWorkspace.Application.Features.Workspaces.Commands.SendInvitation;
using CollabWorkspace.Application.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CollabWorkspace.Domain.Enums;
using CollabWorkspace.Domain.Entities;
using CollabWorkspace.Application.DTOs.Email;
using CollabWorkspace.Domain.Exceptions;
using System.Text.Json;
namespace CollabWorkspace.Application.features.Workspaces.Commands.SendInvitation
{
    public class SendInvitationCommandHandler : IRequestHandler<SendInvitationCommand, Guid>
    {
        private readonly ICollabWorkspaceDbContext _dbContext;
        private readonly IUserService _userService;

        private readonly IInvitationTokenGenerator _invitationTokenGenerator;

        private readonly IEmailSender _emailSender;

        public SendInvitationCommandHandler(ICollabWorkspaceDbContext dbContext, IUserService userService, IInvitationTokenGenerator invitationTokenGenerator, IEmailSender emailSender)
        {
            _dbContext = dbContext;
            _userService = userService;
            _invitationTokenGenerator = invitationTokenGenerator;
            _emailSender = emailSender;
        }

        public async Task<Guid> Handle(SendInvitationCommand request, CancellationToken cancellationToken)
        {
            var normalizedEmail = request.InvitedUserEmail.Trim().ToUpperInvariant();

            var workspace = await _dbContext.Workspaces
                .FirstOrDefaultAsync(w => w.Id == request.WorkspaceId && w.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("Workspace not found.");

            if (workspace.OwnerId != request.InvitationSenderId)
            {
                throw new UnauthorizedAccessException("Only the workspace owner can send invitations.");
            }

            var senderDetails = await _userService.GetUserDetailsByIdAsync(request.InvitationSenderId, cancellationToken)
                ?? throw new InvalidOperationException("Sender not found.");


            if (senderDetails?.Email?.Trim().ToUpperInvariant() == normalizedEmail)
            {
                throw new BusinessRuleException("You cannot invite yourself to the workspace.");
            }
            var receiverDetails = await _userService.GetUserDetailsByEmailAsync(normalizedEmail, cancellationToken);

            if (receiverDetails != null)
            {

                var isAlreadyMember = await _dbContext.WorkspaceMembers
                    .AnyAsync(m => m.WorkspaceId == request.WorkspaceId && m.UserId == receiverDetails.Id, cancellationToken);

                if (isAlreadyMember)
                {
                    throw new BusinessRuleException("The user is already a member of the workspace.");
                }
            }

            var now = DateTime.UtcNow;
           await _dbContext.WorkspaceInvitations
                .Where(i => i.WorkspaceId == request.WorkspaceId
                            && i.InvitedEmail == normalizedEmail
                            && i.Status == InvitationStatus.Pending
                            && i.ExpiresAt <= now)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(i => i.Status, InvitationStatus.Expired),
                            cancellationToken
                        );

           if( await _dbContext.WorkspaceInvitations
                  .AnyAsync(i => i.WorkspaceId == request.WorkspaceId
                  && i.InvitedEmail == normalizedEmail
                  && i.Status == InvitationStatus.Pending, cancellationToken))

          
            {
                throw new BusinessRuleException("An active pending invitation already exists for this email.");
            }

            var rawToken = _invitationTokenGenerator.GenerateRawToken();
            var tokenHash = _invitationTokenGenerator.HashToken(rawToken);

            var invitation = new WorkspaceInvitation
            {
                Id = Guid.NewGuid(),
                InvitedById = request.InvitationSenderId,
                Role = request.Role,
                Status = InvitationStatus.Pending,
                WorkspaceId = request.WorkspaceId,
                InvitedEmail = normalizedEmail,
                TokenHash = tokenHash,
                CreatedAt = now,
                ExpiresAt = now.AddDays(7)
            };



          
             var emailData = new WorkspaceInvitationEmail
            (
                ToEmail: normalizedEmail,
                WorkspaceName: workspace.Name,
                InvitedByName: senderDetails?.Name ?? "Someone",
                InvitationId: invitation.Id,
                RawToken: rawToken,
                ExpiresAt: invitation.ExpiresAt
        );

        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = "InvitationEmail",
            Payload = JsonSerializer.Serialize(emailData),
            CreatedAt = now,
            Status = OutboxMessageStatus.Pending
        };
               
           
            _dbContext.WorkspaceInvitations.Add(invitation);
            _dbContext.OutboxMessages.Add(outboxMessage);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // 
            throw new BusinessRuleException("An active pending invitation already exists for this email.");
        }

            return invitation.Id;
        }

    }
}