# API Contract: IRedisConnectionProvider (External Dependency)

**Package**: `Juice.Extensions.Redis`  
**Status**: External dependency (consumed by RedLock)  
**Version**: 8.1.3+ (net6/8/9)

## Interface Definition

### Namespace

```csharp
namespace Juice.Extensions.Redis
```

### Interface: IRedisConnectionProvider

```csharp
public interface IRedisConnectionProvider
{
    /// <summary>
    /// Get or establish a connection to Redis server(s)
    /// </summary>
    /// <returns>Connection multiplexer for Redis operations</returns>
    Task<IConnectionMultiplexer> GetConnectionAsync();
}
```

### Generic Interface: IRedisConnectionProvider<T>

```csharp
public interface IRedisConnectionProvider<in T> : IRedisConnectionProvider
{
    // No additional members - allows type-specific provider registrations
}
```

**Purpose**: Enable multiple Redis connections in same application via generic type parameter.

**Example**:
```csharp
services.TryAddRedisConnectionProvider<CacheService>(options => 
    options.ConnectionString = "cache-redis:6379"
);

services.TryAddRedisConnectionProvider<SessionService>(options => 
    options.ConnectionString = "session-redis:6379"
);
```

---

## Method Contract: GetConnectionAsync

**Signature**: `Task<IConnectionMultiplexer> GetConnectionAsync()`

**Behavior**:
1. **First call**: Establish connection to Redis (single instance or Sentinel)
2. **Subsequent calls**: Return cached connection if `IsConnected == true`
3. **Connection lost**: Re-establish connection transparently

**Thread Safety**: 
- Safe to call concurrently (protected by `SemaphoreSlim`)
- First caller blocks while connection establishes
- Subsequent callers wait on semaphore, then receive cached connection

**Performance**:
- **First call**: 10-50ms (single instance) or 50-200ms (Sentinel with master resolution)
- **Cached calls**: <1ms (returns existing connection)

**Exceptions**:
- `RedisConnectionException`: Cannot connect to any Redis endpoint
- `InvalidOperationException`: Sentinel configuration invalid (no serviceName, unreachable sentinels)
- `TimeoutException`: Connection establishment exceeds configured timeout

**Postconditions**:
- Returned connection is connected and usable
- Connection remains open until provider is disposed
- Caller MUST NOT dispose connection (provider manages lifecycle)

---

## Implementation Pattern (Internal)

### RedisConnectionProvider (Singleton)

**Source**: `Juice.Extensions.Redis/Internal/RedisConnectionProvider.cs`

**Key Behaviors**:

```csharp
internal class RedisConnectionProvider : IAsyncDisposable, IRedisConnectionProvider
{
    private readonly RedisOptions _options;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private ConnectionMultiplexer? _sentinel;
    private IConnectionMultiplexer? _master;

    public async Task<IConnectionMultiplexer> GetConnectionAsync()
    {
        await _lock.WaitAsync();
        try
        {
            // Return cached connection if still connected
            if (_master is { IsConnected: true })
            {
                return _master;
            }

            var options = CreateMasterOptions();

            // Simple connection string
            if (!IsSentinel(options))
            {
                _master?.Dispose();
                _master = await ConnectionMultiplexer.ConnectAsync(options);
                _logger.LogInformation("Connected to Redis master via Connection String.");
                return _master;
            }

            // Sentinel configuration
            _sentinel ??= await ConnectionMultiplexer.SentinelConnectAsync(options);
            _master?.Dispose();
            _master = _sentinel.GetSentinelMasterConnection(options);
            _logger.LogInformation("Connected to Redis master via Sentinel");

            return _master;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static bool IsSentinel(ConfigurationOptions options)
    {
        return
            options.ServiceName != null ||
            options.CommandMap == CommandMap.Sentinel ||
            options.EndPoints.Any(ep =>
                ep is IPEndPoint ip && ip.Port == 26379 ||
                ep is DnsEndPoint dns && dns.Port == 26379
            );
    }
}
```

**Sentinel Detection Logic**:
- `ServiceName` property present in connection string
- Any endpoint using port 26379 (standard Sentinel port)
- `CommandMap == CommandMap.Sentinel`

**Connection Caching**:
- `_master` connection cached for reuse
- Check `IsConnected` property before returning cached connection
- Re-establish if connection lost (transparent failover handling)

**Disposal**:
```csharp
public async ValueTask DisposeAsync()
{
    _master?.Dispose();
    _sentinel?.Dispose();
    _lock.Dispose();
    await Task.CompletedTask;
}
```

---

## Configuration Contract

### RedisOptions

```csharp
namespace Juice.Extensions.Redis
{
    public class RedisOptions
    {
        public string? ConnectionString { get; set; }
    }
}
```

**ConnectionString Format** (StackExchange.Redis format):

### Single Redis Instance

```
[host][:port][,options]
```

**Examples**:
```
localhost:6379
redis.prod:6379,password=secret,ssl=true,abortConnect=false
10.0.0.5:6379,connectTimeout=5000
```

**Key Options**:
- `password`: Redis AUTH password
- `ssl`: Enable TLS encryption
- `abortConnect`: If false, retry failed connections
- `connectTimeout`: Connection timeout in milliseconds

### Redis Sentinel Cluster

```
[sentinel1][:port],[sentinel2][:port],...,serviceName=[master-name][,options]
```

**Examples**:
```
sentinel1:26379,sentinel2:26379,sentinel3:26379,serviceName=mymaster
sentinel-a:26379,sentinel-b:26379,serviceName=primary,password=secret,ssl=true
192.168.1.10:26379,192.168.1.11:26379,serviceName=redis-master,connectTimeout=10000
```

**Required for Sentinel**:
- `serviceName`: Logical name of the master (configured in Sentinel)
- At least 2 sentinel endpoints recommended (for quorum)

**Optional but Recommended**:
- `password`: If Redis/Sentinel require authentication
- `ssl`: For encrypted connections
- `connectTimeout`: Increase for slow networks
- `abortConnect=false`: Retry connection failures

---

## DI Registration Contract

### Extension Method: TryAddRedisConnectionProvider

**Signature**:
```csharp
public static IServiceCollection TryAddRedisConnectionProvider(
    this IServiceCollection services,
    Action<RedisOptions> configure)
```

**Behavior**:
- Registers `IRedisConnectionProvider` as **Singleton**
- Skips registration if `IRedisConnectionProvider` already registered
- Configures `RedisOptions` via Options pattern

**Usage (Single Instance)**:
```csharp
services.TryAddRedisConnectionProvider(options => {
    options.ConnectionString = configuration["Redis:ConnectionString"];
});
```

**Usage (Sentinel)**:
```csharp
services.TryAddRedisConnectionProvider(options => {
    options.ConnectionString = "sentinel1:26379,sentinel2:26379,serviceName=mymaster";
});
```

### Extension Method: TryAddRedisConnectionProvider<T>

**Signature**:
```csharp
public static IServiceCollection TryAddRedisConnectionProvider<T>(
    this IServiceCollection services,
    Action<RedisOptions> configure)
    where T : class
```

**Behavior**:
- Registers `IRedisConnectionProvider<T>` as **Singleton**
- Allows multiple Redis connections in same application
- Each type `T` gets independent connection configuration

**Usage (Multiple Providers)**:
```csharp
// Cache connection
services.TryAddRedisConnectionProvider<CacheService>(options => {
    options.ConnectionString = "cache-redis:6379";
});

// Session connection
services.TryAddRedisConnectionProvider<SessionService>(options => {
    options.ConnectionString = "session-redis:6379";
});

// Inject type-specific provider
public class CacheService(IRedisConnectionProvider<CacheService> provider) { }
```

---

## Sentinel Failover Behavior

### Normal Operation

```
[Application] 
    ↓ GetConnectionAsync()
[Provider] 
    ↓ Returns cached _master
[ConnectionMultiplexer] 
    ↓ Commands
[Redis Master:6379]
```

### During Failover

```
[Redis Master fails]
    ↓
[Sentinel detects failure (1-5 seconds)]
    ↓
[Sentinel promotes Replica to Master]
    ↓
[Application calls GetConnectionAsync()]
    ↓
[Provider checks _master.IsConnected → false]
    ↓
[Provider calls _sentinel.GetSentinelMasterConnection()]
    ↓
[Provider receives new master endpoint]
    ↓
[Provider updates _master connection]
    ↓
[Application receives new master connection]
```

**Key Points**:
- Failover detection: Automatic via `IsConnected` check
- Downtime window: 1-5 seconds (Sentinel's configured failover time)
- Application impact: Operations fail during window, then resume
- No manual intervention required

### RedLock Integration

RedLock calls `GetConnectionAsync()` per operation:
```csharp
public async Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)
{
    try
    {
        var connection = await _connectionProvider.GetConnectionAsync(); // Gets new master after failover
        var db = connection.GetDatabase();
        // ... lock operation
    }
    catch (RedisConnectionException ex)
    {
        _logger.LogError(ex, "Failed to acquire lock: Redis unavailable");
        return null;
    }
}
```

**Resilience**: Provider handles failover transparently; RedLock sees connection restoration.

---

## Performance Characteristics

### Connection Establishment

| Scenario | Latency | Notes |
|----------|---------|-------|
| Single instance (first call) | 10-50ms | DNS resolution + TCP handshake + AUTH |
| Sentinel (first call) | 50-200ms | Sentinel query + master resolution + connection |
| Cached connection | <1ms | Returns existing connection |

### Concurrent Calls

Protected by `SemaphoreSlim`:
```
Thread 1: Acquires lock, establishes connection
Thread 2-N: Wait on semaphore, receive cached connection
```

**Contention**: Minimal after first call (semaphore overhead ~1µs)

### Connection Reuse

Provider returns same `IConnectionMultiplexer` instance across all calls:
- StackExchange.Redis multiplexes commands internally
- Supports 1000+ concurrent operations per connection
- No connection pool needed (unlike traditional ADO.NET)

---

## Error Handling

### Connection Failures

Provider throws exceptions on unrecoverable errors:
```csharp
try
{
    var connection = await provider.GetConnectionAsync();
}
catch (RedisConnectionException ex)
{
    // All Redis endpoints unreachable
}
catch (InvalidOperationException ex)
{
    // Sentinel configuration invalid (e.g., no serviceName)
}
catch (TimeoutException ex)
{
    // Connection timeout exceeded
}
```

**RedLock Pattern**: Catch all exceptions, return null, log error.

### Transient Failures

Provider retries internally (configurable via `abortConnect` option):
- `abortConnect=false`: Retry failed connections (recommended for production)
- `abortConnect=true`: Throw exception immediately on failure

---

## Logging

Provider logs connection events at `Information` level:
```
Connected to Redis master via Connection String.
Connected to Redis master via Sentinel
```

Provider logs errors at `Error` level:
```
Failed to connect to Redis: No connection is available to service this operation
Sentinel master resolution failed: serviceName 'mymaster' not found
```

**Debug Logging** (when enabled):
```
Redis endpoint 192.168.1.10:6379, role = master
Redis endpoint 192.168.1.11:6380, role = slave
```

---

## Dependency Information

### NuGet Package

- **Package**: `Juice.Extensions.Redis`
- **Version**: 8.1.3+ (aligns with Juice.Locks version)
- **Dependencies**:
  - `StackExchange.Redis` 2.8.*
  - `Microsoft.Extensions.Logging.Abstractions`
  - `Microsoft.Extensions.Options`

### Target Frameworks

- net6.0
- net8.0
- net9.0

**Compatibility**: All frameworks supported by Juice.Locks.Redis

---

## Usage Example: Complete Integration

### Single Redis Instance

```csharp
// Startup.cs
services.TryAddRedisConnectionProvider(options => {
    options.ConnectionString = "localhost:6379,password=secret";
});

services.AddScoped<IDistributedLock, RedLock>();

// Service.cs
public class MyService(IDistributedLock distributedLock)
{
    public async Task PerformWorkAsync()
    {
        var lockHandle = await distributedLock.AcquireLockAsync(
            "resource:123", 
            "worker-1", 
            TimeSpan.FromMinutes(5)
        );
        
        if (lockHandle != null)
        {
            try
            {
                // Critical section
            }
            finally
            {
                await distributedLock.ReleaseLockAsync(lockHandle);
            }
        }
    }
}
```

### Redis Sentinel Cluster

```csharp
// Startup.cs
services.TryAddRedisConnectionProvider(options => {
    options.ConnectionString = 
        "sentinel-a:26379,sentinel-b:26379,sentinel-c:26379," +
        "serviceName=mymaster,password=secret,ssl=true";
});

services.AddScoped<IDistributedLock, RedLock>();

// Service usage identical to single instance
```

**Key Insight**: Consumer code unchanged; only connection string differs.

---

## Summary

This contract defines how **RedLock consumes IRedisConnectionProvider**:

✅ **Provider manages connection lifecycle**: RedLock never disposes connections  
✅ **Provider detects Sentinel automatically**: Based on connection string format  
✅ **Provider handles failover transparently**: Reconnection on `IsConnected == false`  
✅ **Provider registered as Singleton**: One connection per application  
✅ **RedLock calls per-operation**: Each lock operation calls `GetConnectionAsync()`  
✅ **Performance optimized**: Provider returns cached connection (<1ms overhead)

**Integration Point**: RedLock constructor injection changes from `IOptions<RedisOptions>` to `IRedisConnectionProvider`.
