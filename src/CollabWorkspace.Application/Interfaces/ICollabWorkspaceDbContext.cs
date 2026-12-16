using CollabWorkspace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
namespace CollabWorkspace.Application.Interfaces
{
    public interface ICollabWorkspaceDbContext
    {
        DbSet<Workspace> Workspaces { get; }
        DbSet<WorkspaceMember> WorkspaceMembers { get; }
        DbSet<Document> Documents { get; }
        DbSet<DocumentBlock> DocumentBlocks { get; }
        DbSet<WorkspaceInvitation> WorkspaceInvitations { get; }

        DbSet<OutboxMessage> OutboxMessages { get; }

         DatabaseFacade Database { get; }
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

        




    }
}