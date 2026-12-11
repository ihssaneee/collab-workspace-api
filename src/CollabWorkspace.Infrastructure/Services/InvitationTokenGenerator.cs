using CollabWorkspace.Application.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace CollabWorkspace.Infrastructure.Services;

public class InvitationTokenGenerator : IInvitationTokenGenerator
{
    public string GenerateRawToken()
    {

        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)                                                                                              
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }

    public string HashToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(rawToken);
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToBase64String(bytes);
    }


    public bool VerifyToken(string rawToken, string storedHash)
    {
        if (string.IsNullOrEmpty(rawToken) || string.IsNullOrEmpty(storedHash))
            return false;

        string computedHash = HashToken(rawToken);

        byte[] computedBytes = Encoding.UTF8.GetBytes(computedHash);
        byte[] storedBytes = Encoding.UTF8.GetBytes(storedHash);

        return CryptographicOperations.FixedTimeEquals(computedBytes, storedBytes);
    }
}