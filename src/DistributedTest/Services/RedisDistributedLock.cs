namespace DistributedTest.Services;

using StackExchange.Redis;

public sealed class RedisDistributedLock : IDistributedLock
{
    // Frees the lock if its owner crashes. Must be longer than the work done while holding it.
    private static readonly TimeSpan _leaseTime = TimeSpan.FromSeconds(30);

    private readonly IConnectionMultiplexer _redis;

    public RedisDistributedLock(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<IAsyncDisposable?> TryAcquireAsync(string lockNamespace, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var database = _redis.GetDatabase();
        var key = $"lock:{lockNamespace}";
        var ownerToken = Guid.NewGuid().ToString("N");

        var acquired = await database.LockTakeAsync(key, ownerToken, _leaseTime);

        return acquired ? new RedisDistributedLockHandle(database, key, ownerToken) : null;
    }

    private sealed class RedisDistributedLockHandle(IDatabase Database, string Key, string OwnerToken) : IAsyncDisposable
    {
        // Releases only if the token still matches, in case the lease expired and another instance took the lock.
        async ValueTask IAsyncDisposable.DisposeAsync() => await Database.LockReleaseAsync(Key, OwnerToken);
    }
}
