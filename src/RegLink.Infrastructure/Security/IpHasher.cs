using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Services;

namespace RegLink.Infrastructure.Security;

public sealed class IpHasher(IOptions<SecurityOptions> options) : IIpHasher
{
    private readonly string _salt = options.Value.IpHashSalt;

    public string Hash(string? rawIpAddress)
    {
        var ip = string.IsNullOrWhiteSpace(rawIpAddress) ? "unknown" : rawIpAddress.Trim();
        var keyBytes = Encoding.UTF8.GetBytes(_salt);
        var dataBytes = Encoding.UTF8.GetBytes(ip);
        var hash = HMACSHA256.HashData(keyBytes, dataBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
