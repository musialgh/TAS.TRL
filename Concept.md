# Architekturvorschlag: Deklarative Wertungs-DSL für Tanzsportwertungssysteme

## Zielbild

Die Wertungslogik wird vollständig deklarativ beschrieben und nicht mehr fest im Anwendungscode implementiert.

Die Architektur trennt dabei konsequent zwischen:

* fachlicher Regeldefinition
* technischer Ausführung
* UI-Repräsentation
* Explainability / Auditierung

Die DSL dient als formale Beschreibung eines Wertungssystems und wird durch einen generischen Interpreter gegen konkrete Wertungsdaten ausgeführt.

# Architekturübersicht

```none
┌──────────────────────────────┐
│ UI / Rule Editor           │
│ - Visual Editor            │
│ - Expertenansicht          │
│ - Explainability Preview   │
└──────────────┬───────────────┘
              │
              ▼
┌──────────────────────────────┐
│ Canonical Rule Model       │
│ (JSON/YAML/AST)            │
└──────────────┬───────────────┘
              │
              ▼
┌──────────────────────────────┐
│ Validation + Normalization │
│ - Typprüfung               │
│ - Referenzprüfung          │
│ - Konsistenzprüfung        │
│ - Zyklenerkennung          │
│ - Versionsmigration        │
└──────────────┬───────────────┘
              │
              ▼
┌──────────────────────────────┐
│ Execution Plan Builder     │
│ - Dependency Graph         │
│ - Expansion                │
│ - Strategy Binding         │
│ - Optimierung              │
└──────────────┬───────────────┘
              │
              ▼
┌──────────────────────────────┐
│ Interpreter / Evaluation   │
│ - Derived Values           │
│ - Ranking                  │
│ - Tie Resolution           │
│ - Aggregation              │
│ - Audit Trail              │
└──────────────┬───────────────┘
              │
              ▼
┌──────────────────────────────┐
│ Results                    │
│ - Placements               │
│ - Reports                  │
│ - Explainability           │
│ - Intermediate Values      │
└──────────────────────────────┘
```

# Grundprinzipien

## Deklarative Regeldefinition

Die DSL beschreibt:

* Bewertungsmetriken
* Rankingregeln
* Tie-Break-Ketten
* Aggregationen
* Auswertungshierarchien

Die DSL beschreibt nicht:

* imperative Kontrollflüsse
* Schleifenlogik
* Speicherzustände
* Seiteneffekte

Beispiel:

```json
ordering:
  - expr: majority_count(place)
    direction: desc

  - expr: majority_sum(place)
    direction: asc
```

## Trennung zwischen Fachmodell und Ausführung

Die textuelle DSL ist lediglich eine Repräsentation des Canonical Rule Models.
Die eigentliche Ausführung erfolgt ausschließlich auf Basis des normalisierten internen Modells.

Dadurch entstehen:

* stabile Interpreter-Schnittstellen
* versionierbare Regelwerke
* migrationsfähige DSL-Versionen
* robuste Validierung
* deterministische Ausführung

## Deterministische Ausführung

Die Engine arbeitet vollständig deterministisch.

Insbesondere:

* keine impliziten Sortierungen
* keine zustandsabhängigen Auswertungen
* keine nicht reproduzierbaren Gleichstände
* keine impliziten Seiteneffekte

Jeder Verarbeitungsschritt muss:

* reproduzierbar
* auditierbar
* erklärbar

sein.

## Explainability

Die Engine erzeugt neben Endergebnissen vollständige Entscheidungsinformationen.

Beispiel:

```json
{
  "entity": 12,
  "assigned_place": 2,
  "decision": {
    "rule": "majority_sum",
    "comparison_place": 2,
    "majority_count": 5,
    "majority_sum": 8
  }
}
```

Dadurch werden möglich:

* vollständige Audit Trails
* Explainability-Views
* Debugging
* automatische Ergebnisbegründungen
* Regelanalyse

# Rolle der UI

Die UI dient primär als strukturierter Rule Builder.

Mögliche UI-Komponenten:

* Ranking Pipelines
* Tie-Break Chains
* Aggregation Builder
* Dependency Visualizer
* Explainability Preview
* Regel-Simulation

Die textuelle DSL ist eine alternative Expertenansicht desselben Regelmodells.

# Canonical Rule Model

Die eigentliche Quelle der Wahrheit ist ein strukturiertes Regelmodell.

Beispiel:

```json
system: DTV_SingleCouple

ranking:
  ordering:
    - expr: majority_count(place)
      direction: desc

    - expr: majority_sum(place)
      direction: asc
```

Intern kann dies repräsentiert werden als:

* JSON
* AST
* Rule Graph

# Interpreter-Architektur

## Aufgabe des Interpreters

Der Interpreter wendet das Regelmodell auf konkrete Wertungsdaten an.

Dabei verarbeitet er:

1. Eingabedaten
2. Definitions
3. Derived Metrics
4. Ranking Pipelines
5. Candidate Resolution
6. Tie Resolution
7. Aggregationen
8. Final Assignment
9. Explainability

## Interpreter-Pipeline

### Schritt 1: Laden des Regelmodells

```none
DSL/Text/UI
        ↓
Canonical Rule Model
```

### Schritt 2: Validierung

Der Validator prüft:

* unbekannte Referenzen
* ungültige Expressions
* Typfehler
* rekursive Abhängigkeiten
* ungültige Rankingketten
* fehlende Tie-Resolution
* ungültige Aggregationen

### Schritt 3: Dependency Graph

Beispiel:

```none
majority_count(place)
          ↓
candidate_selection
          ↓
ranking
          ↓
tie_resolution
```

Dadurch werden ermöglicht:

* Caching
* inkrementelle Neuberechnung
* parallele Berechnung
* Dependency Analysis

### Schritt 4: Evaluation Derived Metrics

Nach der Validierung und dem Aufbau des Dependency Graphs berechnet die Engine alle abgeleiteten Bewertungsmetriken (`Derived Metrics`).

Diese bilden die zentrale Zwischenschicht zwischen:

* Rohwertungen
* Rankinglogik
* Tie-Breaking
* Explainability
* Reporting

Die eigentliche Ranking-Engine arbeitet danach nicht mehr direkt auf Rohwertungen, sondern ausschließlich auf diesen normalisierten Fakten.

#### Ziel der Derived Metrics

Die Wertungssysteme arbeiten fachlich nicht direkt mit Einzelwertungen, sondern mit Aussagen wie:

* „Wie viele Wertungen sind Platz X oder besser?"
* „Existiert eine Majorität?"
* „Wie groß ist die Summe der relevanten Wertungen?"
* „Welche Entität hat die stärkere Majorität?"

Diese Informationen werden einmal zentral berechnet und anschließend im gesamten weiteren Evaluierungsprozess wiederverwendet.

#### Beispiel: Rohwertungen

##### Eingabedaten

```json
{
  "12": {
    "A": 1,
    "B": 1,
    "C": 2,
    "D": 2,
    "E": 2
  },
  "7": {
    "A": 2,
    "B": 2,
    "C": 1,
    "D": 1,
    "E": 3
  },
  "5": {
    "A": 3,
    "B": 3,
    "C": 3,
    "D": 2,
    "E": 1
  }
}
```

5 Wertungsrichter → Majorität = 3.

#### Beispielhafte Derived Metrics

Die Engine berechnet daraus strukturierte Bewertungsmetriken pro Platzspalte.

##### Interne strukturierte Form

```json
{
  "12": {
    "majority_by_place": {
      "1": {
        "count_le": 2,
        "sum_le": 2,
        "majority_count": 0
      },
      "2": {
        "count_le": 5,
        "sum_le": 8,
        "majority_count": 5
      }
    }
  },
  "7": {
    "majority_by_place": {
      "1": {
        "count_le": 2,
        "sum_le": 2,
        "majority_count": 0
      },
      "2": {
        "count_le": 4,
        "sum_le": 6,
        "majority_count": 4
      }
    }
  },
  "5": {
    "majority_by_place": {
      "1": {
        "count_le": 1,
        "sum_le": 1,
        "majority_count": 0
      },
      "2": {
        "count_le": 2,
        "sum_le": 3,
        "majority_count": 0
      },
      "3": {
        "count_le": 5,
        "sum_le": 12,
        "majority_count": 5
      }
    }
  }
}
```

#### Bedeutung der Metrics

##### count_le

```json
count_le(place)
```

Anzahl aller Wertungen kleiner oder gleich der betrachteten Platzspalte.

Beispiel:

```json
count_le(2)
```

bedeutet:

```none
Anzahl aller Wertungen <= 2
```

##### sum_le

```json
sum_le(place)
```

Summe aller Wertungen kleiner oder gleich der betrachteten Platzspalte.
Dies entspricht dem klassischen zweiten Tie-Break-Kriterium des Majoritätssystems.

##### majority_count

```json
majority_count(place)
```

Liefert:

* `count_le(place)` falls eine Majorität existiert
* ansonsten `0`

Dadurch kann die Ranking-Engine extrem einfach arbeiten:

```json
ordering:
  - expr: majority_count(place)
    direction: desc
```

`0` bedeutet dabei automatisch:

```none
keine gültige Majorität
```

#### UI-/Report-Repräsentation

Für UI und Explainability wird dieselbe Struktur typischerweise arraybasiert serialisiert.

##### Beispiel

```json
{
  "majority": 3,
  "entities": [
    {
      "entity": "12",
      "label": "Paar 12",
      "majority_by_place": [
        {
          "place": 1,
          "count_le": 2,
          "sum_le": 2,
          "has_majority": false,
          "majority_count": 0
        },
        {
          "place": 2,
          "count_le": 5,
          "sum_le": 8,
          "has_majority": true,
          "majority_count": 5
        }
      ]
    }
  ]
}
```

Diese Form eignet sich deutlich besser für:

* Tabellenansichten
* Explainability-Views
* API-Responses
* UI-Komponenten
* Sortierung und Filterung

#### Architekturvorteile der Derived Metrics

Durch die vorgerechneten Derived Metrics wird die eigentliche Ranking-Engine massiv vereinfacht.

Die Ranking-Logik muss danach nicht mehr wissen:

* wie Rohwertungen aussehen
* wie Majoritäten berechnet werden
* wie Summen entstehen
* wie Juroren aggregiert werden

Sie arbeitet ausschließlich auf normalisierten Fakten.

Dadurch entstehen:

* generisches Ranking
* generisches Tie-Breaking
* deterministische Ausführung
* einfaches Caching
* inkrementelle Berechnung
* einfache Explainability
* bessere Parallelisierbarkeit
* klarere Debugbarkeit

Die Derived Metrics bilden damit die zentrale mathematische Zwischenschicht zwischen Rohwertungen und Rankinglogik.

### Schritt 5: Candidate Resolution

Beispiel:

```json
candidates:
  where:
    - majority_count(place) > 0
```

Die Engine bildet daraus Kandidatengruppen.

### Schritt 6: Ranking Pipeline

Beispiel:

```json
ordering:
  - expr: majority_count(place)
    direction: desc

  - expr: majority_sum(place)
    direction: asc
```

Die Engine erzeugt daraus eine deterministische Sortierung.

### Schritt 7: Tie Resolution

Tie-Breaking erfolgt explizit über registrierte Strategien.

Beispiel:

```json
unresolved:
  strategy: extend_place_column
```

Beispielstrategien:

* extend_place_column
* shared_rank
* skating_rule_10
* skating_rule_11
* compare_next_dance
* head_to_head

Die DSL beschreibt ausschließlich, wann eine Strategie angewendet wird.
Die eigentliche Implementierung erfolgt interpreterseitig.

### Schritt 8: Final Assignment

Die Engine erzeugt die finalen Platzierungen.

Beispiel:

```json
{
  "placements": {
    "12": 1,
    "7": 2,
    "5": 3
  }
}
```

### Schritt 9: Audit Trail

Jede Entscheidung wird protokolliert.

Beispiel:

```json
{
  "step": "tie_break",
  "entities": [12, 7],
  "rule": "majority_sum",
  "winner": 12
}
```

# Shared Libraries

Fachliche Konzepte sollen zentral wiederverwendbar definiert werden.

Beispiel:

```json
shared: MajorityPrinciple
```

Dadurch entstehen:

* zentrale Definitionen
* gemeinsame Testbarkeit
* Wiederverwendbarkeit
* konsistente Regelwerke

# Shared Definition: Majority Principle

```yaml
shared: MajorityPrinciple

definitions:
  majority:
    expr: floor(judge_count / 2) + 1

  count_le(place):
    expr: count(judges where mark <= place)

  sum_le(place):
    expr: sum(mark where mark <= place)

  majority_count(place):
    expr:
      if count_le(place) >= majority
      then count_le(place)
      else 0

  majority_sum(place):
    expr:
      if count_le(place) >= majority
      then sum_le(place)
      else 0
```

# DSL-Beispiel: DTV Einzelpaartenz

(Majoritäts-/Skating-System)

```yaml
system: DTV_SingleCouple

uses:
  - MajorityPrinciple

context:
  entity: couple
  judges: adjudicators
  marks: placements

dance_evaluation:
  ranking:
    for_place: 1..couple_count

    candidates:
      where:
        - not_yet_placed
        - majority_count(for_place) > 0

    ordering:
      - expr: majority_count(for_place)
        direction: desc

      - expr: majority_sum(for_place)
        direction: asc

    unresolved:
      strategy: extend_place_column

    final_tie:
      strategy: shared_average_place

round_evaluation:
  aggregation:
    place_sum:
      expr: sum(dance_places)

  ordering:
    - expr: place_sum
      direction: asc

  unresolved:
    strategy: skating_rule_10

  final_tie:
    strategy: skating_rule_11
```

# DSL-Beispiel: Deutscher Formationstanzsport

(Relative Judging)

```yaml
system: DTV_Formation

uses:
  - MajorityPrinciple

context:
  entity: formation
  judges: adjudicators
  marks: placements

sections:
  - TechnicalQuality
  - MovementToMusic
  - TeamSkills
  - ChoreographyAndPresentation

section_evaluation:
  ranking:
    for_place: 1..formation_count

    candidates:
      where:
        - not_yet_placed
        - majority_count(for_place) > 0

    ordering:
      - expr: majority_count(for_place)
        direction: desc

      - expr: majority_sum(for_place)
        direction: asc

    unresolved:
      strategy: extend_place_column

    final_tie:
      strategy: shared_average_place

overall_evaluation:
  aggregation:
    section_place_sum:
      expr: sum(section_places)

  ordering:
    - expr: section_place_sum
      direction: asc

  unresolved:
    strategy: compare_majorities_across_sections

  final_tie:
    strategy: shared_average_place
```

# Technische Eigenschaften

## Vorteile

* deklarative Regeldefinition
* vollständige Trennung zwischen Fachmodell und Engine
* deterministische Ausführung
* hohe Testbarkeit
* Explainability-by-Design
* UI-basierte Regelmodellierung
* zentrale Wiederverwendbarkeit fachlicher Konzepte
* Erweiterbarkeit ohne Core-Codeänderungen
* inkrementelle Berechnung möglich
* gute Parallelisierbarkeit

# Architekturentscheidung

Empfehlung:

* deklarative DSL
* strukturierte Rule Graphs
* normalisierte Execution Plans
* deterministische Interpreter-Ausführung
* Explainability als Kernbestandteil

Nicht empfohlen:

* imperative DSLs
* Script Engines
* Turing-vollständige Regelsprachen
* frei programmierbare Bewertungslogik

Die Architektur orientiert sich konzeptionell stärker an:

* SQL
* Terraform
* Business Rule Engines
* Workflow DSLs

als an klassischen Programmiersprachen.
