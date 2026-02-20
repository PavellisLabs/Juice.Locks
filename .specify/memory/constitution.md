<!--
  Sync Impact Report
  ==================
  Version: 1.0.0 (Initial Constitution)
  Date: 2026-02-20
  
  Changes:
  - Initial constitution created from template
  - All placeholders filled with project-specific values
  - Five core principles defined for distributed locking library
  - Technology stack and governance rules established
  
  Templates Status:
  ✅ plan-template.md - reviewed, compatible
  ✅ spec-template.md - reviewed, compatible
  ✅ tasks-template.md - reviewed, compatible
  
  Follow-up: None required
-->

# Juice.Locks Constitution

## Core Principles

### I. Interface-First Architecture

**Rule**: All locking functionality MUST be exposed through the `IDistributedLock` interface; Implementation details MUST remain abstracted from consumers; New lock providers MUST implement the standard interface contract without breaking existing integrations.

**Rationale**: Microservices depend on consistent locking behavior regardless of the underlying storage mechanism. Interface abstraction enables seamless provider switching (Redis ↔ ShareFile) without consumer code changes, critical for distributed systems resilience.

### II. Provider Extensibility

**Rule**: Each lock provider (Redis, ShareFile, etc.) MUST be a separate package with clear dependencies; Providers MUST NOT depend on each other; New providers MUST be addable without modifying core library code; All providers MUST handle lock expiration, renewal, and release consistently.

**Rationale**: Different deployment environments require different locking strategies. Redis for high-throughput scenarios, shared files for simpler deployments. Extensibility ensures the library adapts to diverse microservice architectures without forcing unnecessary dependencies.

### III. Cross-Service Compatibility (NON-NEGOTIABLE)

**Rule**: Library MUST support net6.0, net8.0, and net9.0 frameworks; Lock state MUST be verifiable across service boundaries; Lock acquisition and release MUST work correctly when called from different microservices; No platform-specific dependencies that break cross-service operation.

**Rationale**: Microservices run on different .NET versions across organizational boundaries. A lock acquired by a .NET 6 service must be visible and releasable by a .NET 9 service. This is foundational for preventing distributed race conditions.

### IV. Reliability Over Features

**Rule**: Lock operations MUST be atomic and idempotent; Failures MUST be explicit (no silent failures); Lock expiration MUST prevent deadlocks; Error conditions MUST be detectable by consumers; No feature additions that compromise these guarantees.

**Rationale**: Distributed locks are critical infrastructure. Silent failures or race conditions cascade across microservices causing data corruption. Simplicity and correctness outweigh feature richness. When in doubt, fail explicitly.

### V. Test Coverage for Distributed Scenarios

**Rule**: Unit tests MUST verify interface contracts; Integration tests MUST cover cross-process lock acquisition and release; Provider-specific tests MUST validate Redis/ShareFile behavior under failure scenarios; Tests MUST simulate lock expiration, service crashes, and concurrent access.

**Rationale**: Distributed locking bugs are non-deterministic and difficult to debug in production. Comprehensive testing catches race conditions, deadlocks, and provider-specific issues before they impact microservices in production environments.

## Technology Stack Requirements

**Frameworks**: .NET 6.0, 8.0, 9.0 (multi-targeting required)  
**Dependencies**: Microsoft.Extensions.Logging.Abstractions, Microsoft.Extensions.Options (core); StackExchange.Redis (Redis provider); System.IO (ShareFile provider)  
**NuGet Packaging**: Each project MUST produce a separate NuGet package (Juice.Locks, Juice.Locks.Redis, Juice.Locks.ShareFile)  
**API Surface**: All public APIs MUST use nullable reference types; Async/await patterns required for I/O operations  
**Breaking Changes**: Follow semantic versioning (MAJOR.MINOR.PATCH); Document breaking changes in release notes

## Development Standards

**Code Organization**: 
- Core abstractions in `Juice.Locks` project
- Provider implementations in separate projects (Juice.Locks.Redis, Juice.Locks.ShareFile)
- Tests in `Juice.Locks.Tests` project with clear separation of unit/integration tests

**Quality Gates**:
- All public APIs MUST have XML documentation comments
- New providers MUST include usage examples
- Breaking changes require migration guide
- Performance regressions MUST be justified

**Dependency Injection**: All lock providers MUST integrate with Microsoft.Extensions.DependencyInjection; Configuration via Options pattern required

## Governance

This constitution defines the architectural principles and development standards for Juice.Locks. All code changes, feature additions, and provider implementations must align with these principles.

**Amendment Process**: Constitution changes require documented rationale and impact analysis on existing consumers; Versions follow semantic versioning (MAJOR for breaking principle changes, MINOR for new principles, PATCH for clarifications); Changes propagate to all template files.

**Compliance**: Code reviews verify adherence to Interface-First and Provider Extensibility principles; Integration tests validate Cross-Service Compatibility; Performance tests ensure Reliability guarantees hold under load.

**Version Control**: Constitution version increments with each amendment; Sync Impact Report documents template compatibility; Historical versions tracked in git for audit trail.

**Version**: 1.0.0 | **Ratified**: 2026-02-20 | **Last Amended**: 2026-02-20
