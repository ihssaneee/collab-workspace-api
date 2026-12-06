namespace CollabWorkspace.Application.DTOs.User;
public sealed record UserDetailsDto(
    Guid Id,
    string? Name,
    string? Email
);