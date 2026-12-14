using Backend.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Backend.Tests;

public class SessionSettingsTests
{
    private static IConfiguration CreateConfiguration(int days)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:SessionLifetimeDays"] = days.ToString()
            })
            .Build();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(31)]
    public void InvalidLifetime_ThrowsException(int days)
    {
        var configuration = CreateConfiguration(days);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => SessionSettings.GetLifetimeDays(configuration));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(14)]
    [InlineData(30)]
    public void ValidLifetime_ReturnsConfiguredValue(int days)
    {
        var configuration = CreateConfiguration(days);

        var result = SessionSettings.GetLifetimeDays(configuration);

        Assert.Equal(days, result);
    }

    [Fact]
    public void MissingLifetime_UsesThirtyDayDefault()
    {
        var configuration = new ConfigurationBuilder().Build();

        var result = SessionSettings.GetLifetimeDays(configuration);

        Assert.Equal(30, result);
    }
}