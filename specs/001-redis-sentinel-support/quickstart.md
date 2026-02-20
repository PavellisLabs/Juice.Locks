# Quickstart Guide: Redis Sentinel Support

**Feature**: Redis Sentinel Support via IRedisConnectionProvider  
**Audience**: Developers upgrading or deploying Juice.Locks.Redis  
**Time to Complete**: 10-15 minutes

## Overview

This guide walks through upgrading Juice.Locks.Redis to version 9.0.0, which adds Redis Sentinel support for high-availability deployments. After this upgrade, you can use distributed locks with:
- Single Redis instances (existing scenario)
- Redis Sentinel clusters (new capability)

**Key Benefit**: Zero code changes to your lock usage; only configuration updates needed.

---

## Prerequisites

- Existing application using `Juice.Locks.Redis` 8.x
- .NET 6.0, 8.0, or 9.0 SDK
- Access to Redis instance or Sentinel cluster

---

## Step 1: Update Package Reference

Update your `.csproj` file:

```xml
<PackageReference Include="Juice.Locks.Redis" Version="9.0.0" />
```

Restore packages:
```bash
dotnet restore
```

**Expected**: Package downloads successfully, no additional dependencies required (Juice.Extensions.Redis is transitive).

---

## Step 2: Update Namespace Imports (If Needed)

**Only if** you directly reference `RedisOptions` class in your code:

### Before
```csharp
using Juice.Locks.Redis; // Old namespace for RedisOptions
```

### After
```csharp
using Juice.Extensions.Redis; // New namespace for RedisOptions
```

**Most applications won't need this** - `RedisOptions` is typically only used in `Startup.cs` configuration.

---

## Step 3: Configure Redis Connection

### Option A: Single Redis Instance (Existing Setup)

**No changes required** if you're staying with single instance:

```csharp
services.AddRedisDistributedLock(options => {
    options.ConnectionString = "localhost:6379,password=secret";
});
```

**Result**: Works identically to version 8.x - backward compatible.

---

### Option B: Upgrade to Redis Sentinel Cluster

Update connection string to include Sentinel endpoints and service name:

```csharp
services.AddRedisDistributedLock(options => {
    options.ConnectionString = 
        "sentinel1:26379,sentinel2:26379,sentinel3:26379," +
        "serviceName=mymaster,password=secret";
});
```

**Key Parameters**:
- **Sentinel endpoints**: `sentinel1:26379,sentinel2:26379,...` (at least 2 recommended)
- **serviceName**: Logical master name configured in Sentinel (e.g., `mymaster`)
- **password**: Authentication for Redis/Sentinel (if required)

**Optional Parameters**:
- `ssl=true`: Enable TLS encryption
- `connectTimeout=10000`: Connection timeout in milliseconds
- `abortConnect=false`: Retry failed connections (recommended)

---

## Step 4: Verify Configuration

### Test Single Instance Connection

```bash
redis-cli -h localhost -p 6379 -a secret ping
```

**Expected Output**: `PONG`

### Test Sentinel Connection

```bash
# Query Sentinel for master info
redis-cli -h sentinel1 -p 26379 SENTINEL get-master-addr-by-name mymaster
```

**Expected Output**:
```
1) "192.168.1.10"
2) "6379"
```

---

## Step 5: Update Application Code (No Changes Needed!)

Your existing lock usage remains **100% unchanged**:

```csharp
public class InventoryService(IDistributedLock distributedLock, ILogger<InventoryService> logger)
{
    public async Task UpdateInventoryAsync(string itemId)
    {
        var lockKey = $"inventory:item:{itemId}";
        var lockHandle = await distributedLock.AcquireLockAsync(
            lockKey,
            "inventory-service",
            TimeSpan.FromMinutes(5)
        );

        if (lockHandle == null)
        {
            logger.LogWarning("Could not acquire lock for {ItemId}", itemId);
            return;
        }

        try
        {
            // Critical section: update inventory
            logger.LogInformation("Lock acquired for {ItemId}", itemId);
            // ... your business logic
        }
        finally
        {
            await distributedLock.ReleaseLockAsync(lockHandle);
            logger.LogInformation("Lock released for {ItemId}", itemId);
        }
    }
}
```

**Why no changes?** The `IDistributedLock` interface hasn't changed - provider abstraction handles Sentinel internally.

---

## Step 6: Build and Run

```bash
dotnet build
dotnet run
```

**Check Logs** for connection confirmation:
```
[Information] Connected to Redis master via Connection String.
```

Or (Sentinel):
```
[Information] Connected to Redis master via Sentinel
```

---

## Testing Sentinel Failover (Optional)

### Simulate Master Failure

1. **Acquire a lock** from your application:
   ```csharp
   var lockHandle = await distributedLock.AcquireLockAsync("test-key", "test", TimeSpan.FromMinutes(10));
   ```

2. **Crash the Redis master**:
   ```bash
   redis-cli -h master-host -p 6379 DEBUG SEGFAULT
   ```

3. **Wait for Sentinel failover** (~1-5 seconds):
   ```bash
   redis-cli -h sentinel1 -p 26379 SENTINEL get-master-addr-by-name mymaster
   ```
   
   Output should show **new master IP**.

4. **Attempt new lock operation**:
   ```csharp
   var newLock = await distributedLock.AcquireLockAsync("another-key", "test", TimeSpan.FromMinutes(5));
   ```

**Expected Result**: New lock acquired successfully after failover completes.

---

## Deployment Considerations

### Zero-Downtime Upgrade

**Safe approach** for rolling deployment:

1. Deploy new version (9.0.0) to subset of instances
2. Both versions coexist (lock wire protocol unchanged)
3. Gradually roll out to all instances
4. Update connection strings to Sentinel (if migrating)

**Why it works**: Redis lock storage format identical between versions.

### Configuration via Environment Variables

Recommended for production:

```csharp
services.AddRedisDistributedLock(options => {
    options.ConnectionString = configuration["Redis:ConnectionString"];
});
```

**appsettings.Production.json**:
```json
{
  "Redis": {
    "ConnectionString": "sentinel1:26379,sentinel2:26379,sentinel3:26379,serviceName=mymaster,password=secret"
  }
}
```

**Environment variable override**:
```bash
export Redis__ConnectionString="sentinel-a:26379,sentinel-b:26379,serviceName=prod-master,password=secret"
```

---

## Troubleshooting

### Issue: "Failed to connect to Redis"

**Symptoms**: Application logs show connection errors at startup.

**Checklist**:
1. ✅ Redis/Sentinel endpoints are reachable (ping/telnet test)
2. ✅ Connection string syntax is correct (no spaces around commas)
3. ✅ Password is correct (if using authentication)
4. ✅ Firewall allows traffic on ports 6379 (Redis) / 26379 (Sentinel)

**Fix Example**:
```csharp
// Bad: spaces around commas
options.ConnectionString = "sentinel1:26379, sentinel2:26379";

// Good: no spaces
options.ConnectionString = "sentinel1:26379,sentinel2:26379,serviceName=mymaster";
```

---

### Issue: "Sentinel master resolution failed"

**Symptoms**: Logs show "serviceName 'mymaster' not found".

**Checklist**:
1. ✅ `serviceName` matches Sentinel configuration
2. ✅ Sentinel is monitoring the master

**Verify Sentinel Config**:
```bash
redis-cli -h sentinel1 -p 26379 SENTINEL masters
```

Look for your `serviceName` in output:
```
1) "name"
2) "mymaster"  # <- Must match your connection string
```

**Fix**: Update `serviceName` in connection string to match Sentinel config.

---

### Issue: Namespace compilation errors

**Symptoms**: `RedisOptions` not found after upgrade.

**Fix**: Update namespace import:
```csharp
using Juice.Extensions.Redis; // Changed from Juice.Locks.Redis
```

---

### Issue: Locks not releasing after failover

**Symptoms**: Operations hang or timeout after Redis master failover.

**Explanation**: During failover window (~1-5 seconds), operations may fail. This is expected.

**Best Practice**: Implement retry logic:
```csharp
for (int attempt = 0; attempt < 3; attempt++)
{
    var lockHandle = await distributedLock.AcquireLockAsync(key, issuer, expiration);
    if (lockHandle != null)
    {
        // Success
        break;
    }
    
    if (attempt < 2)
    {
        await Task.Delay(TimeSpan.FromSeconds(2)); // Wait for failover
    }
}
```

---

## Performance Expectations

### Latency

| Operation | Single Instance | Sentinel Cluster |
|-----------|----------------|------------------|
| First lock acquisition (cold start) | ~10-50ms | ~50-200ms |
| Subsequent operations (cached) | ~2-5ms | ~2-5ms |

**After connection established**, Sentinel and single instance have identical performance.

### Connection Count

- **Before (8.x)**: 1 connection per service instance
- **After (9.0)**: 1 connection per application (shared via provider)

**Benefit**: Reduced load on Redis server, especially in microservice architectures.

---

## Sentinel Setup (Quick Reference)

If you don't have Sentinel configured, here's a minimal setup:

### docker-compose.yml

```yaml
version: '3.8'

services:
  redis-master:
    image: redis:7
    ports:
      - "6379:6379"
    command: redis-server --requirepass secret

  redis-replica:
    image: redis:7
    command: redis-server --slaveof redis-master 6379 --masterauth secret --requirepass secret
    depends_on:
      - redis-master

  sentinel1:
    image: redis:7
    ports:
      - "26379:26379"
    command: >
      sh -c "echo 'sentinel monitor mymaster redis-master 6379 2' > /tmp/sentinel.conf &&
             echo 'sentinel auth-pass mymaster secret' >> /tmp/sentinel.conf &&
             echo 'sentinel down-after-milliseconds mymaster 5000' >> /tmp/sentinel.conf &&
             echo 'sentinel parallel-syncs mymaster 1' >> /tmp/sentinel.conf &&
             echo 'sentinel failover-timeout mymaster 10000' >> /tmp/sentinel.conf &&
             redis-sentinel /tmp/sentinel.conf"
    depends_on:
      - redis-master

  sentinel2:
    image: redis:7
    ports:
      - "26380:26379"
    command: >
      sh -c "echo 'sentinel monitor mymaster redis-master 6379 2' > /tmp/sentinel.conf &&
             echo 'sentinel auth-pass mymaster secret' >> /tmp/sentinel.conf &&
             redis-sentinel /tmp/sentinel.conf"
    depends_on:
      - redis-master

  sentinel3:
    image: redis:7
    ports:
      - "26381:26379"
    command: >
      sh -c "echo 'sentinel monitor mymaster redis-master 6379 2' > /tmp/sentinel.conf &&
             echo 'sentinel auth-pass mymaster secret' >> /tmp/sentinel.conf &&
             redis-sentinel /tmp/sentinel.conf"
    depends_on:
      - redis-master
```

**Start Cluster**:
```bash
docker-compose up -d
```

**Connection String for Above**:
```
localhost:26379,localhost:26380,localhost:26381,serviceName=mymaster,password=secret
```

---

## Next Steps

- ✅ Deploy to dev environment and test
- ✅ Run load tests to verify performance (SC-003: stable connection count)
- ✅ Simulate failover in staging (SC-002: 95%+ success rate)
- ✅ Update production connection strings
- ✅ Monitor logs for connection health

**Documentation**: See [data-model.md](data-model.md) for architectural details.

---

## Summary

**What Changed**:
- ✅ Package upgraded to 9.0.0
- ✅ `RedisOptions` namespace updated (minor breaking change)
- ✅ Connection string format supports Sentinel

**What Stayed the Same**:
- ✅ `IDistributedLock` interface and usage
- ✅ Lock acquisition/release behavior
- ✅ Performance characteristics (within 10%)
- ✅ Wire protocol (zero-downtime upgrades)

**Time Investment**: 10-15 minutes for upgrade + testing.

**ROI**: High-availability locking for production microservices!
