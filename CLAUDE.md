# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
# Build
dotnet build TAS.TRL.slnx -v minimal

# Run all tests (includes live API verification)
dotnet test TAS.TRL.slnx

# Run only unit/verification tests (no live API)
dotnet test tests/TAS.TRL.Engine.Verification/TAS.TRL.Engine.Verification.csproj

# Run a single test
dotnet test TAS.TRL.slnx --filter "FullyQualifiedName~ExampleBUsesRule6"
```

## Architecture

This is a **JSON-first declarative rule engine** for dance sport (Tanzsport) scoring systems, targeting .NET 9.

### Three-layer model

1. **Rule Sets** (`rules/*.tas.json`) — concrete rule definitions, e.g. `dtv-single-couple-placement.tas.json`
2. **Shared Libraries** (`rules/shared/*.tas.json`) — reusable step fragments referenced via `from:` in rule sets
3. **Engine Operations** (`src/TAS.TRL.Engine/`) — fixed C# implementations configured by JSON steps

### Loading pipeline

`TrlRuleSetJson.ParseFile(path)` →
1. Reads and parses the JSON rule set
2. `RuleSetResolver` loads all shared libraries from the adjacent `shared/` folder and inlines `from:` references (local step values override shared fragment values)
3. `TrlChecksumCalculator` computes a SHA-256 checksum over the normalized rule set + all used shared libraries
4. `RuleSetValidator` validates workflows, step IDs, supported operations, and required arguments per operation schema

### Execution

```csharp
var engine = TrlRuleEngine.FromFile("rules/dtv-single-couple-placement.tas.json");
var result = engine.Execute<DanceMarks, DanceResult>("rankDance", input);
```

Steps execute in order; each step writes its output under its `id` into a `RuleExecutionContext`. Later steps read prior outputs by configured ID (e.g. `"danceResults"`, `"roundResult"`).

### Supported operations (stable C#/JSON contract)

Defined in `RuleOperationSchema.cs` — adding a new primitive operation requires both a new C# branch in `TrlRuleEngine.ExecuteStep` and a new entry in `RuleOperationSchemas`:

| Operation | Purpose |
|---|---|
| `group.rankByThresholdColumns` | Rank a single group by threshold-column (Skating) rule |
| `group.rankAllByThresholdColumns` | Apply threshold ranking to all groups in a competition |
| `aggregate.rankPlacements` | Aggregate pre-calculated placements with configured tie-breaks |
| `aggregate.rankFromGroupResults` | Aggregate directly from group results |
| `criteria.evaluateRound` | Evaluate criterion-based rounds (Formation RJS: TQ/MM/TS/CP) |
| `compose.competitionResult` | Combine intermediate results into a `CompetitionResult` |

### Key domain models (`Models.cs`, `Scoring/CriterionRoundModels.cs`)

- `DanceMarks` / `EntityMarks` — raw judge placements per entity per dance
- `DanceResult` / `DancePlacement` — ranked placements with per-entity threshold metrics and audit trail
- `RoundResult` / `RoundPlacement` — aggregated round result with place sums
- `CompetitionInput` / `CompetitionResult` — full competition input/output
- `CriterionRoundInput` / `CriterionRoundResult` — Formation RJS criterion scoring input/output

Shared places (ties) are stored as `decimal` averages (e.g. `1.5` for a shared 1st/2nd).

### Rule checksums

Every loaded rule set gets a `sha256:...` checksum over its normalized JSON + all transitively used shared libraries. This checksum changes when any shared library changes. The optional `expectedChecksum` field in a `.tas.json` enables local consistency checks; for tamper protection use an external trusted source.

### Tests

- `TAS.TRL.Engine.Verification` — xUnit tests against TSO Anhang 2 examples B, D, E, K, M and Formation RJS scenarios. Uses `TestSupport.RulePath()` to find rule files relative to the repository root.
- `TAS.TRL.Engine.LiveApiVerification` — live HTTP tests against `ev.tanzsport-portal.de` API comparing published results with the engine.

`TestSupport.FindRepositoryRoot()` walks up from the test binary until it finds `TAS.TRL.slnx`, so tests can always resolve `rules/` paths regardless of working directory.
