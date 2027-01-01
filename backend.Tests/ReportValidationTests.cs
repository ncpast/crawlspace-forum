using Backend.Dtos;
using Backend.Endpoints;
using Backend.Models;
using Xunit;

namespace Backend.Tests;

public class ReportValidationTests
{
    [Fact]
    public void ValidateCreateRequest_NullBody_ReturnsError()
    {
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(null);

        Assert.Null(reason);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateCreateRequest_NeitherId_ReturnsError()
    {
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(
            new CreateReportRequest(null, null, "spam"));

        Assert.Null(reason);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateCreateRequest_BothIds_ReturnsError()
    {
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(
            new CreateReportRequest(1, 2, "spam"));

        Assert.Null(reason);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateCreateRequest_EmptyOrWhitespaceReason_ReturnsError(string? input)
    {
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(
            new CreateReportRequest(1, null, input));

        Assert.Null(reason);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateCreateRequest_ReasonExceeding500Chars_ReturnsError()
    {
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(
            new CreateReportRequest(1, null, new string('r', 501)));

        Assert.Null(reason);
        Assert.NotNull(error);
        Assert.Contains("500", error);
    }

    [Fact]
    public void ValidateCreateRequest_ValidPostIdWith500CharReason_Succeeds()
    {
        var text = new string('r', 500);
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(
            new CreateReportRequest(42, null, text));

        Assert.Null(error);
        Assert.Equal(text, reason);
    }

    [Fact]
    public void ValidateCreateRequest_ValidReplyIdWithPaddedReason_TrimsReason()
    {
        var (reason, error) = ReportEndpoints.ValidateCreateRequest(
            new CreateReportRequest(null, 99, "  off-topic spam  "));

        Assert.Null(error);
        Assert.Equal("off-topic spam", reason);
    }

    [Theory]
    [InlineData(null, ReportStatus.Open)]
    [InlineData("", ReportStatus.Open)]
    [InlineData("   ", ReportStatus.Open)]
    [InlineData("open", ReportStatus.Open)]
    [InlineData("Open", ReportStatus.Open)]
    [InlineData("Resolved", ReportStatus.Resolved)]
    [InlineData("dismissed", ReportStatus.Dismissed)]
    public void TryParseStatus_ValidInputs_ReturnsExpectedStatus(string? raw, ReportStatus expected)
    {
        var ok = ReportEndpoints.TryParseStatus(raw, out var actual);

        Assert.True(ok);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Invalid")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    public void TryParseStatus_InvalidInputs_ReturnsFalse(string raw)
    {
        var ok = ReportEndpoints.TryParseStatus(raw, out _);

        Assert.False(ok);
    }
}
