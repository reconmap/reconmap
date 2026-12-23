using Reconmap.Api.Infrastructure.Runners;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Infrastructure.Persistence;

public static class DbExtensions
{
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("PostgreSqlConnection");
        services.AddSingleton<IJobQueuedSignal, RedisJobQueuedSignal>();
        services.AddScoped<JobQueuedInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) =>
            options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention()
                .AddInterceptors(provider.GetRequiredService<JobQueuedInterceptor>()));
        return services;
    }
}
