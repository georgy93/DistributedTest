# DistributedTest

A sample ASP.NET Core project for trying out distributed caching with Redis and [FusionCache](https://github.com/ZiggyCreatures/FusionCache), and distributed locks with Postgres or Redis. It is not meant for production.

## How it works

- `GET /test` returns every row in the `TestData` table. The result is cached for 5 minutes under the key `test`.
- FusionCache keeps a copy in memory and a copy in Redis, where the key appears as `v2:test`. Its Redis backplane tells the other instances when the entry changes.
- Every 10 seconds, `CacheModifierBackgroundService` takes the distributed lock, inserts a random row and removes `test` from the cache. This generates changes, so you can watch the cache being invalidated across instances.
- The cache, the backplane and the Redis lock share one Redis connection (`IConnectionMultiplexer`).

## Environments

| | `Development` | `Dev` |
|---|---|---|
| Purpose | Local | Cloud development |
| Redis | Docker Compose container | Upstash |
| Distributed lock | Postgres | Redis |
| Settings | `appsettings.Development.json` | `appsettings.Dev.json` and `.env.dev` |

## Distributed locks

`DistributedLock:Provider` in appsettings selects the implementation of `IDistributedLock`. It must be `Postgres` or `Redis`; the app won't start without it. With either one, an instance that can't get the lock skips that run instead of waiting.

| | `Postgres` | `Redis` |
|---|---|---|
| How | Transaction-level advisory lock | `lock:DistributedTest` key with a unique owner token |
| Normal release | When the work finishes | When the work finishes |
| If the app crashes | Released when Postgres sees the connection close | Released when the key expires, after up to 30 seconds |

**Why the Redis lock expires:** a Redis key isn't tied to the connection that created it. Without an expiry, a crash would leave the lock held forever.

**The limit to know about:** the lock isn't renewed, so work that takes longer than 30 seconds can overlap with another instance. That is fine here, because the work is one insert and one cache removal. For longer jobs, renew the lock while the work is running. The duration is `_leaseTime` in `RedisDistributedLock`.

## Running

You need Docker Desktop and Visual Studio.

### Development

Set **docker-compose** as the startup project and press F5. This starts the app, Redis and Postgres.

### Dev

1. Create `.env.dev` in the repo root. It is gitignored because it contains secrets. Don't put quotes around the values.

   ```
   ASPNETCORE_ENVIRONMENT=Dev
   ConnectionStrings__Redis=<endpoint>:6379,password=<token>,ssl=True,abortConnect=False
   ConnectionStrings__Postgres=Host=host.docker.internal;Port=5432;Database=DistributedTest;Username=postgres;Password=postgres
   ```

2. Start Postgres, which this setup runs locally:

   ```
   docker compose up -d postgres
   ```

3. Set **DistributedTest** as the startup project, select the **Dev (Upstash)** profile and press F5.

To run it without Visual Studio, replace step 3 with:

```
docker build -t distributedtest src/DistributedTest
docker run --rm -p 8080:8080 --env-file .env.dev distributedtest
```

Then open `http://localhost:8080/test`.

Before switching back to `Development`, run `docker compose down`. Both setups use port 5432 for Postgres.

> **Don't leave `Dev` running.** The background service sends at least 4 Redis commands every 10 seconds, which is over a million a month per instance. The Upstash free tier allows 500,000. It also adds a row on every run, and the whole table is cached as one entry.
