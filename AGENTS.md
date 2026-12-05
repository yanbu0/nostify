# Agent Instructions

## Repository-wide guidance

These instructions apply to all work in this repository. Nostify is a .NET 10 C# library for event-sourced/CQRS microservices using Azure Functions, Cosmos DB, and Kafka or Event Hubs. Preserve published source, binary, serialization, event-stream, and persistence contracts unless a task explicitly requires a breaking change.

## Required development workflow

1. Inspect the relevant implementation, callers, public contracts, specification, templates, analyzer behavior, and existing tests before designing a change.
2. For complex tasks, create a temporary Markdown plan file before implementation. Make the plan detailed and actionable, and keep it current by checking off work as it completes. Record enough context, decisions, validation steps, and remaining work that another agent can resume safely after an interruption without relying on conversation history. Partition the plan into independently executable workstreams with explicit ownership, status, dependencies, and file/edit boundaries so multiple agents can work concurrently without conflicting edits; update those fields whenever coordination or scope changes.
3. Write or update tests first. Run them and confirm that they fail for the expected reason before changing production code.
4. Implement the smallest change that satisfies the tests while preserving established behavior and compatibility.
5. Run focused tests during implementation. Then validate in a separate session or independent verification pass, running the complete relevant suite. If separate sessions are unavailable, use separate terminal invocations and distinguish the implementation and final-validation passes.
6. **MANDATORY CLEANUP:** Before completion, delete every temporary test output directory and generated artifact created during the task, including the temporary Markdown plan file for complex tasks, custom `OutputPath` directories, root-level `TestOutput`/`test-output`, temporary coverage/results directories, local template-install artifacts, and equivalents. Identify each path, delete it after final use, and explicitly verify cleanup succeeded, including verifying that the temporary plan file no longer exists.
7. Report commands run, test totals, failures, skipped tests, and unrelated/pre-existing warnings. Never claim validation that was not performed.

Do not complete a task until focused validation, the relevant full-suite validation, and the cleanup gate have all succeeded. Keep changes scoped; do not reformat or edit unrelated files.

## Repository map

- `nostify.csproj`: packable `nostify` library, targeting `net10.0`; compiles production code under `src/`, embeds the protobuf contract, packages templates, and includes the analyzer assembly.
- `src/`: framework implementation, organized by events, validation, Cosmos/query extensions, default handlers, projections, sagas, serialization, sequences, and shared interfaces.
- `nostify.Analyzers/`: Roslyn analyzer targeting `netstandard2.0`; maintain analyzer release tracking when diagnostics change.
- `nostify.Tests/`: xUnit unit, contract, analyzer, template, serialization, and regression tests; these should not require external infrastructure.
- `nostify.IntegrationTests/`: explicitly selected Kafka and Cosmos integration tests. They are not a substitute for the unit suite.
- `nostify.IntegrationTestModels/`: models shared by integration tests.
- `templates/`: source for the packaged `nostify`, `nostifyAggregate`, `nostifyProjection`, and `nostifyGrpc` .NET templates.
- `Specs/`: detailed public behavior and API specifications; `Specs/README.md` is the index and records cross-cutting contracts.
- `README.md`: package overview, release notes, setup, template usage, and user-facing examples.
- `Directory.Build.props` and `.editorconfig`: mandatory repository build and compatibility policy.

Never edit generated files under `bin/` or `obj/`. Do not commit credentials or local settings. Use current third-party documentation from Context7 when needed, but prefer repository source and version-matched authoritative documentation for Nostify behavior.

## Build and validation commands

Run commands from the repository root. Select the command block that matches the runtime OS and shell; do not mix Windows PowerShell paths or syntax with Linux Bash paths or syntax.

### Windows PowerShell

```powershell
dotnet restore
dotnet build .\nostify.csproj --configuration Release
dotnet test .\nostify.Tests\nostify.Tests.csproj --configuration Release
```

For a focused test, use:

```powershell
dotnet test .\nostify.Tests\nostify.Tests.csproj --configuration Release --filter "FullyQualifiedName~TestName"
```

Coverage, when required, and cleanup after inspecting its results:

```powershell
dotnet test .\nostify.Tests\nostify.Tests.csproj --configuration Release --collect:"XPlat Code Coverage" --settings .\coverage.runsettings
Remove-Item -Recurse -Force .\TestResults
```

Run integration tests only when relevant and their dependency is available; an unavailable explicitly selected dependency is a failure, not a skip:

```powershell
# Requires Kafka at the configured broker; environment variables override local.appsettings.json, then appsettings.json.
dotnet test .\nostify.IntegrationTests\nostify.IntegrationTests.csproj --filter "Dependency=Kafka"

# Requires a reachable Docker daemon; Testcontainers starts an isolated Linux Cosmos emulator.
dotnet test .\nostify.IntegrationTests\nostify.IntegrationTests.csproj --configuration Release --filter "Dependency=CosmosDocker"

# Requires a separately running Cosmos endpoint configured under IntegrationTesting:Cosmos.
dotnet test .\nostify.IntegrationTests\nostify.IntegrationTests.csproj --filter "Dependency=Cosmos"
```

When setting an environment variable for a command, use PowerShell syntax, for example:

```powershell
$env:IntegrationTesting__Kafka__BootstrapServers = "localhost:9092"
dotnet test .\nostify.IntegrationTests\nostify.IntegrationTests.csproj --filter "Dependency=Kafka"
Remove-Item Env:\IntegrationTesting__Kafka__BootstrapServers
```

### Linux Bash

```bash
dotnet restore
dotnet build ./nostify.csproj --configuration Release
dotnet test ./nostify.Tests/nostify.Tests.csproj --configuration Release
```

For a focused test, use:

```bash
dotnet test ./nostify.Tests/nostify.Tests.csproj --configuration Release --filter "FullyQualifiedName~TestName"
```

Coverage, when required, and cleanup after inspecting its results:

```bash
dotnet test ./nostify.Tests/nostify.Tests.csproj --configuration Release --collect:"XPlat Code Coverage" --settings ./coverage.runsettings
rm -rf ./TestResults
```

Run integration tests only when relevant and their dependency is available; an unavailable explicitly selected dependency is a failure, not a skip:

```bash
# Requires Kafka at the configured broker; environment variables override local.appsettings.json, then appsettings.json.
dotnet test ./nostify.IntegrationTests/nostify.IntegrationTests.csproj --filter "Dependency=Kafka"

# Requires a reachable Docker daemon; Testcontainers starts an isolated Linux Cosmos emulator.
dotnet test ./nostify.IntegrationTests/nostify.IntegrationTests.csproj --configuration Release --filter "Dependency=CosmosDocker"

# Requires a separately running Cosmos endpoint configured under IntegrationTesting:Cosmos.
dotnet test ./nostify.IntegrationTests/nostify.IntegrationTests.csproj --filter "Dependency=Cosmos"
```

When setting an environment variable for a command, use Bash syntax, for example:

```bash
IntegrationTesting__Kafka__BootstrapServers="localhost:9092" dotnet test ./nostify.IntegrationTests/nostify.IntegrationTests.csproj --filter "Dependency=Kafka"
```

For package or template changes, also build/package the library and exercise the affected template from a temporary directory. Use the paths and cleanup command for the active shell:

**Windows PowerShell:**

```powershell
dotnet pack .\nostify.csproj --configuration Release
dotnet new ... --help
dotnet new ... --dry-run --output .\template-test
dotnet new ... --output .\template-test
Remove-Item -Recurse -Force .\template-test
```

**Linux Bash:**

```bash
dotnet pack ./nostify.csproj --configuration Release
dotnet new ... --help
dotnet new ... --dry-run --output ./template-test
dotnet new ... --output ./template-test
rm -rf ./template-test
```

Never use `--force` without explicit approval and review of every conflict. Remove temporary template installations, package sources, generated projects, custom output directories, and other task artifacts with the corresponding shell's native cleanup command.

## Compatibility and implementation rules

- Preserve the published API. Avoid signature changes, renames, accessibility changes, generic-constraint changes, and nullability changes that break consumers. The `.editorconfig` suppressions document compatibility debt deferred to a major release; do not “fix” it in a minor change.
- Preserve lower-camel-case persisted and JSON member names, Cosmos partition-key behavior, protobuf fields, template symbols, and serialized envelopes. Treat changes to these as data-contract changes.
- `EventType.name` is the canonical, ordinal, case-sensitive persisted event identity. Keep published event names immutable and unique. New discoverable event types must be concrete and have a public parameterless constructor.
- Use `IEvent.eventType` and `EventType` for new code. `NostifyCommand` and `IEvent.command` exist for legacy compatibility; do not expand their use or remove compatibility without an explicit major-version task.
- Prefer `[ApplyEvents(typeof(...))]` dispatch. Attributed handlers return `void` and accept exactly one `IEvent`. Event application must be deterministic, synchronous, and free of I/O.
- Create events through `EventFactory`; preserve aggregate, actor, tenant/partition, payload-validation, and null-payload semantics.
- Command payloads are event-specific change sets, not complete snapshots. Omission means unchanged/default, while supplied `null`, `false`, `0`, and empty values are explicit. Preserve sparse updates and event-aware validation.
- Keep async APIs async end to end; do not use `.Result`, `.Wait()`, fire-and-forget tasks, or exception-swallowing continuations.
- Preserve idempotency, retry, replay ordering, tenant isolation, optimistic concurrency, and at-least-once delivery behavior in Cosmos, Kafka/Event Hubs, bulk operations, and durable initializers.
- Kafka/Event Hubs configuration is optional for Cosmos-only builds. Messaging-dependent APIs must continue to fail clearly at point of use when messaging is absent.
- Use structured logging, rethrow operational failures that require retry/dead-letter handling, validate public arguments, and use `nameof` instead of duplicated local symbol strings.
- Add XML documentation for every public API and update affected existing comments. Comments should explain contracts, compatibility constraints, or non-obvious decisions rather than restate code.
- Match filenames to primary types. Follow established C# naming; test classes use `<Subject>Tests`, and test methods use `MemberOrScenario_ExpectedBehavior` or `Scenario_ExpectedBehavior`.

## Tests, analyzers, templates, and documentation

- Use xUnit and Moq consistently with the existing suite. Assert observable behavior and durable/public contracts rather than private implementation details.
- Cover happy paths plus relevant null/invalid input, cancellation, serialization compatibility, tenant/partition behavior, retries, ordering, idempotency, and error propagation. Use stable inputs; avoid wall-clock timing and test-order dependencies.
- Analyzer changes require diagnostic tests covering positive and negative cases, stable diagnostic IDs/messages, and appropriate updates to `AnalyzerReleases.Unshipped.md` (and shipped tracking only as part of a release).
- Changes to behavior emitted by templates must be applied consistently to every affected template and backed by template-generation or compile coverage. Do not manually edit generated consumer output as a substitute for changing template source.
- Update the corresponding `Specs/*.spec.md` whenever public behavior, signatures, serialization, validation, retries, or workflow contracts change. Update `Specs/README.md` for cross-cutting/index changes.
- Update `README.md` when setup, user-facing examples, templates, integration-test instructions, architecture, or release-visible behavior changes. Keep examples compilable against the current API.
- For release/package changes, keep the project version, README current-status/version history, specs, package contents, analyzer tracking, and tests consistent. Do not silently upgrade dependencies.

## Completion checklist

Before reporting completion, verify:

- Tests were written or updated first and failed for the intended reason when behavior changed.
- Public, serialized, persisted, event-name, partition-key, and legacy compatibility contracts remain intact or the approved breaking change is documented.
- Affected specs, README content, templates, analyzer tracking, and tests agree with production behavior.
- Focused tests pass, followed by an independent full relevant-suite pass.
- Required integration tests were run when infrastructure-dependent behavior changed; otherwise the omission and reason are reported.
- Release build gates produce no new warnings.
- `git diff` and `git status` contain only intended changes.
- For complex tasks, the temporary Markdown plan remained current through validation and coordination, then was deleted and its removal explicitly verified.
- **BLOCKING:** every temporary output directory and generated artifact created during the task has been deleted and cleanup success verified.
