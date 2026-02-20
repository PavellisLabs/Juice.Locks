# Feature Specification: Redis Sentinel Support via IRedisConnectionProvider

**Feature Branch**: `001-redis-sentinel-support`  
**Created**: 2026-02-20  
**Status**: Draft  
**Input**: User description: "Re-implement Redis lock using IRedisConnectionProvider to support sentinel connection"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Basic Redis Lock with Connection Provider (Priority: P1)

A microservice needs to acquire and release distributed locks using a standard Redis instance. The lock provider obtains Redis connections through the IRedisConnectionProvider interface instead of managing connections directly.

**Why this priority**: This is the foundation for all Redis locking scenarios. Without this working, no other features can function. It's backward-compatible with existing single-instance Redis deployments.

**Independent Test**: Deploy a microservice with a single Redis instance, configure IRedisConnectionProvider, acquire a lock for a resource key, verify lock is held exclusively, release the lock, verify another service can acquire it.

**Acceptance Scenarios**:

1. **Given** a microservice configured with IRedisConnectionProvider for a single Redis instance, **When** the service calls AcquireLockAsync with a unique key, **Then** a lock is successfully acquired and other services cannot acquire the same lock
2. **Given** a lock is held by service A, **When** service A calls ReleaseLockAsync, **Then** the lock is released and service B can successfully acquire it
3. **Given** a lock has expired (TTL elapsed), **When** service B attempts to acquire the same key, **Then** the lock is acquired successfully without manual release
4. **Given** service A holds a lock and calls AcquireLockAsync again with the same issuer, **When** the lock is still valid, **Then** the lock expiration is renewed

---

### User Story 2 - Redis Sentinel High Availability (Priority: P2)

A production microservice deployment uses Redis Sentinel for automatic failover. The lock provider must acquire and maintain locks correctly even when the master Redis node changes due to failover.

**Why this priority**: High availability is critical for production environments. Without Sentinel support, organizations cannot use this library in HA Redis deployments, limiting production adoption.

**Independent Test**: Configure IRedisConnectionProvider with Redis Sentinel endpoints, simulate a master failover, verify locks acquired before failover remain valid and new locks can be acquired after failover completes.

**Acceptance Scenarios**:

1. **Given** Redis Sentinel cluster with 3 sentinels monitoring master/replica, **When** a microservice acquires a lock using Sentinel configuration, **Then** the lock is acquired from the current master node
2. **Given** a lock is held and Redis master fails over to replica, **When** the service attempts lock operations after failover, **Then** operations succeed against the new master without connection errors
3. **Given** Sentinel configuration with master name and sentinel endpoints, **When** IRedisConnectionProvider is initialized, **Then** the provider correctly resolves the current master node

---

### User Story 3 - Connection Lifecycle Management (Priority: P3)

Multiple lock operations across the application reuse Redis connections efficiently. The connection provider manages connection pooling, and the lock implementation does not create connection leaks.

**Why this priority**: Connection leaks and excessive connections degrade performance and can exhaust Redis max connections. Proper lifecycle management ensures production stability.

**Independent Test**: Run load test with 1000 concurrent lock operations, monitor Redis connection count, verify connections remain constant and no connections leak after operations complete.

**Acceptance Scenarios**:

1. **Given** 100 concurrent lock acquisition requests, **When** all complete successfully, **Then** Redis connection count does not exceed the configured pool size
2. **Given** a lock provider is disposed, **When** the application shuts down, **Then** all Redis connections are properly closed
3. **Given** intermittent Redis connection failures, **When** connection is restored, **Then** lock operations resume without manual intervention

---

### Edge Cases

- What happens when IRedisConnectionProvider.GetConnectionAsync() throws an exception (Redis unreachable)?
- How does the system handle network partitions where lock holder loses connection but lock hasn't expired?
- What occurs if Sentinel configuration is invalid (wrong master name, unreachable sentinels)?
- How are locks handled when lock expiration occurs during an operation?
- What happens if the same issuer attempts to acquire the same lock concurrently?

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: RedLock implementation MUST use IRedisConnectionProvider to obtain Redis connections instead of creating ConnectionMultiplexer directly
- **FR-002**: Lock acquisition MUST work with IRedisConnectionProvider configured for single Redis instance (backward compatibility)
- **FR-003**: Lock acquisition MUST work with IRedisConnectionProvider configured for Redis Sentinel clusters
- **FR-004**: System MUST handle Redis connection failures gracefully by returning null from AcquireLockAsync rather than throwing unhandled exceptions
- **FR-005**: Lock release operations (ReleaseLock, ReleaseLockAsync) MUST use connections from IRedisConnectionProvider
- **FR-006**: GetLockInfoAsync operation MUST use connections from IRedisConnectionProvider
- **FR-007**: Lock expiration renewal logic (when same issuer re-acquires) MUST continue to function with provider-based connections
- **FR-008**: System MUST NOT dispose or close connections obtained from IRedisConnectionProvider (provider manages lifecycle)
- **FR-009**: RedLock MUST accept IRedisConnectionProvider via dependency injection constructor parameter
- **FR-010**: Existing Lua scripts for atomic lock release MUST execute correctly using provider-based connections
- **FR-011**: System MUST log connection acquisition failures with sufficient context for debugging
- **FR-012**: Package MUST add dependency on Juice.Extensions.Redis for IRedisConnectionProvider interface

### Key Entities

- **IRedisConnectionProvider**: Interface from Juice.Extensions.Redis that provides async connection access. Supports both simple connection strings and Redis Sentinel configurations. Manages connection lifecycle including pooling and disposal.
- **ConnectionMultiplexer**: StackExchange.Redis connection object obtained from provider. Used for all Redis operations (StringSet, ScriptEvaluate, etc.). Provider controls its creation and disposal.
- **Lock**: Represents acquired distributed lock with key, issuer, and expiration. Unchanged from current implementation but acquired using provider-based connections.
- **RedisOptions**: Configuration object that previously held connection string. May need modification or removal since connection configuration moves to IRedisConnectionProvider registration.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Existing applications using Juice.Locks.Redis can upgrade to new version without code changes (only DI registration changes for IRedisConnectionProvider)
- **SC-002**: Lock acquire operations complete successfully in Sentinel configuration with master failover occurring mid-test (95%+ success rate across 1000 operations)
- **SC-003**: Redis connection count remains stable (within ±2 connections) during 10 minute load test with 100 locks/second acquisition rate
- **SC-004**: Lock operations have identical latency characteristics (within 10% p95 latency) compared to current direct connection implementation
- **SC-005**: All existing unit and integration tests pass without modification to test logic (only DI setup changes)
- **SC-006**: System logs clear error messages when Redis is unreachable, identifying connection provider as failure point (100% of failure scenarios)
- **SC-007**: Documentation includes working Sentinel configuration example that readers can deploy and verify in under 15 minutes

## Assumptions

- **A-001**: IRedisConnectionProvider is available from Juice.Extensions.Redis package and implements both simple connection string and Sentinel configuration support
- **A-002**: Connection provider manages connection pooling, so RedLock should request connections per operation rather than caching a single connection
- **A-003**: Existing RedisOptions class may become obsolete if connection configuration moves entirely to provider registration
- **A-004**: Backward compatibility is a high priority - applications should be able to migrate with minimal breaking changes
- **A-005**: Lock semantics (acquire, release, expiration) remain unchanged - only the connection mechanism changes
- **A-006**: IRedisConnectionProvider follows async patterns (GetConnectionAsync), so synchronous operations like ReleaseLock may need to use async-over-sync or be deprecated
- **A-007**: Provider implementation handles connection failures and retries, so RedLock can treat connection acquisition failures as unrecoverable for that operation
