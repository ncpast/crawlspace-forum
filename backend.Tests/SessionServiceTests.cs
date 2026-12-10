using Backend.Services;
using Xunit;

namespace Backend.Tests;

public class SessionServiceTests
{
    [Fact]
    public void GenerateToken_ProducesUniqueTokens()
    {
        var service = new SessionService();

        var token1 = service.GenerateToken();
        var token2 = service.GenerateToken();

        Assert.NotEqual(token1, token2);
        Assert.Equal(64, token1.Length);
        Assert.Equal(64, token2.Length);
    }

    [Fact]
    public void HashToken_ProducesConsistentHash()
    {
        var service = new SessionService();

        var token = service.GenerateToken();

        var hash1 = service.HashToken(token);
        var hash2 = service.HashToken(token);

        Assert.Equal(hash1, hash2);
        Assert.NotEqual(token, hash1);
    }
}