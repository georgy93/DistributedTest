namespace DistributedTest.Services;

using Dapper;
using Microsoft.Extensions.Caching.Hybrid;
using Npgsql;

public sealed class ItemsQueryService
{
    const string _SQL =
        """
           SELECT "Id", "Value", "Number", "CreatedAt"
           FROM "TestData"
           ORDER BY "Id" DESC;
        """;

    private static readonly HybridCacheEntryOptions _options = new()
    {
        Expiration = TimeSpan.FromMinutes(5),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly HybridCache _hybridCache;
    private readonly NpgsqlDataSource _dataSource;

    public ItemsQueryService(HybridCache hybridCache, NpgsqlDataSource dataSource)
    {
        _hybridCache = hybridCache;
        _dataSource = dataSource;
    }

    public async Task<IEnumerable<TestData>> GetItemsAsync(CancellationToken cancellationToken) => await _hybridCache.GetOrCreateAsync("test", async ct =>
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var command = new CommandDefinition(_SQL, cancellationToken: ct);

        return await connection.QueryAsync<TestData>(command);
    },
    _options,
    tags: ["items"],
    cancellationToken);
}
