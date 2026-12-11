using CollabWorkspace.Application.DTOs.User;

namespace CollabWorkspace.Application.Interfaces
{
    public interface IUserService
    {
        Task<string?> GetUserNameAsync(Guid userId, CancellationToken cancellationToken);
        Task<IReadOnlyDictionary<Guid, string?>> GetUserNamesAsync(
            IEnumerable<Guid> userIds,
            CancellationToken cancellationToken = default);
        Task<UserDetailsDto?> GetUserDetailsByIdAsync(Guid userId, CancellationToken cancellationToken);
        Task<UserDetailsDto?> GetUserDetailsByEmailAsync(string email, CancellationToken cancellationToken);
    }
}