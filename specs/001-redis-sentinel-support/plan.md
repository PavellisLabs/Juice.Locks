# Implementation Plan: Redis Sentinel Support via IRedisConnectionProvider

**Branch**: `001-redis-sentinel-support` | **Date**: 2026-02-20 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/001-redis-sentinel-support/spec.md`

**Note**: This template is filled in by the `/speckit.plan` command. See `.specify/templates/plan-template.md` for the execution workflow.

## Summary

Re-implement the RedLock class in Juice.Locks.Redis to use IRedisConnectionProvider from Juice.Extensions.Redis package instead of directly managing ConnectionMultiplexer instances. This enables Redis Sentinel support for high-availability deployments while maintaining backward compatibility with single-instance Redis configurations. The connection provider abstracts connection management, pooling, and Sentinel master resolution.

## Technical Context

**Language/Version**: C# / .NET 6.0, 8.0, 9.0 (multi-targeting)  
**Primary Dependencies**: 
- StackExchange.Redis 2.8.* (Redis client library)
- Juice.Extensions.Redis (provides IRedisConnectionProvider interface)
- Microsoft.Extensions.Logging.Abstractions (logging)
- Microsoft.Extensions.Options (configuration)
- Microsoft.Extensions.DependencyInjection.Abstractions (DI integration)

**Storage**: Redis (in-memory key-value store with optional persistence)  
**Testing**: xUnit 2.9.* with integration tests for Redis and Sentinel scenarios  
**Target Platform**: Any platform supporting .NET 6/8/9 (Linux, Windows, macOS)  
**Project Type**: Library (NuGet package Juice.Locks.Redis)  
**Performance Goals**: 
- Lock acquisition latency remains within 10% of current implementation (typically <5ms for local Redis)
- Support 100+ locks/second per instance without connection pool exhaustion
- Sentinel failover detection within Redis client's configured timeouts (typically 1-5 seconds)

**Constraints**: 
- MUST maintain IDistributedLock interface contract (no breaking changes to public API)
- MUST support both single-instance and Sentinel configurations
- MUST NOT cache ConnectionMultiplexer (provider manages lifecycle)
- Synchronous ReleaseLock method may need deprecation due to async-only provider

**Scale/Scope**: 
- Single class refactoring (RedLock.cs, ~185 lines)
- Add dependency on Juice.Extensions.Redis package
- Update DI registration extension methods
- Preserve existing Lua scripts and lock logic
- Update integration tests for Sentinel scenarios

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

### I. Interface-First Architecture ✅ PASS

- **Compliance**: IDistributedLock interface remains unchanged; only RedLock implementation changes
- **Evidence**: FR-001 specifies implementation change only; all lock methods (AcquireLockAsync, ReleaseLock, etc.) maintain existing signatures
- **Impact**: Consumers using IDistributedLock see no API changes
- **Post-Design Verification**: [contracts/IDistributedLock.md](contracts/IDistributedLock.md) documents zero changes to interface contract; [data-model.md](data-model.md) confirms implementation-only refactoring

### II. Provider Extensibility ✅ PASS

- **Compliance**: Change is isolated to Juice.Locks.Redis package; ShareFile and InMemory providers unaffected
- **Evidence**: RedLock class is in separate package; FR-012 adds dependency on Juice.Extensions.Redis without modifying core Juice.Locks
- **Impact**: Other providers continue working; no cross-provider dependencies introduced
- **Post-Design Verification**: Project structure shows no changes to Juice.Locks core or other providers; dependency graph in [data-model.md](data-model.md) shows clear separation

### III. Cross-Service Compatibility (NON-NEGOTIABLE) ✅ PASS

- **Compliance**: Multi-targeting (net6.0, net8.0, net9.0) preserved; lock state compatibility unchanged
- **Evidence**: IRedisConnectionProvider available in all target frameworks; Redis wire protocol unchanged; lock keys/values remain compatible
- **Impact**: Services on different frameworks continue interoperating correctly
- **Post-Design Verification**: [data-model.md](data-model.md) confirms Redis storage format unchanged; zero-downtime upgrade supported; [quickstart.md](quickstart.md) documents rolling deployment safety

### IV. Reliability Over Features ✅ PASS

- **Compliance**: Atomic operations preserved (FR-010 maintains Lua scripts); explicit failure handling (FR-004 returns null on failures); no silent failures introduced
- **Evidence**: Existing lock expiration and atomic release logic unchanged; connection failures logged (FR-011); provider handles connection retries
- **Impact**: Reliability characteristics maintained; Sentinel adds resilience without compromising atomicity
- **Post-Design Verification**: [research.md](research.md) Decision 7 specifies error handling patterns; [contracts/IDistributedLock.md](contracts/IDistributedLock.md) documents null-return-on-failure contract preservation

### V. Test Coverage for Distributed Scenarios ✅ PASS

- **Compliance**: Integration tests required for Sentinel failover (US2 acceptance scenarios); existing unit tests preserved (SC-005)
- **Evidence**: User Story 2 explicitly requires failover simulation tests; User Story 3 requires connection lifecycle tests under load
- **Impact**: Test coverage expanded to include Sentinel scenarios; existing test contracts maintained
- **Post-Design Verification**: [research.md](research.md) Testing Strategy section defines 4 integration test types including Sentinel failover simulation; [quickstart.md](quickstart.md) includes manual testing procedure

**GATE STATUS**: ✅ **PASS** - All constitutional principles satisfied after Phase 1 design completion. Ready for implementation (Phase 2).

## Project Structure

### Documentation (this feature)

```text
specs/001-redis-sentinel-support/
├── plan.md              # This file (/speckit.plan command output)
├── research.md          # Phase 0 output (/speckit.plan command)
├── data-model.md        # Phase 1 output (/speckit.plan command)
├── quickstart.md        # Phase 1 output (/speckit.plan command)
├── contracts/           # Phase 1 output (/speckit.plan command)
└── tasks.md             # Phase 2 output (/speckit.tasks command - NOT created by /speckit.plan)
```

### Source Code (repository root)

```text
src/
├── Juice.Locks/                      # Core abstractions (unchanged)
│   ├── IDistributedLock.cs          # Lock interface (no changes)
│   ├── ILock.cs                     # Lock handle interface
│   └── ILockInfo.cs                 # Lock metadata interface
│
├── Juice.Locks.Redis/               # Redis provider (MODIFIED)
│   ├── RedLock.cs                   # Main implementation (refactored to use IRedisConnectionProvider)
│   ├── RedisOptions.cs              # Configuration (potentially deprecated/simplified)
│   └── DependencyInjection/         # DI extensions (updated for provider registration)
│       └── RedisServiceCollectionExtensions.cs
│
└── Juice.Locks.ShareFile/           # File-based provider (unchanged)
    └── FileLocker.cs

test/
├── Juice.Locks.Tests/
│   ├── LockTest.cs                  # Existing tests (DI setup updated)
│   ├── RedLockIntegrationTests.cs   # New: Single Redis instance tests
│   └── RedisSentinelTests.cs        # New: Sentinel failover tests

build/                                # Build artifacts (unchanged)
```

**Structure Decision**: This is a library project following Option 1 (Single project) structure. The change is scoped to the Juice.Locks.Redis project only, specifically the RedLock class and its DI registration. Core abstractions in Juice.Locks remain untouched, preserving interface contracts. ShareFile provider is completely unaffected. Tests expand to cover Sentinel scenarios while maintaining existing test contracts.

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

**N/A** - All Constitution Check gates passed. No violations to justify.
