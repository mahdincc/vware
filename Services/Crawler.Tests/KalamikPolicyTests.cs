using System;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Infrastructure.Policies;
using Xunit;

namespace Crawler.Tests
{
    public class KalamikPolicyTests : IDisposable
    {
        private readonly KalamikPolicy _policy = KalamikPolicy.Shared;

        public KalamikPolicyTests()
        {
            _policy.ResetForTesting();
        }

        [Fact]
        public void DetectCaptcha_ShouldReturnTrue_WhenRedirectContainsCapPhp()
        {
            _policy.ResetForTesting();
            var result = _policy.DetectCaptcha(
                "https://www.kalamik.com/fa/product/1",
                "https://www.kalamik.com/cap.php",
                "text/html",
                KalamikRequestIntent.HtmlDocument,
                "<html></html>");

            Assert.True(result.IsCaptcha);
            Assert.Contains("cap", result.Reason!, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void DetectCaptcha_ShouldReturnTrue_WhenHtmlExpectedButImageReturned()
        {
            _policy.ResetForTesting();
            var result = _policy.DetectCaptcha(
                "https://www.kalamik.com/fa/product/1",
                "https://www.kalamik.com/fa/product/1",
                "image/png",
                KalamikRequestIntent.HtmlDocument,
                string.Empty);

            Assert.True(result.IsCaptcha);
        }

        [Fact]
        public void DetectCaptcha_ShouldReturnTrue_WhenPersianIndicatorExists()
        {
            _policy.ResetForTesting();
            var result = _policy.DetectCaptcha(
                "https://www.kalamik.com/fa/product/1",
                "https://www.kalamik.com/fa/product/1",
                "text/html",
                KalamikRequestIntent.HtmlDocument,
                "<html><body>کد امنیتی</body></html>");

            Assert.True(result.IsCaptcha);
        }

        [Fact]
        public void DetectCaptcha_ShouldNotTrigger_ForImageRequests()
        {
            _policy.ResetForTesting();
            var result = _policy.DetectCaptcha(
                "https://www.kalamik.com/fa/product/1.jpg",
                "https://www.kalamik.com/fa/product/1.jpg",
                "image/png",
                KalamikRequestIntent.ImageAsset,
                string.Empty);

            Assert.False(result.IsCaptcha);
        }

        [Fact]
        public void CalculateDelay_ShouldRespectJitterBounds()
        {
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MIN_SECONDS", null);
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MAX_SECONDS", null);
            _policy.ResetForTesting();

            var delayMs = _policy.CalculateDelayMsForTesting(0d, 1d, 0d);
            Assert.InRange(delayMs, 11990d, 12010d);
        }

        [Fact]
        public void CalculateDelay_ShouldIncludeBackoff()
        {
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MIN_SECONDS", null);
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MAX_SECONDS", null);
            _policy.ResetForTesting();

            var delayMs = _policy.CalculateDelayMsForTesting(0.5d, 0.5d, 5000d);
            Assert.InRange(delayMs, 16990d, 17010d);
        }

        [Fact]
        public void RecordCaptcha_SingleSoftDoesNotOpenCircuit()
        {
            UseShortDelays();
            _policy.RecordCaptcha("soft-test", CaptchaSeverity.Soft);

            Assert.False(_policy.TryGetCircuitState(out _, out _));
            Assert.Equal(0d, _policy.GetCurrentBackoffMsForTesting());
        }

        [Fact]
        public void RecordCaptcha_TwoSoftHitsOpenTierOne()
        {
            UseShortDelays();
            TriggerSoftCaptchaPair();

            Assert.True(_policy.TryGetCircuitState(out var until, out _));
            Assert.True(until - DateTimeOffset.UtcNow > TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(30));
        }

        [Fact]
        public void RecordCaptcha_TierDurationsRespectEnvOverrides()
        {
            Environment.SetEnvironmentVariable("KALAMIK_TIER1_MINUTES", "0.05");
            UseShortDelays();
            TriggerSoftCaptchaPair();

            Assert.True(_policy.TryGetCircuitState(out var until, out _));
            var remaining = until - DateTimeOffset.UtcNow;
            Assert.InRange(remaining.TotalSeconds, 2, 6);
        }

        [Fact]
        public void RecordCaptcha_SecondPairEscalatesTier()
        {
            UseShortDelays();
            TriggerSoftCaptchaPair();
            CloseCircuit();
            TriggerSoftCaptchaPair();

            Assert.True(_policy.TryGetCircuitState(out var until, out _));
            Assert.True(until - DateTimeOffset.UtcNow > TimeSpan.FromMinutes(30) - TimeSpan.FromMinutes(2));
        }

        [Fact]
        public void RecordCaptcha_TierThreeUsesEnvOverrides()
        {
            Environment.SetEnvironmentVariable("KALAMIK_TIER1_MINUTES", "0.01");
            Environment.SetEnvironmentVariable("KALAMIK_TIER2_MINUTES", "0.01");
            Environment.SetEnvironmentVariable("KALAMIK_TIER3_MIN_HOURS", "0.001");
            Environment.SetEnvironmentVariable("KALAMIK_TIER3_MAX_HOURS", "0.001");
            UseShortDelays();
            TriggerSoftCaptchaPair();
            CloseCircuit();
            TriggerSoftCaptchaPair();
            CloseCircuit();
            TriggerSoftCaptchaPair();

            Assert.True(_policy.TryGetCircuitState(out var until, out _));
            var remaining = until - DateTimeOffset.UtcNow;
            Assert.InRange(remaining.TotalSeconds, 2, 6);
        }

        [Fact]
        public void RecordCaptcha_ThirdPairTriggersTierThree()
        {
            UseShortDelays();
            TriggerSoftCaptchaPair();
            CloseCircuit();
            TriggerSoftCaptchaPair();
            CloseCircuit();
            TriggerSoftCaptchaPair();

            Assert.True(_policy.TryGetCircuitState(out var until, out _));
            Assert.True(until - DateTimeOffset.UtcNow > TimeSpan.FromHours(2) - TimeSpan.FromMinutes(10));
        }

        [Fact]
        public void RecordCaptcha_HardOpensCircuit()
        {
            UseShortDelays();
            _policy.RecordCaptcha("hard-test", CaptchaSeverity.Hard);

            Assert.True(_policy.TryGetCircuitState(out var until, out var reason));
            Assert.NotNull(reason);
            var remaining = until - DateTimeOffset.UtcNow;
            Assert.True(remaining > TimeSpan.Zero);
            Assert.True(remaining > TimeSpan.FromHours(2) - TimeSpan.FromMinutes(5));
        }

        [Fact]
        public async Task CircuitBreaker_TripsAfterThreshold()
        {
            UseShortDelays();
            _policy.RegisterAttempt();
            _policy.RecordHttpFailure(429, countTowardsCircuit: true, retryable: true);
            _policy.RegisterAttempt();
            _policy.RecordHttpFailure(429, countTowardsCircuit: true, retryable: true);

            var wait = await _policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, CancellationToken.None);

            Assert.False(wait.CanProceed);
            Assert.NotNull(wait.CircuitUntil);
        }

        [Fact]
        public async Task CircuitBreaker_BlocksUntilCooldownPasses()
        {
            UseShortDelays();
            var future = DateTimeOffset.UtcNow.AddMinutes(1);
            _policy.ForceCircuitForTesting(future, "test");

            var blocked = await _policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, CancellationToken.None);
            Assert.False(blocked.CanProceed);

            _policy.ForceCircuitForTesting(DateTimeOffset.UtcNow.AddSeconds(-1));
            var allowed = await _policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, CancellationToken.None);
            Assert.True(allowed.CanProceed);
        }

        [Fact]
        public async Task CircuitBreaker_ResetsAfterSuccess()
        {
            UseShortDelays();
            _policy.RegisterAttempt();
            _policy.RecordHttpFailure(429, countTowardsCircuit: true, retryable: true);
            _policy.RegisterAttempt();
            _policy.RecordHttpFailure(429, countTowardsCircuit: true, retryable: true);
            _policy.ForceCircuitForTesting(DateTimeOffset.UtcNow.AddSeconds(-1), null);

            _policy.RegisterAttempt();
            _policy.RecordSuccess();

            var wait = await _policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, CancellationToken.None);
            Assert.True(wait.CanProceed);
        }

        public void Dispose()
        {
            _policy.ResetForTesting();
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MIN_SECONDS", null);
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MAX_SECONDS", null);
            Environment.SetEnvironmentVariable("KALAMIK_TIER1_MINUTES", null);
            Environment.SetEnvironmentVariable("KALAMIK_TIER2_MINUTES", null);
            Environment.SetEnvironmentVariable("KALAMIK_TIER3_MIN_HOURS", null);
            Environment.SetEnvironmentVariable("KALAMIK_TIER3_MAX_HOURS", null);
        }

        private void UseShortDelays()
        {
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MIN_SECONDS", "0.001");
            Environment.SetEnvironmentVariable("KALAMIK_DELAY_MAX_SECONDS", "0.001");
            _policy.ResetForTesting();
        }

        private void TriggerSoftCaptchaPair()
        {
            _policy.RecordCaptcha("soft", CaptchaSeverity.Soft);
            _policy.RecordCaptcha("soft", CaptchaSeverity.Soft);
        }

        private void CloseCircuit()
        {
            _policy.ForceCircuitForTesting(DateTimeOffset.UtcNow.AddSeconds(-1));
        }
    }
}
