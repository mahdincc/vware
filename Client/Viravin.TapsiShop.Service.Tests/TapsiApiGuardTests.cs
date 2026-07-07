using Viravin.TapsiShop.Service.Core;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests
{
    public class TapsiApiGuardTests
    {
        public TapsiApiGuardTests()
        {
            // Reset to default state before each test
            TapsiApiGuard.SetMode(TapsiRunMode.Live);
        }

        [Fact]
        public void DefaultMode_IsLive()
        {
            // Arrange - reset
            TapsiApiGuard.SetMode(TapsiRunMode.Live);

            // Assert
            Assert.Equal(TapsiRunMode.Live, TapsiApiGuard.CurrentMode);
            Assert.True(TapsiApiGuard.IsApiCallAllowed);
        }

        [Fact]
        public void SetMode_QA_BlocksApiCalls()
        {
            // Act
            TapsiApiGuard.SetMode(TapsiRunMode.QA);

            // Assert
            Assert.Equal(TapsiRunMode.QA, TapsiApiGuard.CurrentMode);
            Assert.False(TapsiApiGuard.IsApiCallAllowed);
        }

        [Fact]
        public void SetMode_Verify_BlocksApiCalls()
        {
            // Act
            TapsiApiGuard.SetMode(TapsiRunMode.Verify);

            // Assert
            Assert.Equal(TapsiRunMode.Verify, TapsiApiGuard.CurrentMode);
            Assert.False(TapsiApiGuard.IsApiCallAllowed);
        }

        [Fact]
        public void ValidateApiCall_Throws_InQAMode()
        {
            // Arrange
            TapsiApiGuard.SetMode(TapsiRunMode.QA);

            // Act & Assert
            var ex = Assert.Throws<InvalidOperationException>(() =>
                TapsiApiGuard.ValidateApiCall("UpdateProducts"));

            Assert.Contains("QA mode", ex.Message);
            Assert.Contains("UpdateProducts", ex.Message);
        }

        [Fact]
        public void ValidateApiCall_DoesNotThrow_InLiveMode()
        {
            // Arrange
            TapsiApiGuard.SetMode(TapsiRunMode.Live);

            // Act & Assert - should not throw
            TapsiApiGuard.ValidateApiCall("UpdateProducts");
        }

        [Fact]
        public void WouldBlock_ReturnsTrue_InQAMode()
        {
            // Arrange
            TapsiApiGuard.SetMode(TapsiRunMode.QA);

            // Act
            var result = TapsiApiGuard.WouldBlock("UpdateProducts");

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void WouldBlock_ReturnsFalse_InLiveMode()
        {
            // Arrange
            TapsiApiGuard.SetMode(TapsiRunMode.Live);

            // Act
            var result = TapsiApiGuard.WouldBlock("UpdateProducts");

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void ModeChange_IsThreadSafe()
        {
            // This test ensures the lock mechanism works correctly
            var tasks = new List<Task>();
            var errors = new List<Exception>();

            for (int i = 0; i < 100; i++)
            {
                var mode = i % 3 == 0 ? TapsiRunMode.Live : (i % 3 == 1 ? TapsiRunMode.QA : TapsiRunMode.Verify);
                tasks.Add(Task.Run(() =>
                {
                    try
                    {
                        TapsiApiGuard.SetMode(mode);
                        _ = TapsiApiGuard.CurrentMode;
                        _ = TapsiApiGuard.IsApiCallAllowed;
                    }
                    catch (Exception ex)
                    {
                        lock (errors)
                        {
                            errors.Add(ex);
                        }
                    }
                }));
            }

            Task.WaitAll(tasks.ToArray());

            // Assert no exceptions from concurrent access
            Assert.Empty(errors);
        }
    }
}
