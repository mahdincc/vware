using System;
using System.Threading;
using System.Threading.Tasks;

namespace VWare.Dashboard.Services
{
    public interface ICalculatorRunner
    {
        // Define interface members here
    }

    public class DummyCalculatorRunner : ICalculatorRunner
    {
        private readonly SemaphoreSlim _lock = new(1,1);
        private volatile bool _isRunning;
        public bool IsRunning => _isRunning;
        public DateTime? LastRun { get; private set; }

        public async Task RunCalculatorAsync()
        {
            // Prevent concurrent runs
            if (!await _lock.WaitAsync(0))
                return;

            try
            {
                _isRunning = true;
                LastRun = DateTime.UtcNow;
                // Simulate work (replace with real logic)
                await Task.Delay(TimeSpan.FromSeconds(10));
            }
            finally
            {
                _isRunning = false;
                _lock.Release();
            }
        }
    }
}