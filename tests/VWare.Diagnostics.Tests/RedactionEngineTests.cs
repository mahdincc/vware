using VWare.Diagnostics.Redaction;
using Xunit;

namespace VWare.Diagnostics.Tests;

public class RedactionEngineTests
{
    [Theory]
    [InlineData("Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U",
                "Bearer [REDACTED]")]
    [InlineData("bearer token123456789012345678901234567890",
                "Bearer [REDACTED]")]
    public void RedactSecrets_ShouldRedactBearerTokens(string input, string expected)
    {
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void RedactSecrets_ShouldRedactAuthorizationHeader()
    {
        var input = "Authorization: Bearer abc123xyz456";
        var result = RedactionEngine.RedactSecrets(input);
        // Both Authorization pattern and Bearer pattern will match
        Assert.Contains("[REDACTED]", result);
        Assert.DoesNotContain("abc123xyz456", result);
    }

    [Theory]
    [InlineData("token=abcdefghij1234567890123456789012345",
                "token=[REDACTED]")]
    [InlineData("Token: abcdefghij12345678901234567890",
                "token=[REDACTED]")]
    public void RedactSecrets_ShouldRedactLongTokenPatterns(string input, string expected)
    {
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("api_key=myapikey12345678901234567890",
                "api_key=[REDACTED]")]
    [InlineData("apikey=abcd1234567890",
                "api_key=[REDACTED]")]
    [InlineData("api-key: secret12345678901234567890",
                "api_key=[REDACTED]")]
    public void RedactSecrets_ShouldRedactApiKeys(string input, string expected)
    {
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("SNAPPSHOP_TOKEN=eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.abc",
                "SNAPPSHOP_TOKEN=[REDACTED]")]
    [InlineData("snappshop_token: secret123",
                "SNAPPSHOP_TOKEN=[REDACTED]")]
    public void RedactSecrets_ShouldRedactSnappShopToken(string input, string expected)
    {
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void RedactSecrets_ShouldRedactPasswords()
    {
        var result1 = RedactionEngine.RedactSecrets("password=mysecretpassword123");
        Assert.Contains("[REDACTED]", result1);
        Assert.DoesNotContain("mysecretpassword123", result1);

        var result2 = RedactionEngine.RedactSecrets("Password: secret123");
        Assert.Contains("[REDACTED]", result2);
        Assert.DoesNotContain("secret123", result2);
    }

    [Theory]
    [InlineData("Server=localhost;Database=VWare;Password=secret123;User=admin",
                "Server=localhost;Database=VWare;Password=[REDACTED];User=admin")]
    public void RedactSecrets_ShouldRedactConnectionStringPasswords(string input, string expected)
    {
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("eyJhbGciOiJSUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiYWRtaW4iOnRydWV9.EkN-DOsnsuRjRO6BxXemmJDm3HbxrbRzXglbN2S4sOkopdU4IsDxTI8jO19W_A4K8ZPJijNLis4EZsHeY559a4DFOd50_OqgHGuERTqYZyuhtF39yxJPAjUESwxk2J5k_4zM3O-vtd1Ghyo4IbqKKSy6J9mTniYJPenn5-HIirE",
                "[JWT_REDACTED]")]
    public void RedactSecrets_ShouldRedactJwtTokens(string input, string expected)
    {
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void RedactSecrets_ShouldNotModifyNormalText()
    {
        var input = "This is a normal log message without any secrets.";
        var result = RedactionEngine.RedactSecrets(input);
        Assert.Equal(input, result);
    }

    [Fact]
    public void RedactSecrets_ShouldHandleNullAndEmpty()
    {
        Assert.Equal(string.Empty, RedactionEngine.RedactSecrets(null));
        Assert.Equal(string.Empty, RedactionEngine.RedactSecrets(string.Empty));
    }

    [Theory]
    [InlineData("https://api.example.com/products?token=secret123&page=1",
                "https://api.example.com/products")]
    [InlineData("https://example.com/path/to/resource",
                "https://example.com/path/to/resource")]
    public void RedactUrl_ShouldRemoveQueryStrings(string input, string expected)
    {
        var result = RedactionEngine.RedactUrl(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void RedactUrl_ShouldHandleInvalidUrls()
    {
        Assert.Equal("[invalid-url]", RedactionEngine.RedactUrl("not-a-valid-url"));
        Assert.Equal("[empty]", RedactionEngine.RedactUrl(null));
        Assert.Equal("[empty]", RedactionEngine.RedactUrl(string.Empty));
    }

    [Fact]
    public void RedactPath_ShouldReplaceUserProfile()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile))
        {
            var input = Path.Combine(userProfile, "Documents", "project");
            var result = RedactionEngine.RedactPath(input);
            Assert.StartsWith("[USER_HOME]", result);
            Assert.DoesNotContain(userProfile, result);
        }
    }

    [Fact]
    public void RedactPath_ShouldHandleNullAndEmpty()
    {
        Assert.Equal(string.Empty, RedactionEngine.RedactPath(null));
        Assert.Equal(string.Empty, RedactionEngine.RedactPath(string.Empty));
    }

    [Theory]
    [InlineData("Bearer token123", true)]
    [InlineData("Authorization: secret", true)]
    [InlineData("token=abcdefghij12345678901234567890", true)]
    [InlineData("api_key=secretkey1234567890", true)]
    [InlineData("password=secret", true)]
    [InlineData("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxIn0.abc", true)]
    [InlineData("normal text without secrets", false)]
    [InlineData("", false)]
    public void ContainsPotentialSecrets_ShouldDetectSecrets(string input, bool expected)
    {
        var result = RedactionEngine.ContainsPotentialSecrets(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void RedactSecrets_ShouldHandleMultipleSecretsInSameString()
    {
        var input = "Bearer token123 and api_key=secretkey1234567890 and password=secret123";
        var result = RedactionEngine.RedactSecrets(input);

        Assert.DoesNotContain("token123", result);
        Assert.DoesNotContain("secretkey1234567890", result);
        Assert.DoesNotContain("secret123", result);
        Assert.Contains("[REDACTED]", result);
    }

    [Fact]
    public void RedactedOutput_ShouldNotContainOriginalSecrets()
    {
        var secrets = new[]
        {
            "Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxIn0.abc",
            "SNAPPSHOP_TOKEN=verysecrettoken123456789",
            "password=MyP@ssw0rd!",
            "api_key=sk_live_abcdef123456"
        };

        foreach (var secret in secrets)
        {
            var redacted = RedactionEngine.RedactSecrets(secret);

            // Should not contain the original secret values
            Assert.DoesNotContain("verysecrettoken123456789", redacted);
            Assert.DoesNotContain("MyP@ssw0rd!", redacted);
            Assert.DoesNotContain("sk_live_abcdef123456", redacted);

            // Should contain redaction markers
            Assert.Contains("[REDACTED]", redacted);
        }
    }
}
