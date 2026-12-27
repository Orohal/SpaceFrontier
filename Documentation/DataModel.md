# Datenmodell – SPACE FRONTIER

Stand: 2026-12-27 | Status: **verbindliches Zielschema / Implementierungsgrundlage** (Schema im Code: `Scripts/Persistence/WorldDatabase.cs`; Abweichungen bei Erweiterungen im selben Migrationspfad dokumentieren)

> Dies ist das verbindliche Schema der Master-Prompt-Architektur. Abweichende Zwischenstände einer Implementierung sind auf diese 16 Tabellen und die unten festgelegten Regeln zu bringen, bevor Persistenz in `Roadmap.md` als „Fertig“ markiert wird.

## 1. Grundlagen

- **Autoritative Quelle:** SQLite-Datenbank auf dem Host (`Microsoft.Data.Sqlite 10.0.16`), eine Datenbank pro `world_id`.
- **JSON:** Konfigurations-, Schiffs-, Modul-, Fraktions- und Missionsdefinitionen unter `Data/` mit `schemaVersion`; zusätzlich serialisierbare `WorldSnapshot`-Dateien für Snapshots/Transport.
- **Datentyp-Konventionen:** `TEXT` für `Guid` (36 Zeichen) und IDs, `INTEGER` für Ticks/Unix-Sekunden sowie Ressourcenmengen (Ganzzahl-Einheiten, kein Fließkomma-Geld), `REAL` für Positionen/Rotationen, `TEXT` (JSON) für strukturierte Zusatzdaten.
- **Host-Unabhängigkeit:** Keine Welt-Tabelle referenced eine ENet-Peer-ID, IP-Adresse oder Prozess-ID; Spieler werden über stabile `player_id` (`Guid`) identifiziert.

## 2. SQLite-Schema (16 Tabellen)

Spaltenangaben sind die verbindlichen Kernfelder; Detailfelder werden bei Implementierung ergänzt und über Migrationen versioniert.

| Tabelle | Zweck | Kernspalten |
|---|---|---|
| `world_meta` | Weltidentität, Version, Speicherstatus | `world_id TEXT PK`, `schema_version INTEGER`, `data_version INTEGER`, `world_name TEXT`, `created_utc INTEGER`, `updated_utc INTEGER`, `last_tick INTEGER`, `last_save_utc INTEGER`, `frozen INTEGER`, `checksum TEXT` |
| `players` | Stabile Spieleridentitäten, Rollen, Fortschritt | `player_id TEXT PK` (Guid), `display_name TEXT`, `role TEXT`, `permission_overrides_json TEXT`, `faction_id TEXT`, `created_utc INTEGER`, `last_seen_utc INTEGER` |
| `ships` | Spieler- und NPC-Schiffe, Ausstattung, Zustand | `ship_id TEXT PK`, `owner_player_id TEXT FK players`, `ship_class TEXT`, `name TEXT`, `sector_id TEXT`, `pos_x/y/z REAL`, `rot_x/y/z/w REAL`, `vel_x/y/z REAL`, `hull INTEGER`, `shield INTEGER`, `energy INTEGER`, `loadout_json TEXT`, `status TEXT` |
| `station_modules` | Gemeinsame Raumstation, Modulgraph | `module_id TEXT PK`, `station_id TEXT`, `module_type TEXT`, `grid_x/grid_y/grid_z INTEGER`, `level INTEGER`, `hp INTEGER`, `energy_draw INTEGER`, `built_by_player_id TEXT FK players`, `build_operation_id TEXT FK operation_ledger`, `built_utc INTEGER` |
| `resources` | Gemeinsamer Stationsspeicher | `world_id TEXT`, `resource_type TEXT`, `amount INTEGER`, `capacity INTEGER`, `updated_utc INTEGER`, **PK** `(world_id, resource_type)` |
| `production` | Produktionsanlagen und Queues | `production_id TEXT PK`, `module_id TEXT FK station_modules`, `output_resource TEXT`, `amount_per_tick INTEGER`, `progress INTEGER`, `queue_json TEXT`, `active INTEGER`, `started_tick INTEGER` |
| `research` | Forschung der Gemeinschaft | `research_id TEXT PK`, `tech_id TEXT`, `state TEXT`, `progress INTEGER`, `required_resources_json TEXT`, `started_by_player_id TEXT FK players`, `started_tick INTEGER`, `completed_utc INTEGER` |
| `factions` | Fraktionsdefinitionen und Haltung | `faction_id TEXT PK`, `name TEXT`, `home_sector TEXT`, `default_attitude INTEGER`, `description_json TEXT` |
| `diplomacy` | Beziehungen und Verträge zwischen Fraktionen | `faction_a TEXT FK factions`, `faction_b TEXT FK factions`, `standing INTEGER`, `state TEXT`, `treaty_json TEXT`, `updated_tick INTEGER`, **PK** `(faction_a, faction_b)` |
| `missions` | Einzel-, Koop- und dynamische Missionen | `mission_id TEXT PK`, `mission_type TEXT`, `state TEXT`, `owner_player_id TEXT FK players`, `coop INTEGER`, `faction_id TEXT FK factions`, `objectives_json TEXT`, `rewards_json TEXT`, `time_limit_sec INTEGER`, `started_tick INTEGER`, `deadline_utc INTEGER`, `chain_next_id TEXT` |
| `discoveries` | Erkundungen pro Spieler | `discovery_id TEXT PK`, `player_id TEXT FK players`, `target_type TEXT`, `target_id TEXT`, `sector_id TEXT`, `discovered_utc INTEGER`, **UNIQUE** `(player_id, target_type, target_id)` |
| `trade` | Abgeschlossene Handelsvorgänge | `trade_id TEXT PK`, `operation_id TEXT FK operation_ledger`, `seller_player_id TEXT`, `buyer_player_id TEXT`, `faction_id TEXT`, `resource_type TEXT`, `amount INTEGER`, `price INTEGER`, `executed_tick INTEGER` |
| `events` | Spielereignisse (Chronik/Zeitachse) | `event_id TEXT PK`, `tick INTEGER`, `occurred_utc INTEGER`, `event_type TEXT`, `severity TEXT`, `actor_player_id TEXT`, `payload_json TEXT` |
| `audit_log` | Unveränderliches Protokoll wichtiger Aktionen | `audit_id INTEGER PK AUTOINCREMENT`, `occurred_utc INTEGER`, `tick INTEGER`, `actor_player_id TEXT`, `action TEXT`, `target_type TEXT`, `target_id TEXT`, `allowed INTEGER`, `reason TEXT`, `operation_id TEXT`, `details_json TEXT` |
| `operation_ledger` | Idempotente, atomare Vorgänge (Bau/Handel/Ressourcen) | `operation_id TEXT PK` (Guid), `idempotency_key TEXT UNIQUE`, `operation_type TEXT`, `actor_player_id TEXT`, `state TEXT`, `created_tick INTEGER`, `applied_tick INTEGER`, `resource_delta_json TEXT`, `result_json TEXT` |
| `backups` | Backup- und Restore-Metadaten | `backup_id TEXT PK`, `world_id TEXT`, `kind TEXT`, `created_utc INTEGER`, `schema_version INTEGER`, `file_path TEXT`, `size_bytes INTEGER`, `checksum_sha256 TEXT`, `restore_count INTEGER` |

Indizes (Ziel): Fremdschlüssel, `events(tick)`, `audit_log(occurred_utc)`, `operations_ledger(state, created_tick)`, `discoveries(player_id, sector_id)`. `PRAGMA foreign_keys = ON`.

## 3. Versionierung und Migrationen

- `world_meta.schema_version` enthält die Schema-Version der Datenbank; JSON-Definitionen tragen ein eigenes `schemaVersion`.
- Migrationen sind nummerierte, deterministische, vorwärts gerichtete Skripte (`0001_init`, `0002_...`), die nur auf dem Host laufen.
- Ablauf: **Backup vor Migration** → `PRAGMA integrity_check` → `BEGIN IMMEDIATE` → Migration + `schema_version` aktualisieren → `COMMIT` → erneute Integritätsprüfung; bei Fehler `ROLLBACK` und Starten mit der alten, unveränderten Datenbank.
- Downgrade ist nicht vorgesehen; beim Öffnen einer unbekannten/neueren `schema_version` wird die Welt nicht überschrieben, sondern mit Fehler abgelehnt.

## 4. Atomare Schreibvorgänge

- **Single-Writer:** Ausschließlich der Host schreibt in die SQLite-Datenbank; Schreibanfragen werden über eine Warteschlange serialisiert und nie direkt aus Godot-Signal-/Frame-Callbacks parallel ausgeführt.
- **Transaktion pro Vorgang:** `BEGIN IMMEDIATE` … `COMMIT`, bei jeder Ausnahme `ROLLBACK`; `PRAGMA journal_mode = WAL`, `PRAGMA synchronous = FULL`, `PRAGMA foreign_keys = ON`.
- **Idempotenz:** Jede buchungsrelevante Aktion (Bau, Ressourcenausgabe, Handel) erhält eine eindeutige `operation_id` und `idempotency_key` in `operation_ledger`. Wiederholte Anfragen (Netzwerk-Retry, doppelter Klick) werden erkannt und nicht erneut gebucht.
- **Reihenfolge:** Erst Transaktion + Commit auf dem Host, dann Bestätigung/Broadcast an Clients. Ein abgelehnter Vorgang erzeugt einen Eintrag in `audit_log` (`allowed = 0`, `reason`).

## 5. WorldSnapshot-Struktur

Ein `WorldSnapshot` ist die vollständige, host-unabhängige Serialisierung des Weltzustands (SQLite liefert die Daten, JSON/ Binärformat dient für Snapshot-Datei und ggf. Host-Übergabe):

```text
WorldSnapshot
├── SchemaVersion : int
├── WorldId       : Guid          (unabhängig vom Host)
├── Tick          : long
├── SavedAtUtc    : long          (Unix-Sekunden)
├── WorldMeta     : { world_name, schema_version, data_version, frozen, ... }
├── Players       : PlayerState[]        (player_id = Guid, role, ...)
├── Ships         : ShipState[]
├── Station       : { station_id, StationModuleState[] }
├── Resources     : ResourceEntry[]      (gemeinsamer Speicher)
├── Production    : ProductionState[]
├── Research      : ResearchState[]
├── Factions      : FactionState[]
├── Diplomacy     : DiplomacyState[]
├── Missions      : MissionState[]
├── Discoveries   : DiscoveryState[]
├── Trade         : TradeState[]
├── EventsTail    : EventRecord[]        (letzte Ereignisse)
├── AuditTail     : AuditRecord[]        (letzte Audit-Einträge)
└── ChecksumSha256: string              (über kanonische Serialisierung)
```

Beim Laden werden `SchemaVersion` und `ChecksumSha256` geprüft; bei Abweichung wird nicht in die aktive Welt übernommen, sondern ein Backup/Restore verlangt.

## 6. Stabile Spieler-IDs und Host-Wechsel

- `player_id` ist eine beim ersten Beitritt erzeugte `Guid`, die lokal beim Client gespeichert wird und unabhängig von ENet-Peer-ID, IP-Adresse und frei wählbarem `display_name` bleibt.
- ENet-Peer-IDs dienen ausschließlich der Laufzeitzuordnung von Nachrichten und werden nie persistiert.
- Da Welt und Spieleridentitäten an `world_id`/`player_id` gebunden sind, kann ein neuer Host eine gespeicherte Welt übernehmen, sobald die Architektur dies unterstützt. **Zunächst ist kein automatischer Host-Migrationsmechanismus vorgesehen** (Master Prompt §4); der spätere Dedicated Server nutzt dasselbe Schema.
