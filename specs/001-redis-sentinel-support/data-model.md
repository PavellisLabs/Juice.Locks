# Data Model: Redis Sentinel Support via IRedisConnectionProvider

**Date**: 2026-02-20  
**Feature**: [spec.md](spec.md)  
**Phase**: Phase 1 - Design

## Overview

This feature is primarily an **architectural refactoring** rather than introducing new domain entities. The data model describes the relationships between existing components and how they interact after the refactoring.

## Component Dependencies

```
┌─────────────────────────────────────────────────────────────┐
│                      Consumer Application                    │
│  - Microservice A, B, C, etc.                               │
│  - References: IDistributedLock interface                   │
└─────────────────────────────────────────────────────────────┘
                            │
                            │ Dependency Injection
                            ▼
┌─────────────────────────────────────────────────────────────┐
│                    IDistributedLock Interface                │
│  Package: Juice.Locks                                        │
│  - AcquireLockAsync(key, issuer, expiration)                │
│  - ReleaseLock(lock)                                        │
│  - ReleaseLockAsync(lock)                                   │
│  - GetLockInfoAsync(key)                                    │
│  **Status: UNCHANGED**                                       │
└─────────────────────────────────────────────────────────────┘
                            △
                            │ Implements
                            │
┌─────────────────────────────────────────────────────────────┐
│                      RedLock (Provider)                      │
│  Package: Juice.Locks.Redis                                  │
│  **Status: REFACTORED**                                      │
│                                                              │
│  Dependencies (BEFORE):                                      │
│  - Lazy<ConnectionMultiplexer> (direct management)          │
│  - RedisOptions (local configuration)                       │
│                                                              │
│  Dependencies (AFTER):                                       │
│  - IRedisConnectionProvider (injected)                      │
│  - ILogger<RedLock> (unchanged)                             │
└─────────────────────────────────────────────────────────────┘
                            │
                            │ Uses
                            ▼
┌─────────────────────────────────────────────────────────────┐
│               IRedisConnectionProvider Interface             │
│  Package: Juice.Extensions.Redis                             │
│  **Status: EXTERNAL DEPENDENCY (existing)**                  │
│                                                              │
│  Methods:                                                    │
│  - Task<IConnectionMultiplexer> GetConnectionAsync()        │
│                                                              │
│  Lifecycle: Singleton                                        │
│  Implementation: RedisConnectionProvider (internal)          │
└─────────────────────────────────────────────────────────────┘
                            │
                            │ Manages
                            ▼
┌─────────────────────────────────────────────────────────────┐
│                   ConnectionMultiplexer                      │
│  Package: StackExchange.Redis                                │
│                                                              │
│  Variants:                                                   │
│  1. Direct Connection (single Redis instance)               │
│  2. Sentinel Connection (HA cluster)                        │
│                                                              │
│  Lifecycle: Cached by provider, reused across operations    │
└─────────────────────────────────────────────────────────────┘
                            │
                            │ Connects to
                            ▼
┌─────────────────────────────────────────────────────────────┐
│                      Redis Infrastructure                    │
│                                                              │
│  Option A: Single Instance                                  │
│    ┌────────────┐                                           │
│    │ Redis:6379 │                                           │
│    └────────────┘                                           │
│                                                              │
│  Option B: Sentinel Cluster                                 │
│    ┌──────────────┐  ┌──────────────┐  ┌──────────────┐   │
│    │Sentinel:26379│  │Sentinel:26379│  │Sentinel:26379│   │
│    └──────────────┘  └──────────────┘  └──────────────┘   │
│           │                  │                  │           │
│           └──────────────────┴──────────────────┘           │
│                          Monitors                           │
│                             │                               │
│              ┌──────────────┴──────────────┐               │
│              ▼                              ▼               │
│      ┌────────────┐              ┌────────────┐            │
│      │Master:6379 │───replicates→│Replica:6380│            │
│      └────────────┘              └────────────┘            │
└─────────────────────────────────────────────────────────────┘
```

## Entity Definitions

### IDistributedLock (Interface)

**Package**: `Juice.Locks`  
**Status**: Unchanged  
**Responsibility**: Define contract for distributed locking operations

**Methods**:
- `Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)`
- `bool ReleaseLock(ILock @lock)`
- `Task<bool> ReleaseLockAsync(ILock @lock)`
- `Task<ILockInfo?> GetLockInfoAsync(string key)`

**Consumers**: All microservices requiring distributed locks

---

### RedLock (Implementation)

**Package**: `Juice.Locks.Redis`  
**Status**: Refactored  
**Responsibility**: Implement distributed locking using Redis as storage backend

**Fields (BEFORE)**:
```csharp
private static RedisOptions configuration;
private Lazy<ConnectionMultiplexer> lazyConnection;
private readonly ILogger _logger;
```

**Fields (AFTER)**:
```csharp
private readonly IRedisConnectionProvider _connectionProvider;
private readonly ILogger _logger;
```

**Constructor (BEFORE)**:
```csharp
public RedLock(ILogger<RedLock> logger, IOptions<RedisOptions> options)
```

**Constructor (AFTER)**:
```csharp
public RedLock(IRedisConnectionProvider connectionProvider, ILogger<RedLock> logger)
```

**Key Changes**:
- Remove static `configuration` field (not thread-safe across DI scopes)
- Remove `Lazy<ConnectionMultiplexer>` (provider manages lifecycle)
- Inject `IRedisConnectionProvider` instead of `IOptions<RedisOptions>`

**Lifecycle**: Scoped or Transient (consumer chooses via DI registration)

---

### ILock (Interface)

**Package**: `Juice.Locks`  
**Status**: Unchanged  
**Responsibility**: Represent an acquired lock handle

**Properties**:
- `string Key` - Lock key in Redis
- `string? Issuer` - Lock owner identifier
- `DateTimeOffset Expiration` - When lock expires

**Implementation**: `JLock` (internal class, unchanged)

**Usage**: Returned by `AcquireLockAsync`, passed to `ReleaseLock`

---

### IRedisConnectionProvider (Interface)

**Package**: `Juice.Extensions.Redis`  
**Status**: External dependency (existing interface)  
**Responsibility**: Provide Redis connections with lifecycle management

**Methods**:
- `Task<IConnectionMultiplexer> GetConnectionAsync()`

**Behavior**:
- Returns cached connection if available and connected
- Establishes new connection if needed
- Handles Sentinel vs direct connection transparently
- Thread-safe (uses `SemaphoreSlim` internally)

**Lifecycle**: Singleton (registered via `AddSingleton<IRedisConnectionProvider>`)

**Implementation**: `RedisConnectionProvider` (internal to Juice.Extensions.Redis)

---

### RedisOptions (Configuration)

**Package**: `Juice.Extensions.Redis` (formerly `Juice.Locks.Redis`)  
**Status**: Migrated from local definition to external package  
**Responsibility**: Configure Redis connection parameters

**Properties**:
```csharp
public string? ConnectionString { get; set; }
```

**Connection String Format**:

Single instance:
```
localhost:6379,password=secret,ssl=true
```

Sentinel cluster:
```
sentinel1:26379,sentinel2:26379,sentinel3:26379,serviceName=mymaster,password=secret
```

**Parsing**: Handled by `ConfigurationOptions.Parse()` in StackExchange.Redis

**Change Impact**:
- **Before**: `Juice.Locks.Redis.RedisOptions`
- **After**: `Juice.Extensions.Redis.RedisOptions`
- **Breaking Change**: Namespace only (property names identical)

---

### ConnectionMultiplexer (Redis Client)

**Package**: `StackExchange.Redis`  
**Status**: Unchanged (usage pattern changes)  
**Responsibility**: Manage connection to Redis server(s)

**Lifecycle (BEFORE)**: Managed by RedLock via `Lazy<T>`  
**Lifecycle (AFTER)**: Managed by `IRedisConnectionProvider` singleton

**Connection Types**:
1. **Direct Connection**: `ConnectionMultiplexer.Connect(options)`
2. **Sentinel Connection**: `ConnectionMultiplexer.SentinelConnect(options)` → `GetSentinelMasterConnection()`

**Usage in RedLock**:
```csharp
// BEFORE
var db = Connection.GetDatabase(); // Via cached Lazy<ConnectionMultiplexer>

// AFTER
var connection = await _connectionProvider.GetConnectionAsync();
var db = connection.GetDatabase();
```

---

## State Transitions

### Lock Acquisition Flow (After Refactoring)

```
[Consumer calls AcquireLockAsync]
         │
         ▼
[RedLock validates key parameter]
         │
         ▼
[RedLock calls _connectionProvider.GetConnectionAsync()]
         │
         ├─→ [Provider returns cached connection if available]
         │
         └─→ [Provider establishes new connection if needed]
                │
                ├─→ [Single instance: ConnectionMultiplexer.Connect()]
                │
                └─→ [Sentinel: SentinelConnect() + GetSentinelMasterConnection()]
         │
         ▼
[RedLock executes Redis SETNX command via connection]
         │
         ├─→ [Success: Create ILock handle, return to consumer]
         │
         ├─→ [Key exists, same issuer: Renew expiration, return ILock]
         │
         └─→ [Key exists, different owner: Return null]
```

### Sentinel Failover Handling

```
[Normal Operation]
         │
         ▼
[Lock operations use Master connection]
         │
         ▼
[Master fails]
         │
         ▼
[Sentinel detects failure, promotes Replica to Master]
  (Typically 1-5 seconds)
         │
         ▼
[Next GetConnectionAsync() call]
         │
         ▼
[Provider checks _master.IsConnected → false]
         │
         ▼
[Provider requests new master from Sentinel]
         │
         ▼
[Provider updates _master to new connection]
         │
         ▼
[Lock operations resume on new Master]
```

**Resilience**: Provider handles failover transparently; RedLock sees no difference

---

## Data Storage Format

### Redis Key-Value Storage (Unchanged)

**Lock Entry**:
```
Key:   "{user-defined-key}"
Value: "{issuer}"
TTL:   {expiration timespan}
```

**Example**:
```
Key:   "resource:inventory:item-123"
Value: "service-a-worker-1"
TTL:   300 seconds
```

**Redis Commands Used**:
- `SET key value NX PX milliseconds` - Acquire lock (atomic)
- `DEL key` - Release lock (via Lua script for atomicity)
- `GET key` - Check lock ownership
- `PTTL key` - Check remaining expiration

### Lua Script for Atomic Release (Unchanged)

```lua
if (redis.call('GET', KEYS[1]) == ARGV[1]) then
    redis.call('DEL', KEYS[1])
    return true
else
    return false
end
```

**Purpose**: Ensure only lock owner can release the lock (prevent race conditions)

**Storage**: Executed via `ScriptEvaluate` on connection from provider

---

## Validation Rules

### Lock Key Validation

- **Rule**: Key MUST NOT be null
- **Enforcement**: `ArgumentNullException` thrown in `AcquireLockAsync`
- **Status**: Unchanged

### Issuer Validation

- **Rule**: Issuer can be null (defaults to empty string `""`)
- **Behavior**: Empty issuer allows any caller to renew/release lock
- **Status**: Unchanged

### Expiration Validation

- **Rule**: Expiration MUST be positive `TimeSpan`
- **Enforcement**: Redis rejects negative/zero TTL
- **Status**: Unchanged

### Connection String Validation (NEW)

- **Rule**: Connection string MUST be parseable by `ConfigurationOptions.Parse()`
- **Enforcement**: Provider throws exception on invalid format
- **RedLock Behavior**: Catches exception, returns null from `AcquireLockAsync`, logs error

---

## Configuration Changes

### DI Registration (BEFORE)

```csharp
services.AddRedisDistributedLock(options => {
    options.ConnectionString = "localhost:6379";
});
```

**Implementation**:
```csharp
public static IServiceCollection AddRedisDistributedLock(
    this IServiceCollection services,
    Action<RedisOptions> configure)
{
    services.Configure(configure); // Register RedisOptions
    services.AddScoped<IDistributedLock, RedLock>();
    return services;
}
```

### DI Registration (AFTER)

```csharp
services.AddRedisDistributedLock(options => {
    options.ConnectionString = "localhost:6379"; // Or Sentinel connection string
});
```

**Implementation**:
```csharp
public static IServiceCollection AddRedisDistributedLock(
    this IServiceCollection services,
    Action<Juice.Extensions.Redis.RedisOptions> configure)
{
    services.TryAddRedisConnectionProvider(configure); // Register provider
    services.AddScoped<IDistributedLock, RedLock>();
    return services;
}
```

**Key Difference**: Provider registration added, RedisOptions namespace changed

---

## Relationship Diagram

```
┌──────────────────────────────────────────────────────────┐
│                    Package Structure                      │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  Juice.Locks (Core Abstractions)                        │
│  ┌─────────────────────────────────────┐               │
│  │ IDistributedLock                    │               │
│  │ ILock                               │               │
│  │ ILockInfo                           │               │
│  └─────────────────────────────────────┘               │
│                    △                                     │
│                    │ Implements                          │
│                    │                                     │
│  Juice.Locks.Redis (Redis Provider)                     │
│  ┌─────────────────────────────────────┐               │
│  │ RedLock                             │               │
│  │   - IRedisConnectionProvider        │───────┐       │
│  │   - ILogger                         │       │       │
│  │                                     │       │       │
│  │ DI Extensions:                      │       │       │
│  │   - AddRedisDistributedLock()       │       │       │
│  └─────────────────────────────────────┘       │       │
│                                                 │       │
│                                          Depends on     │
│                                                 │       │
│  Juice.Extensions.Redis (Connection Provider)  │       │
│  ┌─────────────────────────────────────┐       │       │
│  │ IRedisConnectionProvider            │←──────┘       │
│  │ RedisConnectionProvider (internal)  │               │
│  │ RedisOptions                        │               │
│  │                                     │               │
│  │ DI Extensions:                      │               │
│  │   - TryAddRedisConnectionProvider() │               │
│  └─────────────────────────────────────┘               │
│                    │                                     │
│                    │ Uses                                 │
│                    ▼                                     │
│  StackExchange.Redis (Redis Client)                     │
│  ┌─────────────────────────────────────┐               │
│  │ ConnectionMultiplexer               │               │
│  │ IConnectionMultiplexer              │               │
│  │ ConfigurationOptions                │               │
│  └─────────────────────────────────────┘               │
│                                                          │
└──────────────────────────────────────────────────────────┘
```

---

## Summary

This data model documents the **architectural refactoring** of RedLock to use IRedisConnectionProvider. The key insight is that **no new domain entities** are introduced; instead, existing components are rewired:

1. **RedLock** transitions from managing connections directly to consuming `IRedisConnectionProvider`
2. **IRedisConnectionProvider** becomes the connection lifecycle manager (Sentinel support, caching, reconnection)
3. **IDistributedLock interface** remains completely unchanged (contract preservation)
4. **Lock entries in Redis** remain identical in format (no migration needed)

**Design Goals Achieved**:
- ✅ Interface-First Architecture: IDistributedLock unchanged
- ✅ Provider Extensibility: Redis provider isolated, ShareFile unaffected
- ✅ Cross-Service Compatibility: No wire format changes, multi-targeting preserved
- ✅ Reliability: Sentinel adds resilience without changing atomicity guarantees
