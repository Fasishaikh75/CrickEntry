namespace RegLink.Application.Services;

public interface IIpHasher
{
    string Hash(string? rawIpAddress);
}
