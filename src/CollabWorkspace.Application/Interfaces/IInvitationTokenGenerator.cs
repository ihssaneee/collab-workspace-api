namespace CollabWorkspace.Application.Interfaces;

public interface IInvitationTokenGenerator
{
    string GenerateRawToken();
    string HashToken(string rawToken);
    bool VerifyToken(string rawToken, string storedHash);
}