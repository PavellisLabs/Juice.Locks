# Tasks: Redis Sentinel Support via IRedisConnectionProvider

**Input**: Design documents from `/specs/001-redis-sentinel-support/`  
**Prerequisites**: [plan.md](plan.md) (required), [spec.md](spec.md) (required), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/)

**Feature**: Re-implement RedLock to use IRedisConnectionProvider for Redis Sentinel support  
**Branch**: `001-redis-sentinel-support`  
**Target**: Juice.Locks.Redis package refactoring

## Format: `- [ ] [ID] [P?] [Story?] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2, US3)
- Include exact file paths in descriptions

## Path Conventions

This is a library project. Paths relative to repository root:
- **Source**: `src/Juice.Locks.Redis/`
- **Tests**: `test/Juice.Locks.Tests/`
- **Build**: `build/`

---

## Phase 1: Setup (Project Dependencies)

**Purpose**: Add required dependencies and prepare project for refactoring

- [X] T001 Add PackageReference for Juice.Extensions.Redis to src/Juice.Locks.Redis/Juice.Locks.Redis.csproj
- [X] T002 [P] Verify StackExchange.Redis version matches RedisVersion from Directory.Build.props (2.8.*)
- [X] T003 [P] Add using statement for Juice.Extensions.Redis namespace in src/Juice.Locks.Redis/RedLock.cs
- [X] T004 Restore NuGet packages and verify no dependency conflicts

**Checkpoint**: Dependencies resolved, project compiles with new package reference

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core refactoring that MUST be complete before ANY user story implementation

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T005 Remove static `configuration` field from RedLock class in src/Juice.Locks.Redis/RedLock.cs
- [X] T006 Remove `Lazy<ConnectionMultiplexer> lazyConnection` field from RedLock class in src/Juice.Locks.Redis/RedLock.cs
- [X] T007 Add `IRedisConnectionProvider _connectionProvider` field to RedLock class in src/Juice.Locks.Redis/RedLock.cs
- [X] T008 Update RedLock constructor to accept IRedisConnectionProvider instead of IOptions<RedisOptions> in src/Juice.Locks.Redis/RedLock.cs
- [X] T009 Remove Connection property accessor from RedLock class in src/Juice.Locks.Redis/RedLock.cs

**Checkpoint**: RedLock class structure updated to use provider pattern - ready for method implementations

---

## Phase 3: User Story 1 - Basic Redis Lock with Connection Provider (Priority: P1) 🎯 MVP

**Goal**: Implement connection provider usage in all lock operations for single Redis instance support

**Independent Test**: Acquire lock via provider with single Redis instance, verify exclusive ownership, release lock, verify second acquisition succeeds

### Implementation for User Story 1

- [ ] T010 [P] [US1] Refactor AcquireLockAsync to call `await _connectionProvider.GetConnectionAsync()` in src/Juice.Locks.Redis/RedLock.cs
- [ ] T011 [P] [US1] Refactor ReleaseLock to call `_connectionProvider.GetConnectionAsync().GetAwaiter().GetResult()` in src/Juice.Locks.Redis/RedLock.cs
- [ ] T012 [P] [US1] Refactor ReleaseLockAsync(ILock) to call `await _connectionProvider.GetConnectionAsync()` in src/Juice.Locks.Redis/RedLock.cs
- [ ] T013 [P] [US1] Refactor ReleaseLockAsync(string) to call `await _connectionProvider.GetConnectionAsync()` in src/Juice.Locks.Redis/RedLock.cs
- [ ] T014 [P] [US1] Refactor GetLockInfoAsync to call `await _connectionProvider.GetConnectionAsync()` in src/Juice.Locks.Redis/RedLock.cs
- [ ] T015 [US1] Update error handling in all methods to catch RedisConnectionException and log with context in src/Juice.Locks.Redis/RedLock.cs
- [ ] T016 [US1] Update DI extension method AddRedisDistributedLock to call TryAddRedisConnectionProvider in src/Juice.Locks.Redis/DependencyInjection/RedisServiceCollectionExtensions.cs
- [ ] T017 [US1] Update namespace imports from Juice.Locks.Redis to Juice.Extensions.Redis for RedisOptions in src/Juice.Locks.Redis/DependencyInjection/RedisServiceCollectionExtensions.cs
- [ ] T018 [US1] Mark local RedisOptions class as obsolete or remove it from src/Juice.Locks.Redis/RedisOptions.cs
- [ ] T019 [US1] Update existing unit tests to mock IRedisConnectionProvider instead of IOptions<RedisOptions> in test/Juice.Locks.Tests/LockTest.cs

**Checkpoint**: At this point, User Story 1 should be fully functional - locks work with single Redis instance via provider

---

## Phase 4: User Story 2 - Redis Sentinel High Availability (Priority: P2)

**Goal**: Verify Sentinel support works correctly and survives failovers

**Independent Test**: Configure Sentinel connection string, simulate master failover, verify lock operations resume after failover

### Implementation for User Story 2

- [ ] T020 [P] [US2] Create integration test RedLockSentinelTests.cs in test/Juice.Locks.Tests/
- [ ] T021 [US2] Implement test: AcquireLock_WithSentinelConfig_AcquiresFromMaster in test/Juice.Locks.Tests/RedLockSentinelTests.cs
- [ ] T022 [US2] Implement test: LockOperations_DuringSentinelFailover_RecoverAfterFailover in test/Juice.Locks.Tests/RedLockSentinelTests.cs
- [ ] T023 [US2] Implement test: ProviderInitialization_WithSentinelEndpoints_ResolvesCurrentMaster in test/Juice.Locks.Tests/RedLockSentinelTests.cs
- [ ] T024 [US2] Add Docker Compose file for Sentinel test cluster (1 master, 1 replica, 3 sentinels) in test/Juice.Locks.Tests/docker-compose.sentinel.yml
- [ ] T025 [US2] Document Sentinel connection string format in quickstart.md examples section

**Checkpoint**: Sentinel integration tests pass, failover scenarios validated

---

## Phase 5: User Story 3 - Connection Lifecycle Management (Priority: P3)

**Goal**: Verify connection pooling efficiency and absence of leaks under load

**Independent Test**: Run 1000 concurrent lock operations, monitor Redis connection count, verify stability

### Implementation for User Story 3

- [ ] T026 [P] [US3] Create integration test RedLockConnectionLifecycleTests.cs in test/Juice.Locks.Tests/
- [ ] T027 [US3] Implement test: ConcurrentLockOperations_ReuseConnection_StableConnectionCount in test/Juice.Locks.Tests/RedLockConnectionLifecycleTests.cs
- [ ] T028 [US3] Implement test: ProviderDisposal_OnAppShutdown_ClosesConnections in test/Juice.Locks.Tests/RedLockConnectionLifecycleTests.cs
- [ ] T029 [US3] Implement test: ConnectionFailure_ThenRestore_OperationsResume in test/Juice.Locks.Tests/RedLockConnectionLifecycleTests.cs
- [ ] T030 [US3] Add load test that acquires/releases 1000 locks and measures connection stability in test/Juice.Locks.Tests/RedLockConnectionLifecycleTests.cs

**Checkpoint**: Connection lifecycle tests pass, no leaks detected under load

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Final validation, documentation, and quality improvements

- [ ] T031 [P] Update XML documentation comments in RedLock.cs to reflect provider usage
- [ ] T032 [P] Add logging statements for connection acquisition failures with structured logging
- [ ] T033 [P] Update README.md with Sentinel configuration examples
- [ ] T034 Run all existing tests and verify 100% pass rate (SC-005 validation)
- [ ] T035 Run performance benchmarks to verify <10% latency impact (SC-004 validation)
- [ ] T036 [P] Add migration guide for consumers upgrading from 8.x to 9.0
- [ ] T037 [P] Update CHANGELOG.md with breaking changes and new features
- [ ] T038 Perform code review checklist: null checks, error handling, logging coverage
- [ ] T039 Validate all Functional Requirements (FR-001 through FR-012) are implemented
- [ ] T040 Final smoke test: Deploy to local environment and test both single instance and Sentinel scenarios

**Checkpoint**: Feature complete, all tests pass, documentation updated, ready for PR

---

## Implementation Strategy

### MVP First (Phase 3 - User Story 1)

The MVP delivers:
- ✅ Connection provider integration
- ✅ Single Redis instance support (backward compatibility)
- ✅ All lock operations working via provider
- ✅ Updated DI registration
- ✅ Existing tests passing

**After MVP**: Application can be deployed with provider-based locking. Sentinel support (US2) adds resilience, and lifecycle tests (US3) validate production readiness.

### Incremental Delivery

Each user story is independently deliverable:
1. **US1 (P1)**: Core functionality - can ship to production with single Redis
2. **US2 (P2)**: HA support - enables Sentinel deployments
3. **US3 (P3)**: Production validation - load testing and lifecycle verification

### Parallel Execution Opportunities

#### During Phase 3 (US1 Implementation)
Can work in parallel:
- T010-T014: Method refactoring (different methods in RedLock.cs)
- T018: RedisOptions cleanup
- T019: Test updates

#### During Phase 4 (US2 Implementation)
Can work in parallel:
- T020-T023: Individual test case implementations
- T024: Docker Compose setup
- T025: Documentation updates

#### During Phase 6 (Polish)
Can work in parallel:
- T031: XML documentation
- T032: Logging improvements
- T033: README updates
- T036: Migration guide
- T037: CHANGELOG updates

**Estimated Parallelization Savings**: ~30-40% reduction in sequential time

---

## Dependencies

### Task Dependency Graph

```
T001-T004 (Setup)
    ↓
T005-T009 (Foundation) ← BLOCKING
    ↓
    ├→ T010-T019 (US1) ← MVP
    │       ↓
    ├→ T020-T025 (US2)
    │       ↓
    └→ T026-T030 (US3)
            ↓
        T031-T040 (Polish)
```

### User Story Completion Order

1. **US1 (P1)** - Must complete first (foundation for US2 and US3)
2. **US2 (P2)** - Can start after US1 complete (adds Sentinel tests)
3. **US3 (P3)** - Can start after US1 complete (adds lifecycle tests)

**Note**: US2 and US3 can be developed in parallel after US1 is complete.

### Blocking Tasks

- **T005-T009** (Foundation): Block all user story work
- **T010-T019** (US1): Block US2 and US3
- **T034** (Test validation): Blocks final smoke test (T040)

---

## Validation Checklist

### Constitution Compliance

- [ ] Interface-First Architecture: IDistributedLock interface unchanged (verify with T034)
- [ ] Provider Extensibility: ShareFile and InMemory providers unaffected (verify no changes outside Juice.Locks.Redis)
- [ ] Cross-Service Compatibility: Multi-targeting preserved, wire protocol unchanged (verify T034 tests pass across frameworks)
- [ ] Reliability Over Features: Atomic operations preserved, explicit failures (verify T015 error handling)
- [ ] Test Coverage: Integration tests for distributed scenarios (verify T020-T030 cover failover and concurrency)

### Success Criteria Validation

- [ ] SC-001: Zero-downtime upgrade (verify wire protocol unchanged in T034)
- [ ] SC-002: 95%+ success during failover (verify with T022 failover test)
- [ ] SC-003: Stable connection count (verify with T027 load test)
- [ ] SC-004: <10% latency impact (verify with T035 benchmarks)
- [ ] SC-005: Existing tests pass (verify with T034)
- [ ] SC-006: Clear error messages (verify T032 logging statements)
- [ ] SC-007: 15-minute quickstart (quickstart.md already delivered)

### Functional Requirements Coverage

| Requirement | Tasks | Validation |
|-------------|-------|------------|
| FR-001 | T007-T014 | RedLock uses IRedisConnectionProvider |
| FR-002 | T010, T021 | Single instance works via provider |
| FR-003 | T021-T023 | Sentinel configuration detected and works |
| FR-004 | T015 | Exceptions caught, null returned, errors logged |
| FR-005 | T011-T013 | Release methods use provider |
| FR-006 | T014 | GetLockInfoAsync uses provider |
| FR-007 | T010 | Renewal logic preserved in AcquireLockAsync |
| FR-008 | T010-T014 | Methods never dispose connection |
| FR-009 | T008 | Constructor accepts IRedisConnectionProvider |
| FR-010 | T011-T013 | Lua scripts execute via provider connection |
| FR-011 | T015, T032 | Connection failures logged with context |
| FR-012 | T001 | Juice.Extensions.Redis dependency added |

---

## Task Summary

**Total Tasks**: 40  
**MVP Tasks** (Phase 1-3): 19 tasks  
**Full Feature Tasks**: 40 tasks

**Tasks by User Story**:
- Setup: 4 tasks
- Foundation: 5 tasks (blocking)
- US1 (P1): 10 tasks
- US2 (P2): 6 tasks
- US3 (P3): 5 tasks
- Polish: 10 tasks

**Parallelizable Tasks**: 15 tasks marked with [P]

**Estimated Timeline**:
- Sequential execution: ~12-15 hours
- With parallelization: ~8-10 hours
- MVP only: ~5-6 hours

---

## Format Validation

✅ All tasks follow checklist format: `- [ ] [TaskID] [P?] [Story?] Description with file path`  
✅ Sequential Task IDs: T001-T040  
✅ [P] markers on parallelizable tasks  
✅ [US#] labels on user story phase tasks  
✅ File paths included in descriptions  
✅ Phases organized by user story  
✅ Each phase has independent test criteria

**Ready for implementation via `/speckit.tasks` workflow** ✅
