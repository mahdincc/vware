using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed class ShopThrottle
    {
        private sealed class ThrottleState
        {
            public ThrottleState(int maxConcurrency)
            {
                Semaphore = new SemaphoreSlim(Math.Max(1, maxConcurrency));
            }

            public SemaphoreSlim Semaphore { get; }
            public DateTimeOffset LastRequestAt { get; set; } = DateTimeOffset.MinValue;
            public object Sync { get; } = new();
        }

        private readonly ThrottleOptions _defaults;
        private readonly ConcurrentDictionary<Shop, ThrottleState> _states = new();

        public ShopThrottle(ThrottleOptions defaults)
        {
            _defaults = defaults ?? new ThrottleOptions();
        }

        public async Task<IDisposable> AcquireAsync(Shop shop, int? minDelayMsOverride, int? maxConcurrencyOverride, CancellationToken cancellationToken)
        {
            var maxConcurrency = maxConcurrencyOverride ?? _defaults.MaxConcurrency;
            var state = _states.GetOrAdd(shop, _ => new ThrottleState(maxConcurrency));

            await state.Semaphore.WaitAsync(cancellationToken);
            var wait = CalculateDelay(state, minDelayMsOverride ?? _defaults.MinDelayMs);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            return new ThrottleLease(state);
        }

        private static TimeSpan CalculateDelay(ThrottleState state, int minDelayMs)
        {
            if (minDelayMs <= 0)
            {
                return TimeSpan.Zero;
            }

            lock (state.Sync)
            {
                var now = DateTimeOffset.UtcNow;
                var nextAllowed = state.LastRequestAt + TimeSpan.FromMilliseconds(minDelayMs);
                if (nextAllowed <= now)
                {
                    state.LastRequestAt = now;
                    return TimeSpan.Zero;
                }

                var wait = nextAllowed - now;
                state.LastRequestAt = nextAllowed;
                return wait;
            }
        }

        private sealed class ThrottleLease : IDisposable
        {
            private readonly ThrottleState _state;
            private bool _disposed;

            public ThrottleLease(ThrottleState state)
            {
                _state = state;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _state.Semaphore.Release();
                _disposed = true;
            }
        }
    }
}
