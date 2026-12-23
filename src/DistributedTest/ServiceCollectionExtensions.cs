namespace DistributedTest;

using Microsoft.Extensions.Caching.StackExchangeRedis;
using Services;
using StackExchange.Redis;
using System.Text.Json;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Backplane.StackExchangeRedis;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfra(IConfiguration configuration)
        {
            services
                 .AddHostedService<CacheModifierBackgroundService>()

                 .AddScoped<ItemsQueryService>();

            services.AddNpgsqlDataSource("", (sp, dataSourceBuilder) =>
            {
                var configuration = sp.GetRequiredService<IConfiguration>();
                var connectionString = configuration.GetConnectionString("Postgres") ?? throw new InvalidOperationException("Postgres connection string is missing.");

                dataSourceBuilder.ConnectionStringBuilder.ConnectionString = connectionString;
            });

            var redisConnectionString = configuration.GetConnectionString("Redis") ?? throw new InvalidOperationException("Redis connection string is missing.");

            // One connection shared by the cache, its backplane and the Redis lock.
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnectionString));

            var jsonOptions = new JsonSerializerOptions
            {
                IncludeFields = true
            };

            services
                .AddFusionCache()
                .WithSerializer(new FusionCacheSystemTextJsonSerializer(jsonOptions))
                .WithDistributedCache(sp => new RedisCache(new RedisCacheOptions
                {
                    ConnectionMultiplexerFactory = () => Task.FromResult(sp.GetRequiredService<IConnectionMultiplexer>())
                }))
                .WithBackplane(sp => new RedisBackplane(new RedisBackplaneOptions
                {
                    ConnectionMultiplexerFactory = () => Task.FromResult(sp.GetRequiredService<IConnectionMultiplexer>())
                }))
                .AsHybridCache();

            var lockProvider = configuration["DistributedLock:Provider"];
            switch (lockProvider)
            {
                case "Postgres":
                    services.AddScoped<IDistributedLock, PostgresDistributedLock>();
                    break;
                case "Redis":
                    services.AddScoped<IDistributedLock, RedisDistributedLock>();
                    break;
                default:
                    throw new InvalidOperationException($"DistributedLock:Provider must be \"Postgres\" or \"Redis\", but was \"{lockProvider}\".");
            }

            return services;
        }
    }
}
