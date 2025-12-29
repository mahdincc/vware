namespace Domains.Enums
{
    /// <summary>
    /// Status of a Calculator run execution.
    /// </summary>
    public enum CalculatorRunStatus : int
    {
        /// <summary>
        /// Run is queued but not yet started.
        /// </summary>
        Pending = 0,

        /// <summary>
        /// Run is currently executing.
        /// </summary>
        Running = 1,

        /// <summary>
        /// Run completed successfully.
        /// </summary>
        Completed = 2,

        /// <summary>
        /// Run failed with an error.
        /// </summary>
        Failed = 3,

        /// <summary>
        /// Run was cancelled before completion.
        /// </summary>
        Cancelled = 4
    }
}
