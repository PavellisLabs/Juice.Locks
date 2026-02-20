# API Contract: IDistributedLock Interface

**Package**: `Juice.Locks`  
**Status**: Unchanged (contract preserved)  
**Version**: 8.0.0+

## Interface Definition

### Namespace

```csharp
namespace Juice.Locks
```

### Interface: IDistributedLock

```csharp
public interface IDistributedLock
{
    /// <summary>
    /// Try acquire a new lock with the specified key, issuer and expiration.
    /// <para>If the key does not exist or is locked by the same issuer, the lock will be returned, otherwise null</para>
    /// </summary>
    /// <param name="key">Unique identifier for the resource being locked</param>
    /// <param name="issuer">Optional identifier for the lock owner (e.g., service name, worker ID)</param>
    /// <param name="expiration">Maximum duration the lock will be held before automatic expiration</param>
    /// <returns>ILock handle if acquired successfully, null if lock is held by another issuer or on failure</returns>
    Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration);
    
    /// <summary>
    /// Release the specified lock (synchronous version)
    /// </summary>
    /// <param name="lock">Lock handle returned from AcquireLockAsync</param>
    /// <returns>True if lock was released successfully, false if lock is no longer held or on failure</returns>
    bool ReleaseLock(ILock @lock);
    
    /// <summary>
    /// Release the specified lock (asynchronous version)
    /// </summary>
    /// <param name="lock">Lock handle returned from AcquireLockAsync</param>
    /// <returns>True if lock was released successfully, false if lock is no longer held or on failure</returns>
    Task<bool> ReleaseLockAsync(ILock @lock);
    
    /// <summary>
    /// Release the locks by key
    /// </summary>
    /// <param name="key">Unique identifier for the resource</param>
    /// <returns>True if any locks were released, false otherwise</returns>
    Task<bool> ReleaseLockAsync(string key);

    /// <summary>
    /// Try get lock info if exist
    /// </summary>
    /// <param name="key">Unique identifier for the resource</param>
    /// <returns>ILockInfo if lock exists, null if not locked</returns>
    Task<ILockInfo?> GetLockInfoAsync(string key);
}
```

## Method Contracts

### AcquireLockAsync

**Signature**: `Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)`

**Preconditions**:
- `key` MUST NOT be null (throws `ArgumentNullException`)
- `expiration` SHOULD be positive (negative values result in immediate expiration)

**Behavior**:
1. **Key does not exist**: Acquire lock, set expiration, return `ILock` handle
2. **Key exists, same issuer**: Renew expiration, return `ILock` handle
3. **Key exists, different issuer**: Return `null` (lock held by another owner)
4. **Connection failure**: Return `null`, log error

**Postconditions**:
- If return value is non-null, lock is held by the specified issuer
- If return value is null, lock is NOT held by the caller
- Lock automatically expires after `expiration` duration

**Thread Safety**: Safe to call concurrently from multiple threads/processes

**Example**:
```csharp
var lockHandle = await distributedLock.AcquireLockAsync(
    key: "inventory:item-123",
    issuer: "warehouse-service-worker-1",
    expiration: TimeSpan.FromMinutes(5)
);

if (lockHandle != null)
{
    // Critical section: update inventory
    await distributedLock.ReleaseLockAsync(lockHandle);
}
else
{
    // Lock held by another process
    _logger.LogWarning("Failed to acquire lock for item-123");
}
```

---

### ReleaseLock (Synchronous)

**Signature**: `bool ReleaseLock(ILock @lock)`

**Preconditions**:
- `@lock` MUST NOT be null (throws exception)
- `@lock` SHOULD be obtained from `AcquireLockAsync` on this lock provider

**Behavior**:
1. **Lock still held by same issuer**: Delete lock, return `true`
2. **Lock expired or held by different issuer**: Return `false`
3. **Connection failure**: Return `false`, log error

**Postconditions**:
- If returns `true`, lock is released and key is available
- If returns `false`, lock may still be held (check with `GetLockInfoAsync`)

**Thread Safety**: Safe to call concurrently

**Performance**: Uses async-over-sync pattern internally (provider only offers async connection)

**Example**:
```csharp
var success = distributedLock.ReleaseLock(lockHandle);
if (!success)
{
    _logger.LogWarning("Failed to release lock - may have expired");
}
```

---

### ReleaseLockAsync (ILock overload)

**Signature**: `Task<bool> ReleaseLockAsync(ILock @lock)`

**Same contract as `ReleaseLock`**, but fully asynchronous.

**Recommendation**: Prefer this over synchronous `ReleaseLock` for better performance with Redis Sentinel (avoids blocking on async connection acquisition).

**Example**:
```csharp
var success = await distributedLock.ReleaseLockAsync(lockHandle);
if (!success)
{
    _logger.LogWarning("Failed to release lock - may have expired");
}
```

---

### ReleaseLockAsync (string overload)

**Signature**: `Task<bool> ReleaseLockAsync(string key)`

**Preconditions**:
- `key` MUST NOT be null

**Behavior**:
- Releases lock for the specified key regardless of issuer
- **Warning**: Violates lock ownership semantics; use with caution

**Use Cases**:
- Administrative cleanup
- Emergency lock release
- Testing scenarios

**Postconditions**:
- If returns `true`, lock is released
- If returns `false`, key was not locked or connection failed

**Example**:
```csharp
// Emergency release (bypasses issuer check)
await distributedLock.ReleaseLockAsync("inventory:item-123");
```

---

### GetLockInfoAsync

**Signature**: `Task<ILockInfo?> GetLockInfoAsync(string key)`

**Preconditions**:
- `key` MUST NOT be null

**Behavior**:
1. **Key locked**: Return `ILockInfo` with issuer and remaining TTL
2. **Key not locked**: Return `null`
3. **Connection failure**: Return `null`, log error

**Postconditions**:
- Non-null return indicates lock is currently held
- Null return indicates key is available (or connection failure occurred)

**Use Cases**:
- Check lock status without attempting acquisition
- Monitoring and diagnostics
- Wait-and-retry logic

**Example**:
```csharp
var lockInfo = await distributedLock.GetLockInfoAsync("inventory:item-123");
if (lockInfo != null)
{
    _logger.LogInformation(
        "Lock held by {Issuer}, expires in {Remaining}",
        lockInfo.Issuer,
        lockInfo.RemainingTime
    );
}
```

---

## Supporting Interfaces

### ILock

```csharp
public interface ILock : IDisposable
{
    string Key { get; }
    string? Issuer { get; }
    DateTimeOffset Expiration { get; }
}
```

**Purpose**: Represents an acquired lock handle

**Lifecycle**: 
- Created by `AcquireLockAsync`
- Passed to `ReleaseLock`/`ReleaseLockAsync`
- Should be disposed after release (calls `Dispose()` automatically on successful release)

**Properties**:
- `Key`: The resource identifier
- `Issuer`: Lock owner (may be null or empty)
- `Expiration`: Absolute time when lock expires

---

### ILockInfo

```csharp
public interface ILockInfo
{
    string Key { get; }
    string? Issuer { get; }
    TimeSpan RemainingTime { get; }
}
```

**Purpose**: Read-only information about an existing lock

**Returned By**: `GetLockInfoAsync`

**Properties**:
- `Key`: The resource identifier
- `Issuer`: Current lock owner
- `RemainingTime`: Duration until automatic expiration

---

## Error Handling

### Exceptions Thrown

| Exception | Condition | Thrown By |
|-----------|-----------|-----------|
| `ArgumentNullException` | `key` parameter is null | `AcquireLockAsync`, `ReleaseLockAsync(string)`, `GetLockInfoAsync` |

### Graceful Failures (Return null/false)

| Scenario | Behavior |
|----------|----------|
| Redis connection unavailable | Return `null` from `AcquireLockAsync`, `false` from release methods |
| Sentinel configuration invalid | Return `null` from `AcquireLockAsync`, log error |
| Lock held by another issuer | Return `null` from `AcquireLockAsync` (normal operation) |
| Lock expired before release | Return `false` from release methods |
| Network timeout during operation | Return `null`/`false`, log error |

**Principle**: No silent failures - all error conditions logged with context.

---

## Redis Provider Implementation Contract (After Refactoring)

### Constructor Dependencies

**Before**:
```csharp
public RedLock(ILogger<RedLock> logger, IOptions<RedisOptions> options)
```

**After**:
```csharp
public RedLock(IRedisConnectionProvider connectionProvider, ILogger<RedLock> logger)
```

**Change Impact**:
- Internal implementation detail
- Consumers using `IDistributedLock` see no change
- DI registration handles provider injection

### Connection Usage Pattern

**All methods** follow this pattern:
```csharp
var connection = await _connectionProvider.GetConnectionAsync();
var db = connection.GetDatabase();
// ... Redis operations
// NOTE: Do NOT dispose connection (provider manages lifecycle)
```

### Redis Operations (Unchanged)

| Method | Redis Command | Atomicity |
|--------|---------------|-----------|
| `AcquireLockAsync` | `SET key value NX PX milliseconds` | Atomic (single command) |
| `ReleaseLock` | Lua script: `if GET == issuer then DEL` | Atomic (script execution) |
| `GetLockInfoAsync` | `GET key` + `PTTL key` | Non-atomic (two commands) |

---

## Backward Compatibility Guarantees

### API Level

✅ **Fully backward compatible**: 
- All method signatures unchanged
- All behaviors unchanged
- All return types unchanged
- All exceptions unchanged

### Configuration Level

⚠️ **Minor breaking change**:
- `RedisOptions` namespace changed: `Juice.Locks.Redis` → `Juice.Extensions.Redis`
- Property names unchanged: `ConnectionString` still exists
- Migration: Update `using` statements

### Wire Protocol Level

✅ **Fully compatible**:
- Redis key/value format unchanged
- Lock entries from old version readable by new version
- Lock entries from new version readable by old version
- **Zero-downtime upgrade supported**: Rolling deployment safe

---

## Performance Characteristics

### Latency (Target)

| Operation | Current | After Refactoring | Allowable Variance |
|-----------|---------|-------------------|--------------------|
| `AcquireLockAsync` (cached connection) | ~2-5ms | ~2-6ms | Within 10% |
| `ReleaseLockAsync` (cached connection) | ~2-5ms | ~2-6ms | Within 10% |
| First operation (connection establishment) | ~10-50ms | ~10-50ms (single) / ~50-200ms (Sentinel) | Acceptable overhead |

**Success Criteria**: SC-004 requires within 10% p95 latency of current implementation.

### Throughput

- **Target**: 100+ locks/second per service instance (SC-003)
- **Provider Connection Pool**: Single connection with multiplexing supports 1000+ concurrent ops
- **Bottleneck**: Redis server capacity, not client

### Connection Count

- **Before**: 1 connection per RedLock instance (multiple if multiple registrations)
- **After**: 1 connection per application (shared via provider singleton)
- **Benefit**: Reduced connection count to Redis

---

## Testing Contract

### Unit Test Requirements

Consumers should mock `IDistributedLock`:
```csharp
var mockLock = new Mock<IDistributedLock>();
mockLock.Setup(l => l.AcquireLockAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan>()))
    .ReturnsAsync(Mock.Of<ILock>());
```

### Integration Test Requirements

1. **Happy Path**: Acquire → Use → Release
2. **Contention**: Two services attempt simultaneous acquisition
3. **Expiration**: Lock expires without explicit release
4. **Renewal**: Same issuer re-acquires before expiration
5. **Failover** (Sentinel only): Lock operations during master failover

---

## Version History

| Version | Date | Changes |
|---------|------|---------|
| 8.0.0 | Historical | Initial stable release with direct ConnectionMultiplexer |
| 9.0.0 | 2026-02-20 (planned) | Refactor to use IRedisConnectionProvider, add Sentinel support |

**Semantic Versioning**: MAJOR version bump due to `RedisOptions` namespace change (minor breaking change).

---

## Summary

This contract defines the **public API surface** of the distributed locking system. After refactoring:

✅ **Interface contract preserved**: Zero changes to `IDistributedLock`, `ILock`, `ILockInfo`  
✅ **Behavior contract preserved**: All methods behave identically from consumer perspective  
⚠️ **Configuration contract changed**: Namespace update required for `RedisOptions`  
✅ **Wire protocol preserved**: Redis storage format unchanged, enabling zero-downtime upgrades  
✅ **Performance contract maintained**: Within 10% latency, improved connection efficiency

**Consumer Impact**: Minimal - update `using` statements and optionally migrate to Sentinel connection strings.
