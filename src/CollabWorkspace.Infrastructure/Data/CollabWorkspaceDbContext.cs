using CollabWorkspace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using CollabWorkspace.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using CollabWorkspace.Infrastructure.Authentication;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using CollabWorkspace.Application.Interfaces;

namespace CollabWorkspace.Infrastructure.Data
{
   public class CollabWorkspaceDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, ICollabWorkspaceDbContext
    {
        public CollabWorkspaceDbContext(DbContextOptions<CollabWorkspaceDbContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(CollabWorkspaceDbContext).Assembly);
            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(u => u.NormalizedEmail)
                .IsUnique();

            base.OnModelCreating(modelBuilder);
            
        }
        public DbSet<Workspace> Workspaces => Set<Workspace>();
        public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<DocumentBlock> DocumentBlocks => Set<DocumentBlock>();

        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

        public DbSet<WorkspaceInvitation> WorkspaceInvitations => Set<WorkspaceInvitation>();

        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    }
}