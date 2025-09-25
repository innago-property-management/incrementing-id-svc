namespace Innago.Public.IncrementingId;

using Prometheus;

using StackExchange.Redis.Extensions.Core;
using StackExchange.Redis.Extensions.Core.Abstractions;
using StackExchange.Redis.Extensions.Core.Configuration;
using StackExchange.Redis.Extensions.Core.Implementations;
using StackExchange.Redis.Extensions.System.Text.Json;

internal static partial class ProgramConfiguration
{
    internal const string KeyPrefix = "IncrementingId__";

    public static partial void ConfigureServices(this WebApplicationBuilder builder)
    {
        string serviceName = builder.Configuration["serviceName"]!;
        string serviceVersion = builder.Configuration["serviceVersion"] ?? "0.0.1";

        builder.Services.AddOpenApi("v1", ConfigureOpenApi);

        builder.Services.AddStackExchangeRedisExtensions<SystemTextJsonSerializer>(RedisConfigurationFactory(builder.Configuration));
        builder.Services.AddStackExchangeRedisCache(ConfigureValkey(builder.Configuration["valkey"]));

        builder.Services.AddMetrics();
        builder.Services.AddHealthChecks().ForwardToPrometheus();

        builder.Services.AddLogging(ConfigureLogging(builder.Configuration, serviceName));

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(ConfigureResource(serviceName, serviceVersion))
            .WithTracing(ConfigureTracing(builder.Configuration, serviceName))
            .WithMetrics(ConfigureMetrics(serviceName));
    }

    private static Func<IServiceProvider, IEnumerable<RedisConfiguration>> RedisConfigurationFactory(IConfiguration configuration)
    {
        return Implementation;

        IEnumerable<RedisConfiguration> Implementation(IServiceProvider provider)
        {
            var redisConfiguration = new RedisConfiguration()
            {
                AbortOnConnectFail = false,
                KeyPrefix = ProgramConfiguration.KeyPrefix,
                Hosts =
                [
                    new RedisHost
                    {
                        Host = configuration["valkey:host"] ?? throw new InvalidOperationException(),
                        Port = int.Parse(configuration["valkey:port"] ?? throw new InvalidOperationException()),
                    },
                ],
                AllowAdmin = true,
                ConnectTimeout = 3000,
                Database = 0,
                PoolSize = 2,
                ConnectionSelectionStrategy = ConnectionSelectionStrategy.LeastLoaded,
                ServerEnumerationStrategy = new ServerEnumerationStrategy
                {
                    Mode = ServerEnumerationStrategy.ModeOptions.All,
                    TargetRole = ServerEnumerationStrategy.TargetRoleOptions.Any,
                    UnreachableServerAction = ServerEnumerationStrategy.UnreachableServerActionOptions.Throw
                },
            };

            return [redisConfiguration];
        }
    }

    /// <summary>
    /// Add StackExchange.Redis with its serialization provider.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="redisConfigurationFactory"></param>
    private static void AddStackExchangeRedisExtensions<T>(
        this IServiceCollection services,
        Func<IServiceProvider, IEnumerable<RedisConfiguration>> redisConfigurationFactory)
        where T : class, ISerializer
    {
        services.AddSingleton<IRedisClientFactory, RedisClientFactory>();
        services.AddSingleton<ISerializer, T>();

        services.AddSingleton((provider) => provider
            .GetRequiredService<IRedisClientFactory>()
            .GetDefaultRedisClient());

        services.AddSingleton((provider) => provider
            .GetRequiredService<IRedisClientFactory>()
            .GetDefaultRedisClient()
            .GetDefaultDatabase());

        services.AddSingleton(redisConfigurationFactory);
    }
}