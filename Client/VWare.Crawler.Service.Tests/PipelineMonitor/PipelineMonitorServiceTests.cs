using System.Reflection;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using VWare.Crawler.Service.Core.AI;
using VWare.Crawler.Service.Core.AI.PipelineMonitor;
using Xunit;

namespace VWare.Crawler.Service.Tests.PipelineMonitor;

/// <summary>
/// Unit tests for PipelineMonitorService.
/// </summary>
public class PipelineMonitorServiceTests
{
    private readonly Mock<IGapGptClient> _mockGapGpt;
    private readonly Mock<IServiceScopeFactory> _mockScopeFactory;
    private readonly Mock<ILogger<PipelineMonitorService>> _mockLogger;

    public PipelineMonitorServiceTests()
    {
        _mockGapGpt = new Mock<IGapGptClient>();
        _mockScopeFactory = new Mock<IServiceScopeFactory>();
        _mockLogger = new Mock<ILogger<PipelineMonitorService>>();
    }

    private PipelineMonitorService CreateService(
        bool enabled = true,
        bool gapGptConfigured = true,
        int timeoutSeconds = 30,
        IServiceScopeFactory? scopeFactory = null)
    {
        _mockGapGpt.Setup(g => g.IsConfigured).Returns(gapGptConfigured);

        var options = Options.Create(new PipelineMonitorOptions
        {
            Enabled = enabled,
            AnalysisTimeoutSeconds = timeoutSeconds,
            SampleSize = 5,
            MaxLogLinesToAnalyze = 50,
            AnalysisHistoryPath = Path.Combine(Path.GetTempPath(), $"test-pipeline-{Guid.NewGuid():N}"),
            PersistAnalysisResults = false
        });

        return new PipelineMonitorService(
            _mockGapGpt.Object,
            scopeFactory ?? _mockScopeFactory.Object,
            options,
            _mockLogger.Object);
    }

    #region IsConfigured Tests

    [Fact]
    public void IsConfigured_WhenDisabled_ReturnsFalse()
    {
        // Arrange
        var service = CreateService(enabled: false, gapGptConfigured: true);

        // Act & Assert
        service.IsConfigured.Should().BeFalse();
    }

    [Fact]
    public void IsConfigured_WhenGapGptNotConfigured_ReturnsFalse()
    {
        // Arrange
        var service = CreateService(enabled: true, gapGptConfigured: false);

        // Act & Assert
        service.IsConfigured.Should().BeFalse();
    }

    [Fact]
    public void IsConfigured_WhenEnabledAndGapGptConfigured_ReturnsTrue()
    {
        // Arrange
        var service = CreateService(enabled: true, gapGptConfigured: true);

        // Act & Assert
        service.IsConfigured.Should().BeTrue();
    }

    #endregion

    #region ParseAiResponse Tests

    private static AiAnalysisResponse InvokeParseAiResponse(string response)
    {
        var method = typeof(PipelineMonitorService)
            .GetMethod("ParseAiResponse", BindingFlags.NonPublic | BindingFlags.Static);

        return (AiAnalysisResponse)method!.Invoke(null, [response])!;
    }

    [Fact]
    public void ParseAiResponse_WithValidJson_ReturnsCorrectObject()
    {
        // Arrange
        var json = """
            {
                "health_status": "healthy",
                "summary": "پایپلاین سالم است",
                "issues": [
                    {
                        "severity": "low",
                        "stage": "Crawl",
                        "title": "Slow crawl",
                        "description": "Crawler is slower than usual"
                    }
                ],
                "recommendations": ["Increase batch size"],
                "metrics": {
                    "overall_success_rate": 0.95,
                    "crawl_success_rate": 0.98,
                    "calculator_success_rate": 0.92,
                    "update_success_rate": 0.90,
                    "total_errors": 3,
                    "total_warnings": 7
                }
            }
            """;

        // Act
        var result = InvokeParseAiResponse(json);

        // Assert
        result.HealthStatus.Should().Be("healthy");
        result.Summary.Should().Contain("سالم");
        result.Issues.Should().HaveCount(1);
        result.Issues[0].Severity.Should().Be("low");
        result.Issues[0].Stage.Should().Be("Crawl");
        result.Recommendations.Should().HaveCount(1);
        result.Metrics.Should().NotBeNull();
        result.Metrics!.OverallSuccessRate.Should().Be(0.95);
        result.Metrics.TotalErrors.Should().Be(3);
    }

    [Fact]
    public void ParseAiResponse_WithInvalidJson_ReturnsFallbackResponse()
    {
        // Arrange
        var invalidResponse = "This is not JSON at all. The pipeline is healthy.";

        // Act
        var result = InvokeParseAiResponse(invalidResponse);

        // Assert
        result.Should().NotBeNull();
        result.Summary.Should().Contain("This is not JSON");
    }

    [Fact]
    public void ParseAiResponse_WithMarkdownCodeBlock_ExtractsJson()
    {
        // Arrange
        var markdownResponse = """
            Here is my analysis:

            ```json
            {
                "health_status": "warning",
                "summary": "مشکلاتی شناسایی شد",
                "issues": [],
                "recommendations": ["Check crawler logs"]
            }
            ```

            Let me know if you need more details.
            """;

        // Act
        var result = InvokeParseAiResponse(markdownResponse);

        // Assert
        result.HealthStatus.Should().Be("warning");
        result.Summary.Should().Contain("مشکلاتی");
        result.Recommendations.Should().Contain("Check crawler logs");
    }

    #endregion

    #region MaskSensitiveData Tests

    private static string InvokeMaskSensitiveData(string input)
    {
        var method = typeof(PipelineMonitorService)
            .GetMethod("MaskSensitiveData", BindingFlags.NonPublic | BindingFlags.Static);

        return (string)method!.Invoke(null, [input])!;
    }

    [Fact]
    public void MaskSensitiveData_MasksApiKeys()
    {
        // Arrange
        var input = "Authorization: Bearer sk-qxXOgI0mZabc123def456";

        // Act
        var result = InvokeMaskSensitiveData(input);

        // Assert
        result.Should().Contain("sk-***");
        result.Should().NotContain("qxXOgI0mZabc123def456");
    }

    [Fact]
    public void MaskSensitiveData_MasksConnectionStrings()
    {
        // Arrange
        var input = "Connection: Server=db-server.local;Database=VWare;User Id=admin;Password=secret123;";

        // Act
        var result = InvokeMaskSensitiveData(input);

        // Assert
        result.Should().Contain("[CONNECTION_STRING]");
        result.Should().NotContain("secret123");
    }

    [Fact]
    public void MaskSensitiveData_MasksJwtTokens()
    {
        // Arrange - JWT tokens start with eyJ
        var input = "Token: eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U";

        // Act
        var result = InvokeMaskSensitiveData(input);

        // Assert
        result.Should().Contain("[JWT_TOKEN]");
        result.Should().NotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9");
    }

    [Fact]
    public void MaskSensitiveData_MasksPhoneNumbers()
    {
        // Arrange - Iranian phone numbers (09xxxxxxxxx)
        var input = "Contact: 09123456789";

        // Act
        var result = InvokeMaskSensitiveData(input);

        // Assert
        result.Should().NotBe(input);
        result.Should().Contain("0912");  // First 4 digits preserved
        result.Should().Contain("***");   // Middle masked
        result.Should().NotContain("09123456789");  // Full number not present
    }

    [Fact]
    public void MaskSensitiveData_PreservesNonSensitiveData()
    {
        // Arrange
        var input = "Pipeline analysis: 50 items processed, 3 failures in Crawl stage.";

        // Act
        var result = InvokeMaskSensitiveData(input);

        // Assert
        result.Should().Be(input);
    }

    #endregion

    #region GetCurrentStatusAsync Tests

    [Fact]
    public async Task GetCurrentStatusAsync_WhenDbFails_ReturnsUnknownWithAlert()
    {
        // Arrange - make scope factory throw to simulate DB failure
        var mockScopeFactory = new Mock<IServiceScopeFactory>();
        mockScopeFactory
            .Setup(f => f.CreateScope())
            .Throws(new InvalidOperationException("Database connection failed"));

        var service = CreateService(scopeFactory: mockScopeFactory.Object);

        // Act
        var result = await service.GetCurrentStatusAsync();

        // Assert
        result.OverallHealth.Should().Be(PipelineHealthStatus.Unknown);
        result.ActiveAlerts.Should().NotBeEmpty();
        result.ActiveAlerts.Should().Contain(a => a.Contains("Failed"));
    }

    #endregion

    #region ParseHealthStatus Tests

    private static PipelineHealthStatus InvokeParseHealthStatus(string status)
    {
        var method = typeof(PipelineMonitorService)
            .GetMethod("ParseHealthStatus", BindingFlags.NonPublic | BindingFlags.Static);

        return (PipelineHealthStatus)method!.Invoke(null, [status])!;
    }

    [Theory]
    [InlineData("healthy", PipelineHealthStatus.Healthy)]
    [InlineData("warning", PipelineHealthStatus.Warning)]
    [InlineData("critical", PipelineHealthStatus.Critical)]
    [InlineData("HEALTHY", PipelineHealthStatus.Healthy)]
    [InlineData("unknown", PipelineHealthStatus.Unknown)]
    [InlineData("invalid", PipelineHealthStatus.Unknown)]
    [InlineData("", PipelineHealthStatus.Unknown)]
    public void ParseHealthStatus_MapsCorrectly(string input, PipelineHealthStatus expected)
    {
        // Act
        var result = InvokeParseHealthStatus(input);

        // Assert
        result.Should().Be(expected);
    }

    #endregion
}
