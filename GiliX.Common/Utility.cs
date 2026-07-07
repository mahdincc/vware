namespace GiliX.Common
{
    public static class Utility : object
    {
        static Utility()
        {
        }

        /// <summary>
        /// Returns current UTC time. Culture manipulation is no longer needed
        /// since we use DateTimeOffset.UtcNow which is culture-independent.
        /// </summary>
        public static System.DateTimeOffset UtcNow => System.DateTimeOffset.UtcNow;

        /// <summary>
        /// Legacy property for backwards compatibility.
        /// Prefer using UtcNow instead.
        /// </summary>
        [System.Obsolete("Use UtcNow instead. DateTime.Now is timezone-dependent.")]
        public static System.DateTime Now => System.DateTimeOffset.UtcNow.DateTime;
    }
}
