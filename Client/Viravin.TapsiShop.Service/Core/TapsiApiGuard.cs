using Serilog;

namespace Viravin.TapsiShop.Service.Core
{
    /// <summary>
    /// Global guard to prevent TapsiShop API calls in QA mode.
    /// Mirrors the pattern from VWare.Calculator.Service SnappShopApiGuard.
    /// </summary>
    public static class TapsiApiGuard
    {
        private static TapsiRunMode _currentMode = TapsiRunMode.Live;
        private static readonly object _lock = new();

        /// <summary>
        /// Gets the current run mode.
        /// </summary>
        public static TapsiRunMode CurrentMode
        {
            get
            {
                lock (_lock) return _currentMode;
            }
        }

        /// <summary>
        /// Sets the run mode.
        /// </summary>
        public static void SetMode(TapsiRunMode mode)
        {
            lock (_lock)
            {
                _currentMode = mode;
                Log.Warning("TapsiApiGuard: Mode set to {Mode}", mode);
            }
        }

        /// <summary>
        /// Returns true if TapsiShop API calls are allowed (Live mode).
        /// </summary>
        public static bool IsApiCallAllowed => CurrentMode == TapsiRunMode.Live;

        /// <summary>
        /// Validates that API calls are allowed.
        /// Throws InvalidOperationException if in QA mode.
        /// </summary>
        /// <param name="operation">Description of the operation being attempted.</param>
        public static void ValidateApiCall(string operation)
        {
            if (!IsApiCallAllowed)
            {
                var msg = $"BLOCKED: TapsiShop API call '{operation}' is not allowed in QA mode. " +
                          $"Current mode: {CurrentMode}. This is a safety guard to prevent accidental updates.";
                Log.Error("TapsiApiGuard: {Message}", msg);
                throw new InvalidOperationException(msg);
            }
        }

        /// <summary>
        /// Logs a warning if API call would be blocked but doesn't throw.
        /// Use for diagnostic purposes.
        /// </summary>
        public static bool WouldBlock(string operation)
        {
            if (!IsApiCallAllowed)
            {
                Log.Warning("TapsiApiGuard: Operation '{Operation}' would be BLOCKED (QA mode)", operation);
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Run modes for TapsiShop service.
    /// </summary>
    public enum TapsiRunMode
    {
        /// <summary>
        /// Live mode - API calls to TapsiShop are allowed.
        /// </summary>
        Live,

        /// <summary>
        /// QA mode - API calls to TapsiShop are blocked.
        /// Results are written to Google Sheets for review.
        /// </summary>
        QA,

        /// <summary>
        /// Verification mode - Only read operations, no updates.
        /// </summary>
        Verify
    }
}
