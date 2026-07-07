using Application.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Disposable wrapper that owns both the IServiceScope and the DbContext.
    /// CRITICAL: Callers MUST dispose this to prevent memory leaks.
    /// Usage: using var scope = _dbService.CreateDbContext();
    ///        var context = scope.Context;
    /// </summary>
    public sealed class DbContextScope : IDisposable
    {
        private readonly IServiceScope _scope;
        private bool _disposed;

        public ApplicationDbContext Context { get; }

        public DbContextScope(IServiceProvider provider)
        {
            _scope = provider.CreateScope();
            Context = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        }

        /// <summary>
        /// Internal constructor for testing purposes - allows injecting a pre-created scope.
        /// </summary>
        internal DbContextScope(IServiceScope scope, ApplicationDbContext context)
        {
            _scope = scope;
            Context = context;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _scope.Dispose();
        }
    }

    public class DbService
    {
        #region Fields and Variables
        private readonly IServiceProvider _serviceProvider;
        #endregion

        #region Constructor
        public DbService(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }
        #endregion

        /// <summary>
        /// Creates a new DbContextScope that owns both the scope and context.
        /// CRITICAL: Caller MUST dispose the returned scope to prevent memory leaks.
        /// Usage: using var scope = _dbService.CreateDbContext();
        ///        var context = scope.Context;
        /// </summary>
        public DbContextScope CreateDbContext() => new DbContextScope(_serviceProvider);

        /// <summary>
        /// Get the database context (VWareCrawlerDB - single database for both Crawler and Calculator)
        /// </summary>
        /// <remarks>
        /// DEPRECATED: This method leaks IServiceScope instances.
        /// Use CreateDbContext() instead with proper disposal.
        /// Kept for backwards compatibility during migration.
        /// </remarks>
        [Obsolete("Use CreateDbContext() instead - this method leaks IServiceScope. Will be removed in next major version.")]
        public ApplicationDbContext DbContext()
        {
            var scope = _serviceProvider.CreateScope();
            ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return dbContext;
        }
    }
}
