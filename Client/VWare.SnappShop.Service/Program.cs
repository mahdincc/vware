using Serilog;
using SnappShopAdmin.Services;
using Application.Persistence;
using Microsoft.EntityFrameworkCore;
using VWare.SnappShop.Service.Infrastructure;

namespace VWare.SnappShop.Service
{
    public class Program
    {
        //private static string AllowSpecificOrigins = "AllowSpecificOrigins"; // Angular Application

        public static void Main(string[] args)
        { 
            //Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console()
                .CreateBootstrapLogger();


            var builder = WebApplication.CreateBuilder(args);


            builder.Host
                .UseSerilog()
                .ConfigureAppConfiguration((context, config) =>
                {
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddDbContext<ApplicationDbContext>(options =>
                    {
                        var connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                        options
                            .UseLazyLoadingProxies()
                            .UseSqlServer(connectionString, sql =>
                            {
                                sql.EnableRetryOnFailure(
                                    maxRetryCount: 5,
                                    maxRetryDelay: TimeSpan.FromSeconds(10),
                                    errorNumbersToAdd: null);
                            });
                    });


                    services.Configure<Models.SettingsModel>(context.Configuration.GetSection("Settings"));

                    services.AddSingleton<DbService>();
                    services.AddSingleton<LoginService>();
                    services.AddSingleton<InformationService>();
                    services.AddSingleton<OrderService>();
                    services.AddSingleton<ProductService>();

                    //services.AddCors(options =>
                    //{
                    //    options.AddPolicy(name: AllowSpecificOrigins, builder =>
                    //    {
                    //        // Application Setting
                    //        builder
                    //            .WithOrigins("https://localhost:4500/")
                    //            .AllowAnyOrigin()
                    //            .AllowAnyHeader()
                    //            .AllowAnyMethod();
                    //    });
                    //});
                });

            // Add services to the container.

            builder.Services.AddSerilog();

            builder.Services.AddControllers();

            //builder.Services.AddSingleton<LoginService>();

            var app = builder.Build();

            // Configure the HTTP request pipeline.

            //app.UseCors(x => x
            //    .SetIsOriginAllowed(origin => true)
            //    .AllowAnyMethod()
            //    .AllowAnyHeader()
            //    .AllowCredentials());

            app.UseSerilogRequestLogging();

            app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
    }
}
