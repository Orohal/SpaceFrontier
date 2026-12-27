# Architektur – SPACE FRONTIER

Stand: 2026-12-27 | Status: **verbindliches Zielkonzept** (noch nicht implementiert; aktueller Stand siehe `Technical-Analysis.md`)

## 1. Leitprinzipien (Master Prompt §2)

- **Persistente Spielwelt** mit gemeinsamer Raumstation und gemeinsamen Ressourcen für alle Spieler.
- **Player-Host**: Ein Spieler übernimmt die Host-Rolle; der Host ist gleichzeitig **autoritativer Server**.
- **Maximal 10 Spieler** pro Spielwelt einschließlich Host; im Einzelspieler ist der lokale Host die einzige Instanz.
- **Kein verpflichtender Dedicated Server**, aber eine Architektur, die einen späteren Dedicated-Server-Betrieb ermöglicht.
- Klare Trennung von deterministischer Simulation, Netzwerkautorität, Persistenz und Präsentation.

## 2. Schichtenmodell

```text
+---------------------------------------------------------------------------+
| Godot-Präsentations- & Netzwerkschicht (Scenes/, Scripts/Networking/)        |
|  UI: Hauptmenü, Lobby, HUD, Stations-/Flotten-/Ressourcen-/Kartenansichten   |
|  Networking: NetworkManager, HostManager, ClientManager, LobbyManager,      |
|              SessionManager, PlayerManager, ReplicationManager,             |
|              NetworkObjectRegistry, NetworkEventSystem                       |
|  Transport: Godot MultiplayerAPI + ENetMultiplayerPeer                       |
|  Adapter: Godot-Typen <-> reine C#-Daten (System.Numerics), nur Networking  |
+------------------------------------+--------------------------------------+
                                     | Commands / Snapshots / Events
                                     v
+---------------------------------------------------------------------------+
| Reiner C#-Simulationskern (Scripts/Core, Gameplay, Ships, Stations, Combat, |
| AI, Economy, Factions, Missions, Permissions)                               |
|  - ausschließlich .NET-Basisklassen / System.Numerics, KEINE Godot-Typen    |
|  - Fixed-Tick-Simulation, Flugphysik, Kampf, KI, Wirtschaft, Missionen      |
|  - vollständig serialisierbarer WorldState, deterministisch testbar         |
+------------------------------------+--------------------------------------+
                                     | Repository-/Snapshot-Schnittstelle
                                     v
+---------------------------------------------------------------------------+
| Persistenzschicht (Scripts/Persistence/)                                    |
|  SQLite (Microsoft.Data.Sqlite 10.0.16) + versionierte JSON-Definitionen    |
+---------------------------------------------------------------------------+
```

**Host-Prozess:** Simulationskern + Persistenz + Autorität + Präsentation/Netzwerk.  
**Client-Prozess:** Präsentation + lokale Eingabe Prediction/Reconciliation/Interpolation, **keine** verbindliche Simulation oder Persistenz der Welt.

**Begründung des reinen C#-Kerns:** Unit-/Headless-Tests laufen per `dotnet test` ohne Godot-Runtime; die Simulationslogik ist unabhängig von Szenen-/Node-Lebenszyklen; für einen späteren Dedicated Server kann derselbe Kern ohne Render-/UI-Schicht betrieben werden. Typkonvertierung (z. B. `System.Numerics.Vector3`/`Quaternion` ↔ Godot-Vektoren) findet ausschließlich in den Adaptern der Präsentations-/Netzwerkschicht statt.

## 3. Simulations- und Synchronisationsmodell

- **Fixed-Tick-Simulation:** Der Host treibt die Welt in festen Schritten (Zielwert: 30 Hz, bei Implementierung zu messen und zu validieren). Eingaben tragen `tick` und `sequence`; Persistenz schreibt nur zwischen abgeschlossenen Ticks.
- **Server Authority:** Nur der Host berechnet verbindliche Positionen, Treffer, Schaden, Ressourcen, Bauvorgänge, Produktion, Missionen und NPC-KI (`MultiplayerConcept.md`).
- **Client Prediction + Server Reconciliation:** Der Client sagt die Bewegung des eigenen Schiffs voraus, erhält vom Host bestätigte Ticks (`ack_sequence`) und korrigiert durch Re-Simulation noch nicht bestätigter Eingaben.
- **Interpolation / begrenzte Extrapolation:** Fremde Schiffe, NPCs und Projektile werden über gepufferte Snapshots interpoliert; Extrapolation nur kurzfristig mit anschließender Korrektur.
- **Relevanzfilterung & Deltas:** Station, gemeinsame Ressourcen und Missionen gehen an alle; Schiffe, Projektile und NPC-Einheiten nach Sektor/Reichweite (Relevanz-Scope). Snapshots übertragen nur geänderte Felder relativ zu einem Basistick; Periodische Voll-Snapshots dienen der Resynchronisation.

## 4. Rollen-, Berechtigungs- und Audit-Konzept

Acht Rollen gemäß Master Prompt §5: **Stationskommandant**, **Stellvertretender Kommandant**, **Ingenieur**, **Pilot**, **Flottenkommandant**, **Händler**, **Forscher**, **Crewmitglied**.

- Berechtigungen sind individuell konfigurierbar (u. a. Module bauen, Ressourcen ausgeben, Schiffe bauen, Missionen starten, Verteidigungsanlagen verwalten, Spielerrechte ändern).
- Jede Aktion wird auf dem Host gegen Rolle + Overrides geprüft; Ablehnungen werden mit Grund im `audit_log` erfasst.
- Bauaktionen und Ressourcenänderungen laufen in einer SQLite-Transaktion mit eindeutiger `operation_id`/`idempotency_key` zur Verhinderung doppelter Abbuchungen und konkurrierender Bauvorgänge (`DataModel.md`).

## 5. Modulübersicht – Namespace-Ordner aus `Scripts/`

Der Master Prompt (§15) legt folgende Ordner und Namespaces fest (`SpaceFrontier.<Ordner>`). Die Tabelle beschreibt die verbindliche Zielstruktur; der tatsächliche Implementierungs- und Teststand wird in `Roadmap.md` geführt.

| Ordner | Namespace | Verantwortlichkeit | Godot-Abhängigkeit |
|---|---|---|---|
| `Scripts/Core/` | `SpaceFrontier.Core` | Fixed-Tick-Loop, Zeit/Ticks, stabile IDs, WorldState-Container, Adapter-Interfaces, Mathe-/Serialisierungsbasis | nein |
| `Scripts/Gameplay/` | `SpaceFrontier.Gameplay` | Sitzungs-/Weltzustand, Spieler-Sitzung, Input-Command-Verarbeitung, Spielregeln | nein |
| `Scripts/Ships/` | `SpaceFrontier.Ships` | 12 Schiffsklassen, 6DOF-Flugmodell, Ausstattung, Schilde/Panzerung, Energiebudget | nein |
| `Scripts/Stations/` | `SpaceFrontier.Stations` | Gemeinsame Station, Modulgraph, Bau/Upgrade/Reparatur, Energieversorgung, Verteidigungsanlagen | nein |
| `Scripts/Combat/` | `SpaceFrontier.Combat` | Laser/Plasma/Raketen/Torpedos, Projektile, Treffer, Schaden, Explosionen, Punktverteidigung, Systemschaden | nein |
| `Scripts/AI/` | `SpaceFrontier.AI` | Gegner-/Verbündeten-KI, Patrouillen, Eskorten, Flottenformationen, Angriff/Verteidigung/Rückzug, Handels-KI (nur Host) | nein |
| `Scripts/Economy/` | `SpaceFrontier.Economy` | Ressourcenabbau, Produktion, Forschung, Schiffsbau, Handel, Lager, Reparaturen | nein |
| `Scripts/Factions/` | `SpaceFrontier.Factions` | Fraktionen, Beziehungen, Diplomatie, eigenständige NPC-Fraktionsentscheidungen | nein |
| `Scripts/Missions/` | `SpaceFrontier.Missions` | Einzel-/Koop-/dynamische Missionen, Ziele, Missionsketten, Belohnungen, Zeitlimits | nein |
| `Scripts/Networking/` | `SpaceFrontier.Networking` | NetworkManager, HostManager, ClientManager, LobbyManager, SessionManager, PlayerManager, ReplicationManager, NetworkObjectRegistry, NetworkEventSystem | **ja** (MultiplayerAPI, ENetMultiplayerPeer, Godot-Knoten/RPCs) |
| `Scripts/Persistence/` | `SpaceFrontier.Persistence` | PersistenceManager, SQLite-Repositories, Migrationen, Snapshots, Backup/Restore, Korruptionsprüfung | nein (Microsoft.Data.Sqlite) |
| `Scripts/Permissions/` | `SpaceFrontier.Permissions` | PermissionManager, Rollenmodell, Berechtigungsprüfung, Audit-Log-Schreibung | nein |

Weitere Top-Level-Ordner gemäß Master Prompt §15: `Assets/`, `Scenes/` (u. a. `Scenes/MainMenu/MainMenu.tscn`), `Editors/MapEditor/`, `Editors/MissionEditor/`, `Server/` (späterer Dedicated-Server-Einstiegspunkt), `Data/` (versionierte JSON-Definitionen), `Tests/`, `Documentation/`.

## 6. Laufzeit-Datenfluss (Ziel)

**Host:** Godot-Input/Netzwerk → `InputCommand`/`BuildRequest` validieren → Fixed-Tick-Simulation (Kern) → Ereignisse in `events`/`audit_log`, Transaktionen in SQLite → Snapshot/Delta an relevante Clients → Präsentation.

**Client:** Lokaler Input → Prediction für eigenes Schiff → `InputCommand` an Host → empfangene `Snapshot`s → Server Reconciliation + Interpolation → Präsentation/HUD. Clients senden niemals verbindliche Ressourcen-, Schadens- oder Trefferwerte.

## 7. Qualitätssicherung

- **Headless-Unit-Tests** (`Tests/`): Flugphysik, Kollision/Treffer, Wirtschaft/Transaktionen, Berechtigungen, Migrationen, Snapshot-Serialisierung – ohne Godot-Runtime.
- **Godot-Integrationstests:** Szenenstart, C#-Skriptkompilierung mit Godot 4.8, Hauptmenü → Lobby → Spiel.
- **Multiplayer-Tests:** 1 Host + 9 Clients (10 gesamt), Host-Authority-Validierung, Relevanz-/Delta-Verhalten, Latenz/Jitter, Wiederverbindung, Host-Abbruch.
- **Regel:** Keine Funktion wird ohne Implementierung und bestandenen Test als „Fertig“ markiert (`Roadmap.md`).
