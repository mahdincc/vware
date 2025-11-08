using System;
using System.Threading;
using System.Threading.Tasks;

namespace VWare.Dashboard.Services
{
    public class DummyCalculatorRunner : ICalculatorRunner
    {
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1,1);
        private volatile bool _isRunning;
        public bool IsRunning => _isRunning;
        public DateTime? LastRun { get; private set; }

        public async Task RunCalculatorAsync()
        {
            if (!await _lock.WaitAsync(0))
            {
                // already running
                return;
            }

            try
            {
                _isRunning = true;
                LastRun = DateTime.UtcNow;
                // simulate work
                await Task.Delay(TimeSpan.FromSeconds(10));
                // TODO: call real calculator logic or enqueue background job
            }
            finally
            {
                _isRunning = false;
                _lock.Release();
            }
        }
    }
}