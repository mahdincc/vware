using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace VWare.AI;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddClaudeAI(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AnthropicOptions>(configuration.GetSection(AnthropicOptions.SectionName));
        services.AddSingleton<IClaudeService, ClaudeService>();
        return services;
    }

    public static IServiceCollection AddClaudeAI(this IServiceCollection services, Action<AnthropicOptions> configure)
    {
        services.Configure(configure);
        services.AddSingleton<IClaudeService, ClaudeService>();
        return services;
    }
}
