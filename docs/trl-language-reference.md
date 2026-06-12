# TRL Language Reference

TRL (TAS Rules Language) is a declarative JSON language for specifying dance sport evaluation workflows. A workflow describes how raw adjudicator marks are transformed into ranked competition results. The language has no loops or conditionals — every evaluation step is a call to a fixed, named operation with configuration parameters.

There are two kinds of TRL files:

- **Rule sets** (`rules/*.tas.json`) — define the named workflows that are executed at runtime.
- **Shared libraries** (`rules/shared/*.tas.json`) — define reusable step fragments that rule sets import.

Both kinds validate against the JSON schemas in `schemas/`.

---

## Rule Set File

A rule set is a single JSON object. Only `trlVersion`, `id`, and `workflows` are required.

```json
{
  "$schema": "../schemas/trl-rule-set.schema.json",
  "trlVersion": "0.2",
  "id": "MyRuleSet",
  "expectedChecksum": "sha256:…",
  "uses": ["ThresholdColumnRanking", "PlaceSumAggregation"],
  "workflows": { … }
}
```

| Field | Type | Required | Description |
|---|---|---|---|
| `$schema` | string | no | Path to the JSON schema; enables editor validation. |
| `trlVersion` | string | **yes** | Spec version. Currently `"0.2"`. |
| `id` | string | **yes** | Unique identifier for this rule set. Used for checksum computation, not for execution dispatch. Renaming `id` does not change behaviour. |
| `expectedChecksum` | string | no | A `sha256:…` value the loader verifies against the computed checksum on load. Useful for catching accidental edits. See [Checksums](#checksums). |
| `uses` | string[] | no | Names of shared libraries to import, in order. See [Shared Libraries](#shared-libraries). |
| `workflows` | object | **yes** | One or more named workflows. See [Workflows](#workflows-and-steps). |

---

## Shared Libraries

A shared library collects reusable step fragments under a named identity.

```json
{
  "$schema": "../../schemas/trl-shared-library.schema.json",
  "trlVersion": "0.2",
  "id": "ThresholdColumnRanking",
  "definitions": {
    "threshold": "floor(mark_count / 2) + 1"
  },
  "fragments": {
    "rankGroup": {
      "op": "group.rankByThresholdColumns",
      "threshold": "floor(mark_count / 2) + 1"
    }
  }
}
```

| Field | Type | Description |
|---|---|---|
| `id` | string | Library name. Referenced in a rule set's `uses` array. |
| `definitions` | object | Human-readable glossary entries (key → formula string). Informational only; not executed. |
| `fragments` | object | Named step templates. Each fragment is a partial step object. |

### Authoring a shared library

A fragment is a plain JSON object containing any subset of a step's fields. A rule set step imports a fragment with the `from` key:

```json
{ "id": "result", "from": "ThresholdColumnRanking.rankGroup" }
```

At load time the engine merges the fragment into the step. **Local step fields override fragment fields.** This lets a rule set reuse a fragment while adjusting individual parameters:

```json
{
  "id": "result",
  "from": "ThresholdColumnRanking.rankGroup",
  "threshold": "floor(mark_count / 2) + 2"
}
```

Here every field comes from the fragment except `threshold`, which is overridden locally.

A step must have either `op` (a direct operation name) or `from` (a fragment reference) — not both, not neither.

When naming fragments, prefer a verb that describes what the fragment produces (`rankGroup`, `evaluateRound`, `tieBreak`). The `LibraryName.fragmentName` dotted syntax in `from` must match exactly.

---

## Workflows and Steps

A workflow is a named, ordered sequence of steps. The workflow's `output` field names the step whose result becomes the workflow's return value. If `output` is omitted, the last step's result is returned.

```json
"evaluateCompetition": {
  "description": "Ranks all dances and resolves the round.",
  "input": "CompetitionInput",
  "output": "result",
  "steps": [
    { "id": "danceResults", "from": "ThresholdColumnRanking.rankGroups" },
    { "id": "roundResult",  "from": "AggregatePlacementTieResolution.rankFromGroupResults" },
    { "id": "result", "op": "compose.competitionResult",
      "danceResults": "danceResults", "roundResult": "roundResult" }
  ]
}
```

| Field | Type | Required | Description |
|---|---|---|---|
| `description` | string | no | Human-readable summary. |
| `input` | string | no | Documents the expected input type. Not enforced at load time. |
| `output` | string | no | `id` of the step whose result the workflow returns. Defaults to the last step. |
| `steps` | step[] | **yes** | Ordered list of steps. |

**Step fields:**

| Field | Type | Required | Description |
|---|---|---|---|
| `id` | string | **yes** | Name under which this step's result is stored. Later steps and the `output` field refer to steps by this name. |
| `op` | string | one of `op`/`from` | Operation to execute. See [Atomic Operations](#atomic-operations). |
| `from` | string | one of `op`/`from` | Fragment reference in `"LibraryName.fragmentName"` form. |
| *(args)* | any | varies | Operation-specific arguments. |

Steps execute in the order they appear. Each step can read its own input (the workflow's input data) and the outputs of all preceding steps. There is no branching — every step always runs.

---

## Numeric Expression Language

Several operation arguments accept a numeric expression string rather than a literal value. This allows thresholds and targets to adapt to the size of the competition at runtime.

**Supported syntax:**

```
expr      ::= term (('+' | '-') term)*
term      ::= factor (('*' | '/') factor)*
factor    ::= number
            | variable
            | 'floor' '(' expr ')'
            | 'ceil'  '(' expr ')'
            | '(' expr ')'
```

Numeric literals are decimal (e.g. `2`, `0.5`). Division is decimal division. `floor` and `ceil` round toward negative infinity and positive infinity respectively.

**Variables available per context:**

| Variable | Available in |
|---|---|
| `mark_count` | all threshold expressions |
| `judge_count` | all threshold expressions (same value as `mark_count`) |
| `entity_count` | `selectionTarget`, `selectionThreshold`, `rawMarkThreshold` |
| `sought_place` | `rawMarkThreshold` only |

**Examples:**

| Expression | Meaning |
|---|---|
| `floor(mark_count / 2) + 1` | Absolute majority of judges |
| `ceil(entity_count * 2 / 3)` | Two-thirds of entities, rounded up |
| `floor(mark_count / 2) + 1` | Same majority formula used for raw-mark tie break |

---

## Atomic Operations

These are the fixed building blocks of every TRL workflow. Each operation reads the workflow input and/or named prior-step outputs, and produces a typed result stored under the step's `id`.

Shared places (ties not broken by the configured strategy) are always assigned as the average of the tied positions, stored as a decimal. For example entities sharing 2nd and 3rd place both receive `2.5`.

---

### `group.rankByThresholdColumns`

Ranks a single group of entities using the threshold-column (Skating/Majority) algorithm.

**Algorithm summary:** For each place column P starting at 1, counts how many marks each entity received at place P or better. An entity meets the threshold when that count reaches or exceeds `threshold`. Among all unplaced entities that first meet the threshold at column P: rank by count descending, break by sum of qualifying marks ascending. Ties that cannot be split by the current column are extended to the next column. Entities still tied after all columns share an average place.

**Required argument:**

| Argument | Type | Description |
|---|---|---|
| `threshold` | expr | Minimum number of judges that must place an entity at or above a given place column for that column to count. Typically `floor(mark_count / 2) + 1`. |

**Input — `DanceMarks`:**

| Field | Type | Description |
|---|---|---|
| `danceId` | string | Identifies this group/dance. |
| `entities` | EntityMarks[] | One entry per competing entity. |

**`EntityMarks`:**

| Field | Type | Description |
|---|---|---|
| `entityId` | string | Couple or formation identifier. |
| `placesByJudge` | object | Map of judgeId → integer place mark (1 = best). Every entity must have the same set of judge keys. |

**Output — `DanceResult`:**

| Field | Type | Description |
|---|---|---|
| `danceId` | string | Echo of the input `danceId`. |
| `judgeCount` | int | Number of judges. |
| `threshold` | int | Evaluated threshold value. |
| `placements` | DancePlacement[] | One entry per entity, ordered by place ascending. |
| `audit` | DecisionStep[] | Full decision trail. |

**`DancePlacement`:**

| Field | Type | Description |
|---|---|---|
| `entityId` | string | — |
| `place` | decimal | Assigned place. Shared places are averages (e.g. `2.5`). |
| `thresholdsByPlace` | ThresholdMetric[] | Per-column metrics used to arrive at this place. |
| `decisions` | DecisionStep[] | Subset of the audit trail relevant to this entity. |

---

### `group.rankAllByThresholdColumns`

Applies the same threshold-column algorithm independently to every dance in a competition. The same `threshold` expression is evaluated separately for each dance (so each dance can have a different judge count if needed).

**Required argument:** same as `group.rankByThresholdColumns`.

**Input — `CompetitionInput`:**

| Field | Type | Description |
|---|---|---|
| `dances` | DanceMarks[] | One `DanceMarks` object per dance. |

**Output:** `DanceResult[]` — one result per dance, in the same order as the input.

---

### `aggregate.rankPlacements`

Aggregates pre-computed decimal placements across multiple dances into a round ranking. The aggregation is always the sum of dance places. Ties in the place sum are resolved by the configured `tieBreaks` chain.

Use this operation when dance-level placements have been computed externally and are passed in directly as input.

**Required arguments:**

| Argument | Type | Description |
|---|---|---|
| `aggregation` | string | Must be `"sum(group_places)"`. Only one aggregation mode is currently supported. |
| `tieBreaks` | string[] | Ordered list of tie-break strategies. See [Tie-Break Keywords](#tie-break-keywords). |
| `rawMarkThreshold` | expr | Threshold expression used if `raw_mark_threshold_columns` is in `tieBreaks`. Variables: `mark_count`, `entity_count`, `sought_place`. |

**Input:** `EntityDancePlacements[]` — one entry per entity.

**`EntityDancePlacements`:**

| Field | Type | Description |
|---|---|---|
| `entityId` | string | — |
| `placesByDance` | object | Map of danceId → decimal place. Must contain the same dance keys for every entity. |

**Output — `RoundResult`:**

| Field | Type | Description |
|---|---|---|
| `placements` | RoundPlacement[] | One entry per entity, ordered by place ascending. |
| `audit` | DecisionStep[] | Full decision trail including all tie-break steps. |

**`RoundPlacement`:**

| Field | Type | Description |
|---|---|---|
| `entityId` | string | — |
| `place` | decimal | Assigned round place. |
| `placeSum` | decimal | Sum of dance places before tie-breaking. |
| `placesByDance` | object | Echo of the input dance places. |
| `decisions` | DecisionStep[] | Audit subset for this entity. |

---

### `aggregate.rankFromGroupResults`

Same aggregation and tie-break logic as `aggregate.rankPlacements`, but reads the dance-level results from a prior step in the same workflow rather than from the workflow input.

The prior step must have `id` `"danceResults"` and must have produced a `DanceResult[]`. The raw marks from the workflow input (`CompetitionInput`) are automatically available to the `raw_mark_threshold_columns` tie break without any additional configuration.

**Required arguments:** same as `aggregate.rankPlacements`.

**Input:** `CompetitionInput` (same as `group.rankAllByThresholdColumns`). The step also implicitly reads the `"danceResults"` step output from the execution context.

**Output:** `RoundResult` — same shape as `aggregate.rankPlacements`.

---

### `compose.competitionResult`

Collects a dance-level result list and a round result from two prior steps and combines them into a single competition result object. This is typically the final step of an `evaluateCompetition` workflow.

**Optional arguments:**

| Argument | Type | Default | Description |
|---|---|---|---|
| `danceResults` | string | `"danceResults"` | `id` of the prior step that produced `DanceResult[]`. |
| `roundResult` | string | `"roundResult"` | `id` of the prior step that produced `RoundResult`. |

**Input:** none from the workflow input directly; reads named prior-step outputs.

**Output — `CompetitionResult`:**

| Field | Type | Description |
|---|---|---|
| `danceResults` | DanceResult[] | Echo of the dance-level results. |
| `roundResult` | RoundResult | Echo of the round result. |

---

### `criteria.evaluateRound`

Evaluates one criterion-based round (e.g. Formation RJS). Each adjudicator submits a score sheet with point values per criterion per entity. The engine:

1. Sums each adjudicator's criterion points per entity to produce a total.
2. Derives a placement rank for that adjudicator by ordering entities by total descending (ties in totals are an error — the score scale must be designed to avoid them).
3. Depending on `kind` and `selectionRoundKinds`, either runs **selection logic** or **placement logic**.

**Selection logic** (round `kind` is in `selectionRoundKinds`): counts how many adjudicator marks placed the entity at or within `selectionTarget`; entities with count ≥ `selectionThreshold` pass.

**Placement logic** (all other round kinds): applies the threshold-column algorithm to the derived placements, with `selectionThreshold` used as the majority threshold. Ties remaining after threshold-column ranking are broken by the configured `tieBreak`.

**Required arguments:**

| Argument | Type | Description |
|---|---|---|
| `criteria` | CriterionDefinition[] | List of criteria. Adjudicators are split into groups by `adjudicatorGroup`; all adjudicators in a group score the same criteria. |
| `scoreScale` | ScoreScaleDefinition | Valid point range and ordering direction. |
| `selectionRoundKinds` | string[] | Round `kind` values that trigger selection logic. Any `kind` not in this list triggers placement logic. |
| `selectionTarget` | expr | For selection rounds: how many entities each adjudicator "selects" (i.e. marks are at or within this rank). Variables: `entity_count`, `mark_count`. |
| `selectionThreshold` | expr | For selection rounds: minimum number of selection marks an entity needs to pass. For placement rounds: used as the majority threshold. Variables: `mark_count`, `entity_count`. |
| `derivedPlacement` | string | Informational. Must be `"rank_desc(sum(criteria_points))"`. |
| `placementEvaluation` | string | Informational. Must be `"threshold_column_ranking"`. |
| `tieBreak` | string | Tie-break strategy for placement rounds. See [Criterion Round Tie Break](#criterion-round-tie-break-tiebreak). |
| `tieBreakAdjudicatorGroup` | string | The `adjudicatorGroup` whose derived placements are used when `tieBreak` is `"group_placement_sum"`. |

**`CriterionDefinition`:**

| Field | Type | Description |
|---|---|---|
| `id` | string | Short criterion identifier (e.g. `"TQ"`). Must match score sheet keys. |
| `name` | string | Human-readable name. |
| `number` | int | Display order within the group. |
| `adjudicatorGroup` | string | Adjudicator group that scores this criterion (e.g. `"lower"`, `"upper"`). |

**`ScoreScaleDefinition`:**

| Field | Type | Description |
|---|---|---|
| `min` | int | Minimum valid point value (inclusive). |
| `max` | int | Maximum valid point value (inclusive). |
| `higherIsBetter` | bool | `true`: highest total → best rank. `false`: lowest total → best rank. |

**Input — `CriterionRoundInput`:**

| Field | Type | Description |
|---|---|---|
| `roundId` | string | Identifies this round in the audit trail. |
| `kind` | string | Round type, matched against `selectionRoundKinds` to choose selection vs. placement logic. |
| `adjudicators` | AdjudicatorSheet[] | One sheet per adjudicator. |
| `firstPlace` | int | Starting place number (default `1`). Set higher for a final round that follows a selection. |

**`AdjudicatorSheet`:**

| Field | Type | Description |
|---|---|---|
| `adjudicatorId` | string | Unique adjudicator identifier. |
| `group` | string | Adjudicator group (must match a group referenced in `criteria`). |
| `scores` | CriterionScore[] | One score entry per entity. |

**`CriterionScore`:**

| Field | Type | Description |
|---|---|---|
| `entityId` | string | — |
| `pointsByCriterion` | object | Map of criterionId → integer point value. Must include exactly the criteria configured for this adjudicator's group. All values must be within `scoreScale`. |

**Output — `CriterionRoundResult`:**

| Field | Type | Description |
|---|---|---|
| `roundId` | string | Echo of input. |
| `kind` | string | Echo of input. |
| `adjudicatorCount` | int | Number of adjudicators. |
| `threshold` | int | Evaluated `selectionThreshold` value. |
| `selectionTarget` | int? | Evaluated `selectionTarget` value, or `null` for placement rounds. |
| `derivedMarks` | AdjudicatorMark[] | Per-adjudicator, per-entity derived placements and selection flags. |
| `selectionResults` | SelectionEntityResult[] | Populated for selection rounds; empty for placement rounds. |
| `placementResults` | PlacementEntityResult[] | Populated for placement rounds; empty for selection rounds. |
| `audit` | DecisionStep[] | Full decision trail. |

---

## Tie-Break Keywords

### Aggregate round tie breaks (`tieBreaks` array)

The `tieBreaks` field on `aggregate.rankPlacements` and `aggregate.rankFromGroupResults` is an ordered list. When multiple entities share the same place-sum, strategies are tried in order until the tie is split. A strategy that cannot split a tie passes the remaining tied entities to the next strategy.

| Keyword | Description |
|---|---|
| `place_or_better_count_sum` | R10. For the contested place P: counts how many dance placements each entity has at P or better, then compares that count. Equal counts are broken by the sum of those placements (lower is better). Repeats for P+1, P+2, … until all entities are separated or no further improvement is possible. |
| `raw_mark_threshold_columns` | R11. Flattens every raw adjudicator mark across all dances into one combined list per entity (5 judges × 5 dances = 25 marks). Runs the threshold-column algorithm over those combined marks, using `rawMarkThreshold` as the majority threshold. |
| `shared_average_place` | Final fallback. Entities still tied share the average of their contested positions. Use this as the last entry in every `tieBreaks` list. |

### Criterion round tie break (`tieBreak` scalar)

Used only inside `criteria.evaluateRound`, for placement rounds only.

| Keyword | Description |
|---|---|
| `group_placement_sum` | Sums the derived placements assigned by the adjudicators in `tieBreakAdjudicatorGroup` only. Entity with the lower sum wins. If still tied, shared average place is assigned. |
| *(any other value)* | Treated as shared average place immediately. |

---

## Checksums

When a rule set is loaded, the engine computes a SHA-256 checksum over:

- The normalised JSON of the rule set itself (with all `from` references expanded).
- The normalised JSON of every shared library listed in `uses`, recursively.

The result is available as `sha256:<hex>` and covers the IDs of all included rules.

If `expectedChecksum` is present in the rule set file, the loader verifies the computed value matches it and reports an issue if not. This catches accidental edits during development but is **not tamper-proof**: if someone can modify the `.tas.json` file, they can also update `expectedChecksum` to match.

For stronger integrity guarantees, store the expected checksum in a source the rule set file cannot itself modify — for example release metadata or a signed configuration.

---

## End-to-End Example: Standard Couple Placement

This example shows how the existing `dtv-single-couple-placement.tas.json` evaluates a full five-dance competition. Six couples compete; each dance has five judges assigning places 1–6.

### Rule set

```json
{
  "$schema": "../schemas/trl-rule-set.schema.json",
  "trlVersion": "0.2",
  "id": "DTV_SingleCouple_Placement",
  "uses": [
    "ThresholdColumnRanking",
    "PlaceSumAggregation",
    "AggregatePlacementTieResolution"
  ],
  "workflows": {
    "evaluateCompetition": {
      "description": "Ranks all groups, aggregates placements, resolves round ties.",
      "input": "CompetitionInput",
      "output": "result",
      "steps": [
        { "id": "danceResults", "from": "ThresholdColumnRanking.rankGroups" },
        { "id": "roundResult",  "from": "AggregatePlacementTieResolution.rankFromGroupResults" },
        {
          "id": "result",
          "op": "compose.competitionResult",
          "danceResults": "danceResults",
          "roundResult": "roundResult"
        }
      ]
    }
  }
}
```

### What the shared libraries contribute

**`ThresholdColumnRanking`** provides the `rankGroups` fragment:
```json
{
  "op": "group.rankAllByThresholdColumns",
  "threshold": "floor(mark_count / 2) + 1"
}
```
Five judges → threshold = `floor(5 / 2) + 1` = **3**.

**`AggregatePlacementTieResolution`** provides the `rankFromGroupResults` fragment:
```json
{
  "op": "aggregate.rankFromGroupResults",
  "aggregation": "sum(group_places)",
  "tieBreaks": [
    "place_or_better_count_sum",
    "raw_mark_threshold_columns",
    "shared_average_place"
  ],
  "rawMarkThreshold": "floor(mark_count / 2) + 1"
}
```

### Input

A `CompetitionInput` for one dance (`SW`) — in practice all five dances are listed:

```json
{
  "dances": [
    {
      "danceId": "SW",
      "entities": [
        { "entityId": "27", "placesByJudge": { "A": 2, "B": 2, "C": 5, "D": 2, "E": 5 } },
        { "entityId": "37", "placesByJudge": { "A": 3, "B": 3, "C": 6, "D": 3, "E": 6 } },
        { "entityId": "47", "placesByJudge": { "A": 4, "B": 5, "C": 3, "D": 1, "E": 1 } },
        { "entityId": "57", "placesByJudge": { "A": 1, "B": 1, "C": 2, "D": 5, "E": 3 } },
        { "entityId": "67", "placesByJudge": { "A": 6, "B": 6, "C": 1, "D": 4, "E": 4 } },
        { "entityId": "77", "placesByJudge": { "A": 5, "B": 4, "C": 4, "D": 6, "E": 2 } }
      ]
    }
  ]
}
```

### Step 1 — `danceResults` (group.rankAllByThresholdColumns)

For each dance independently, the threshold-column algorithm runs. For `SW` with threshold 3:

- **Column 2**: couple `57` has 3 marks ≤ 2 (sum 4); couple `27` has 3 marks ≤ 2 (sum 6). Both meet threshold. `57` wins on lower sum → **57 = place 1, 27 = place 2**.
- **Column 3**: couples `47` (sum 5) and `37` (sum 9) both reach threshold. → **47 = place 3, 37 = place 4**.
- **Column 4**: couples `67` (sum 9) and `77` (sum 10) both reach threshold. → **67 = place 5, 77 = place 6**.

After all five dances, each couple has five dance places. Example (complete five-dance competition):

| | SW | TG | VW | SF | QS | Sum |
|---|---|---|---|---|---|---|
| 27 | 2 | 1 | 1 | 3 | 2 | **9** |
| 37 | 4 | 3 | 4 | 1 | 6 | **18** |
| 47 | 3 | 5 | 4 | 5 | 1 | **18** |
| 57 | 1 | 4 | 4 | 4 | 5 | **18** |
| 67 | 5 | 6 | 2 | 2 | 4 | **19** |
| 77 | 6 | 2 | 6 | 6 | 3 | **23** |

Note: VW produces a three-way shared place — couples 37, 47, and 57 all receive place 4 (average of positions 3, 4, 5).

### Step 2 — `roundResult` (aggregate.rankFromGroupResults)

Place sums: 27 = 9, 37/47/57 = 18, 67 = 19, 77 = 23.

- **27** has the unique lowest sum → **round place 1**.
- **37, 47, 57** are tied at 18. The `place_or_better_count_sum` tie break (R10) is applied:
  - For round place 2: 37 has 1 dance place ≤ 2, 47 has 1, 57 has 1 — equal count and sum. R10 cannot split.
  - For round place 3: 47 has 2 dance places ≤ 3, 57 has 1, 37 has 1. **47 = round place 3**. 37 and 57 still tied.
  - The `raw_mark_threshold_columns` tie break (R11) runs over the 25 combined raw marks for 37 and 57. **37 = round place 2, 57 = round place 4**.
- **67** → round place 5. **77** → round place 6.

### Step 3 — `result` (compose.competitionResult)

Combines `danceResults` (the five `DanceResult` objects from step 1) and `roundResult` (from step 2) into a single `CompetitionResult`.

### Final output (excerpt)

```json
{
  "roundResult": {
    "placements": [
      { "entityId": "27", "place": 1, "placeSum": 9 },
      { "entityId": "37", "place": 2, "placeSum": 18 },
      { "entityId": "47", "place": 3, "placeSum": 18 },
      { "entityId": "57", "place": 4, "placeSum": 18 },
      { "entityId": "67", "place": 5, "placeSum": 19 },
      { "entityId": "77", "place": 6, "placeSum": 23 }
    ]
  }
}
```
