using Hedging.Application;
using Hedging.Domain.Curves;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Hedging.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddHedgingInfrastructure(this IServiceCollection services, string databaseConnection, string redisConnection)
    {
        services.AddDbContext<HedgingDbContext>(options => options.UseSqlServer(databaseConnection,
            sql => sql.EnableRetryOnFailure(3)));
        services.AddScoped<ICurveRepository, CurveRepository>();
        services.AddScoped<ITradeRepository, TradeRepository>();
        services.AddSingleton<ICurveBootstrapper, CurveBootstrapper>();
        services.AddSingleton<IMarketDataProvider, SeedMarketDataProvider>();
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(redisConnection);
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = 2000;
            options.SyncTimeout = 2000;
            return ConnectionMultiplexer.Connect(options);
        });
        services.AddSingleton<ICurveCache, RedisCurveCache>();
        services.AddScoped<CurveService>();
        return services;
    }
}
