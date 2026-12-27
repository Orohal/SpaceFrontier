# Persistenzkonzept – SPACE FRONTIER

Stand: 2026-12-27 | Status: **verbindliches Zielkonzept** (noch nicht implementiert)

## 1. Speicherarchitektur

| Ebene | Technologie | Zweck | Ort |
|---|---|---|---|
| Weltzustand (autoritativ) | SQLite via `Microsoft.Data.Sqlite 10.0.16` | Alle persistierten Spielzustände, Transaktionen, Audit-Log | `Saves/world_<world_id>/world.db` (Vorschlag; Pfad konfigurierbar) |
| Periodische Snapshots | `WorldSnapshot` (serialisiert, mit SHA-256-Prüfsumme) | Konsistenter Gesamtzustand für Wiederherstellung/Host-Übernahme | `Saves/world_<world_id>/snapshots/` |
| Backups | Kopie der DB + Prüfsumme | Schutz vor Korruption und fehlgeschlagenen Migrationen | `Saves/world_<world_id>/backups/` |
| Konfiguration & Definitionen | Versioniertes JSON (`schemaVersion`) | Schiffe, Stationsmodule, Fraktionen, Missionen, Balancing, Einstellungen | `Data/` (im Projekt) |

`Saves/` ist in `.gitignore` ausgeschlossen; Spielstände werden nicht ins Repository committet. **Nur der Host** schreibt in die Welt-DB und verwaltet Snapshots/Backups; Clients besitzen keine autoritative Persistenz der Welt.

## 2. Persistierter Umfang (Master Prompt §4)

Universum/Sternensysteme, Planeten und Sektoren, gemeinsame Raumstation und Stationsmodule, gemeinsame Ressourcen, Produktionsanlagen und Forschung, Raumschiffe und Ausstattung, Spieler und Spielerfortschritt, Fraktionen und Diplomatie, Missionen und Missionsketten, Entdeckungen, Handelsdaten, Spielereignisse sowie `audit_log` und `operation_ledger`. Das konkrete Schema ist in `DataModel.md` festgelegt.

## 3. Speichervorgänge

- **Automatische Speicherung (Autosave):** Periodisch in konfigurierbarem Intervall (Vorschlag: 60 s bzw. definierte Tick-Anzahl, noch nicht festgelegt) ausschließlich an einer Tick-Grenze, damit kein halber Simulationsschritt gespeichert wird.
- **Periodische Snapshots:** Zusätzlich zum SQLite-Zustand wird ein vollständiger `WorldSnapshot` mit Prüfsumme geschrieben (Vorschlag: alle 5 Minuten, konfigurierbar). Atomar: erst temporäre Datei schreiben, Prüfsumme bilden, dann ersetzen.
- **Speicherung nach wichtigen Ereignissen:** Spielerbeitritt/-verlassen, Modulbau/Upgrade, Ressourcen- oder Handelsänderung, Missionsstart/-abschluss, Sektoren-/Systemwechsel, Rollenänderung, vor Sitzungsende. Jede dieser Aktionen ist bereits eine Transaktion (`DataModel.md` §4).
- **Transaktionssicherheit:** `BEGIN IMMEDIATE` … `COMMIT` / `ROLLBACK`, Single-Writer-Serialisierung, `PRAGMA journal_mode=WAL`, `PRAGMA synchronous=FULL`, `PRAGMA foreign_keys=ON`. Die Bestätigung an Clients erfolgt **nach** dem Commit.
- **Backup/Restore:** Rotierende Backups (periodisch, vor Migrationen, vor Restore) mit SHA-256-Prüfsumme in `backups`. Restore erfolgt ausschließlich aus einem verifizierten Backup in eine neue Kopie mit anschließendem `PRAGMA integrity_check` und Schema-/Checksum-Prüfung; die aktive DB wird nicht ohne explizite Bestätigung überschrieben.

## 4. Korruptionsschutz

- Prüfsumme in `world_meta.checksum` und in Snapshot-Dateien; `PRAGMA integrity_check` beim Öffnen und nach Migration/Restore.
- Atomare Dateiersetzung (temporäre Datei + Replace) für Snapshots und DB-Kopien; niemals direkt in die aktive Datei schreiben.
- Bei Abweichung: **kein** stillschweigendes Überschreiben oder Neuerzeugen der Welt; Fehler melden und letztes gültiges Backup/Snapshot als Wiederherstellungsoption anbieten.
- Ziel: Bei normalem Spielabbruch (Host beendet Sitzung, Client-Abbruch, Prozessende) darf die Welt **nicht** ihren letzten gültigen Zustand verlieren; ein harter Crash darf höchstens bis zum letzten Commit zurückfallen.

## 5. Migrationspfad

1. Beim Öffnen wird `world_meta.schema_version` gelesen und mit der vom Programm unterstützten Version verglichen.
2. Bei älterer Version: Backup anlegen → nummerierte Migrationen in Transaktion ausführen → `schema_version` setzen → `integrity_check`.
3. Bei unbekannter/neuerer Version: Öffnen ablehnen, kein Downgrade, kein Datenverlust.
4. JSON-Definitionen in `Data/` werden beim Laden gegen `schemaVersion` validiert; inkompatible Dateien werden abgelehnt statt stillschweigend fehlinterpretiert.

## 6. Offline-Host

Beendet der Host das Spiel, werden zuerst alle ausstehenden Änderungen committet und ein Snapshot/Backup gesichert; danach werden die Clients getrennt und die Sitzung geschlossen. Die Welt ist **eingefroren**: keine Ressourcenproduktion, keine Forschung, keine NPC-Simulation, kein Missionsfortschritt. Beim nächsten Start lädt der Host exakt diesen Zustand. Ein optionaler Offline-Fortschritt auf Basis gespeicherter Zeitpunkte ist erst später und explizit zu spezifizieren (nicht implementiert).

## 7. Host-Wechsel und Dedicated Server

- Die Datenbank ist an `world_id` gebunden, Spieler an stabile `player_id` (`Guid`); Peer-IDs, IP-Adressen und Prozess-IDs werden nicht persistiert (`DataModel.md` §6).
- Der vollständig serialisierbare `WorldSnapshot` erlaubt es einem anderen Host, eine gespeicherte Welt zu übernehmen, sobald die Sitzungs-/Autorisierungslogik dafür vorhanden ist. **Ein automatischer Host-Migrationsmechanismus wird zunächst nicht implementiert** (Master Prompt §4).
- Der spätere Dedicated Server verwendet dieselbe SQLite-DB, dasselbe Schema und dieselben Snapshots; der Player-Host bleibt der verbindliche Standardbetrieb.

## 8. Prüfziele (vor „Fertig“)

- Autosave + Snapshot + Restore ergeben identischen Weltzustand (Runs/Test mit `dotnet test`).
- Abbruch während Bau/Handel: keine halb gebuchte Transaktion, kein doppelter Abzug bei wiederholter `operation_id`.
- Migration von `schema_version N` nach `N+1` mit vorherigem Backup und erfolgreichem `integrity_check`; Ablehnung bei neuerer Version.
- Korruptionssimulation: beschädigte Datei wird erkannt, letztes gültiges Backup ist wiederherstellbar.
- Host-Ende mit 10 Spielern: alle Änderungen gespeichert, Clients getrennt, Welt beim Neustart eingefroren identisch.
