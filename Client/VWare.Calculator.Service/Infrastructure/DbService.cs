using Application.Persistence;

namespace VWare.Calculator.Service.Infrastructure
{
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

        public ApplicationDbContext DbContext()
        {
            var scope = _serviceProvider.CreateScope();
            ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return dbContext;
        }
    }
}
