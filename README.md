# TAS Rules Language (TRL)

JSON-first Regelsprache und generische C#-Workflow-Engine für Tanzsport-Wertungssysteme.

## Inhalt

- `rules/dtv-single-couple-placement.tas.json`: deklaratives Regelmodell für DTV Einzelpaare.
- `rules/dtv-formation-rjs.tas.json`: deklaratives Regelmodell für Formation RJS nach TSO G Teil II 67.
- `rules/shared/*.tas.json`: wiederverwendbare Regelbausteine wie Schwellwert-Ranking, Kriterien, Auswahlrunden und Tie-Breaks.
- `schemas/trl-rule-set.schema.json`: JSON Schema für das Rule Set.
- `schemas/trl-shared-library.schema.json`: JSON Schema für wiederverwendbare Regelbibliotheken.
- `src/TAS.TRL.Engine`: C#-Bibliothek mit generischem Workflow-Loader, Validator, Checksum-Berechnung und wiederverwendbaren Bewertungsoperationen.
- `tests/TAS.TRL.Engine.Verification`: xUnit-Testprojekt mit Beispielen aus TSO Anhang 2 und RJS-Verifikation.
- `tests/TAS.TRL.Engine.LiveApiVerification`: xUnit-Testprojekt für den Live-Test gegen die Tanzsport-Portal-API.

## Engine-Modell

Die Engine verzweigt nicht nach Regelset-Namen wie `DTV_Formation_RJS` oder `DTV_SingleCouple_Placement`. Eine `.tas.json` definiert stattdessen `workflows`; jeder Workflow besteht aus `steps`, die auf stabile generische Operationen wie `group.rankByThresholdColumns`, `aggregate.rankFromGroupResults` oder `criteria.evaluateRound` verweisen. Shared Libraries in `rules/shared` liefern wiederverwendbare Step-Fragmente und Formeln.

Neue Regeldateien können dadurch ohne C#-Änderung hinzugefügt werden, solange sie aus den vorhandenen Operationen und Formeln zusammengesetzt werden. Der RuleSet-`id` dient nur noch als Identität und für Checksums, nicht als Code-Schalter.

## Wie die AusfÜhrung funktioniert

Ein TRL Rule Set besteht aus drei Ebenen:

- Rule Set: Eine konkrete `.tas.json` in `rules`, z. B. `dtv-single-couple-placement.tas.json` oder `dtv-formation-rjs.tas.json`.
- Shared Libraries: Wiederverwendbare `.tas.json`-Dateien in `rules/shared`, die Fragmente und Definitionen bereitstellen.
- Engine Operations: Feste, generische C#-Operationen, die von JSON-Schritten konfiguriert werden.

Der Ablauf beim Laden mit `TrlRuleSetJson.ParseFile(...)` ist:

1. Die Rule-Set-Datei wird als JSON gelesen.
2. Der Resolver lädt alle Shared Libraries aus dem benachbarten `shared`-Ordner.
3. Jeder Step mit `from`, z. B. `ThresholdColumnRanking.rankGroup`, wird durch das passende Fragment aus der Shared Library ersetzt.
4. Lokale Step-Werte überschreiben Werte aus dem Shared Fragment. Dadurch kann ein Rule Set ein Shared Fragment wiederverwenden und nur einzelne Parameter anpassen.
5. Aus dem normalisierten Rule Set und den verwendeten Shared Libraries wird eine Checksum berechnet.
6. Der Validator prüft Workflows, Step-IDs, unterstützte Operationen und die für jede Operation benötigten Argumente.

Zur Laufzeit wird ein Workflow per ID ausgeführt:

```csharp
var engine = TrlRuleEngine.FromFile("rules/dtv-single-couple-placement.tas.json");
var result = engine.Execute<DanceMarks, DanceResult>("rankDance", input);
```

Die Engine führt die Steps in der Reihenfolge der JSON-Datei aus. Jeder Step schreibt sein Ergebnis unter seiner `id` in den Ausführungskontext. Spätere Steps können diese Ergebnisse über konfigurierte IDs wieder lesen, z. B. `danceResults` und `roundResult` in `compose.competitionResult`.

## Operationen

TRL kann ohne C#-Änderung alle Regeln ausdrücken, die sich aus diesen vorhandenen Operationen zusammensetzen lassen:

- `group.rankByThresholdColumns`: Wertet eine einzelne Gruppe aus, indem Platzspalten bis zu einem konfigurierten Schwellwert betrachtet werden.
- `group.rankAllByThresholdColumns`: Wendet dieselbe Gruppenwertung auf alle Gruppen eines Wettbewerbs an.
- `aggregate.rankPlacements`: Aggregiert bereits berechnete Platzierungen und löst Gleichstände nach konfigurierten Tie-Breaks.
- `aggregate.rankFromGroupResults`: Aggregiert direkt aus vorher berechneten Gruppenergebnissen.
- `criteria.evaluateRound`: Leitet aus Kriterienpunkten Wertungsrichterplätze, Auswahlentscheidungen oder Platzierungen ab.
- `compose.competitionResult`: Führt Zwischenergebnisse zu einem CompetitionResult zusammen.

Die erlaubten Operationen und ihre Pflichtargumente sind in `RuleOperationSchema.cs` definiert. Das ist bewusst der stabile Vertrag zwischen JSON und C#.

## Was JSON steuern kann

Regeldateien und Shared Libraries können unter anderem Folgendes ohne C#-Änderung konfigurieren:

- Workflows und Step-Reihenfolgen.
- Wiederverwendung von Shared Fragmenten über `from`.
- Schwellwertformeln wie `floor(mark_count / 2) + 1`.
- Aggregations- und Tie-Break-Konfigurationen.
- Kriterien, Wertungsrichtergruppen, Punkteskalen und Rundentypen.
- Output-Verkettung zwischen Steps.

Nicht ohne C#-Änderung möglich ist eine komplett neue primitive Operation, z. B. ein bislang unbekannter Algorithmus, der nicht durch die vorhandenen Operationen beschreibbar ist. Dafür müsste eine neue generische Engine Operation implementiert und im Operation Schema registriert werden.

## Umgesetzte Regeln

- Regeln 5 bis 8: Reihenfolge je Tanz über absolute Majorität, grössere Majorität, niedrigere Summe, Spaltenerweiterung und geteilte Plätze.
- Regeln 9a und 9b: Endausrechnung über Platzsummen und Erkennung von Punktgleichheit.
- Regeln 10a bis 10e: Auflösung von Punktgleichheit über Anzahl und Summe der Platzierungen `place or better`.
- Regeln 11a bis 11d: Auflösung verbleibender Gleichstände über alle Wertungsrichterwertungen aller Tänze.
- Formation RJS nach TSO G Teil II 67-69: Kriterien `TQ`, `MM`, `TS`, `CP`, Punkte 1-10, Kreuzableitung für Vor-/Zwischenrunden, Platzableitung für End-/Platzierungs-/Stichrunden, Platzwertung per Majoritätssystem und Gleichstandsentscheidung über die unteren Wertungsrichter.

Geteilte Plätze werden als Mittelwert der freien Plätze gespeichert, z. B. `1.5`.

## Shared Rule Libraries

Konkrete TRL Rule Sets können Bausteine aus `rules/shared` importieren. Die Datei `uses` dokumentiert die fachlichen Abhängigkeiten, während `from`-Referenzen konkrete Step-Fragmente in den normalisierten Workflow übernehmen.

Beispiel:

```json
{
  "uses": [
    "ThresholdColumnRanking",
    "AggregatePlacementTieResolution"
  ],
  "workflows": {
    "rankDance": {
      "output": "result",
      "steps": [
        {
          "id": "result",
          "from": "ThresholdColumnRanking.rankGroup"
        }
      ]
    }
  }
}
```

Der C#-Loader `TrlRuleSetJson.ParseFile(...)` löst diese Referenzen relativ zur `.tas.json`-Datei auf.

## Regel-Checksums

Beim Laden mit `TrlRuleSetJson.ParseFile(...)` wird eine SHA-256-Checksum über das normalisierte Rule Set und alle verwendeten Shared Libraries berechnet. Der Wert steht in `ruleSet.Checksum.Value`, inklusive der berücksichtigten Regel-IDs in `ruleSet.Checksum.IncludedRules`.

Der Validator liefert denselben Wert über `ValidateDetailed(...)` und kann gegen einen erwarteten Wert prüfen:

```csharp
var ruleSet = TrlRuleSetJson.ParseFile("rules/dtv-formation-rjs.tas.json");
var result = new RuleSetValidator().ValidateDetailed(ruleSet, expectedChecksum);
```

für Manipulationsschutz sollte der erwartete Wert aus einer vertrauenswürdigen Quelle kommen, z. B. Release-Metadaten oder einer signierten Konfiguration. Das optionale Feld `expectedChecksum` in der `.tas.json` ist praktisch für lokale Konsistenzprüfungen, aber kein starker Schutz, wenn die Regeldatei selbst verändert werden kann.

## Ausführen

```powershell
dotnet build TAS.TRL.slnx -v minimal
dotnet test TAS.TRL.slnx
```

Die xUnit-Tests prüfen unter anderem die TSO-Anhang-2-Beispiele B, D, E, K und M sowie RJS-Auswahlrunden, RJS-Platzrunden und den unteren-Wertungsrichter-Tiebreak. Der Solution-Testlauf enthält auch den Live-Test gegen die Tanzsport-Portal-API:

```powershell
dotnet test TAS.TRL.slnx
```

Der Test liest die 2026-Ligabereiche aus `https://ev.tanzsport-portal.de/api/v2/ergebnisse/formationen/ligabereiche/stdlat`, ruft die einzelnen Riegen über `https://ev.tanzsport-portal.de/api/v2/ergebnisse/formationen/riegen/{id}` ab und vergleicht die veröffentlichten Platzwertungen mit dem Interpreter.
