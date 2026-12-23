using System.Security.Cryptography;
using System.Text;

namespace InsightHub.Infrastructure.Services;

/// <summary>
/// Ties a JWT to the user's current security stamp, so that changing the stamp ends all earlier tokens.
/// The token carries a hash because Identity uses the stamp itself as a secret.
/// </summary>
public static class TokenStamp
{
    public const string ClaimType = "stamp";

    public static string Hash(string securityStamp) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(securityStamp)));
}
