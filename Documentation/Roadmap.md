# Roadmap - SPACE FRONTIER

Stand: 2026-12-27 | Grundlage: Master Prompt (`space-frontier-dev.md`, verbindliche Architektur)
Regel: **Keine Funktion wird ohne Implementierung UND Test als „Fertig“ markiert.**

## Gesamtstatus (ehrlich)

| Phase | Status | Nachweis / Hinweis |
|---|---|---|
| 1 Grundprojekt | **In Arbeit (Prototyp-Basis umgesetzt)** | `dotnet build SpaceFrontier.csproj` OK; Godot 4.8 headless `--import/--quit` OK; MainMenu + SpaceScene + Autoload + Input-Map vorhanden. Kein manueller Gameplay-Playtest im Editor protokolliert. |
| 2 Raumschiff-Prototyp | **In Arbeit (Kern umgesetzt, nicht vollständig verifiziert)** | 6DOF-Physik (`ShipPhysics`), Sternenfeld, Station, KI-Schiff, Kamera-Modi, HUD im Code. Automatisierte Physik-/Sim-Tests bestehen; kein End-to-End-Godot-Flugtest. |
| 3 Kampfsystem | **In Arbeit (Kern umgesetzt)** | Waffen/Projektile/Schilde/Hülle/Explosion/Subsystemschaden im Sim-Kern; Host-autoritativer Resolver. Tests: `Combat_HostResolvesFireDamageAndDestroyedShip`. Kein visueller VFX-/Balancing-Test. |
| 4 Multiplayer-Grundlage | **In Arbeit (Gerüst + Sim-Test)** | ENet Host/Client, Lobby/Join/Reconnect-Token, RPC-Pfade, Relevanzfilter/Codec/Interpolation/Prediction im Code. 10-Spieler-Lobby & Sequenzvalidierung per In-Process-Simulation getestet. **Nicht** als fertig: echter 2-Prozess ENet-Test, NAT/UPnP, 10 reale Clients. |
| 5 Persistenz | **In Arbeit (Kern getestet)** | SQLite (`WorldDatabase`) mit atomarem Temp-Write+Integritätsprüfung+Backup, Snapshot Save/Load/Restore. Tests: Save/Restore, Korruptions-Erkennung. Migrationen/periodische Snapshots/Live-Autosave vorhanden, aber kein Langzeit-/Abbruchtest. |
| 6 Gemeinsamer Stationsbau | **In Arbeit (Kern getestet)** | Modulbau/Upgrade, gemeinsame Ressourcen, 8 Rollen + individuelle Grants/Denials, Audit-Log, Operation-IDs/Idempotenz. Tests: Berechtigung, Doppeltbuchung verhindert, Energiebudget, Rollen. Kein Multi-Client-UI-E2E. |
| 7 Multiplayer-Kampfsystem | **In Arbeit (Kern umgesetzt, nicht vollstaendig verifiziert)** | Fixed-Tick/Command-Queue/Delta vorhanden; echtes reconciled Client-Prediction-Gameplay und 10-Client-Netzwerktest fehlen. |
| 8 Wirtschaft und Galaxie | **In Arbeit (Kern umgesetzt, teilweise getestet)** | Ressourcen/Produktion/Handel/Research/Schiffsbau + Fraktionsdaten/Diplomatie-Tick im Sim-Kern. Keine vollständige Galaxie-Simulation/UI/Tests. |
| 9 Missionen und Editoren | **In Arbeit (Mission-Service + Map/Mission-Editor vorhanden)** | Missionsmodelle/Service (Start/Fortschritt/Reward/Chain-Feld) im Kern; Map/Mission-Editor fehlen. |
| 10 Stabilisierung | **Noch nicht begonnen** | Nur erste Unit-Tests; keine Performance-/Langzeit-/Sicherheits-/Reconnect-Netzwerktests. |

## Verifizierte Nachweise (dieser Stand)

- Umgebung: Windows 10.0.19045 x64, .NET SDK 10.0.405, Godot 4.8.stable.mono.official (`D:\Tools\Godot_v4.8-stable_mono_win64`), Git 2.55.0. Siehe `Documentation/Technical-Analysis.md`.
- Build: `dotnet build SpaceFrontier.csproj` erfolgreich.
- Godot Headless Import: `Godot_v4.8-stable_mono_win64_console.exe --headless --path . --import --quit` erfolgreich.
- Automatisierte Tests: `dotnet test Tests/SpaceFrontier.Tests.csproj` → **18 erfolgreich, 0 fehlgeschlagen** (Lobby 10 Spieler, Reconnect/stabile IDs, Input-Validierung, Kampf/Schaden, Offline-Freeze, Host-Migration, Stationsbau/Berechtigung/Idempotenz/Energiebudget, Wirtschaft/Produktion/Handel/Forschung/Schiffsbau, Mission, Persistenz Save/Restore/Korruption, Codec/Interpolation/Prediction/Relevanz, 10-Spieler-Simulationsdelta).

## Nächste konkrete Schritte

1. **Echter Multiplayer-E2E**: zwei Godot-Prozesse (Host/Client) lokal starten, Join/Spawn/Input/Delta sichtbar prüfen; danach 10-Client-Smoke (Headless-Script).
2. **Client-Prediction/Reconciliation** im SpaceScene-Pfad verdrahten (lokales Schiff nicht nur autoritativ setzen).
3. **Snapshot/Restore für laufende Host-Session** beim Start sauber anbinden (Schema-Version/Migrationen testen).
4. **Stationsbau-UI** mit echten Operation-IDs serverseitig bestätigen und Audit-Log anzeigen.
5. **NPC-Flotten/Fraktionen** als hostseitige Simulation + Replikation ausbauen.
6. **Map/Mission-Editor** als eigene Godot-Toolszenen (Phase 9), erst nach stabilem Gameplay/Netz-Core.

## Offene Risiken

- ENet-RPCs sind im Code vorhanden, aber nicht mit realen getrennten Prozessen verifiziert.
- Client-Visualisierung für replizierte Remote-Schiffe ist prototypisch; Priorität ist Host-Authority-Korrektheit.
- NAT/UPnP/Relay nicht implementiert (nur als Konzept dokumentiert).
- Keine Sicherheits-/Anti-Cheat-Härtung über Validierung/Authority hinaus.

## Gemeinsames HQ (Stand 29.12.2026)
- Scripts/Stations/StationHeadquarters.cs ([Tool]): originales HQ im exakten Maßstab, 1 Einheit = 1 m.
  - Gesamtlänge **8.064,5 m** entlang -Z ab Andockspitze Z = 0.
  - Rotierender Hauptzylinder **840 m** Durchmesser, 4 Radiator-Flügel **380 m** über den Rumpf hinaus → **1.600 m** Gesamtdurchmesser.
  - Sektionen: vorn 20 % (1.612,90 m) / Zylinder 55 % (4.435,475 m) / Heck 25 % (2.016,125 m).
  - RotatingMainCylinder dreht sich unabhängig um die Längsachse Z; Andock-Sphäre und Fusionsreaktor-Träger stehen still.
  - Orthografische Referenzebenen profile.png, plan.png, ront.png unter Assets/Textures/StationRefs/ (Kalibrierungsrisse, austauschbar gegen eigene Blueprints; Generator Tools/generate_station_refs.py).
- StationView hostet das HQ + nicht-rotierende Spielermodule; Starfield-Sphäre und Kamera-Far-Plane auf 8-km-Maßstab erweitert; Spieler-/NPC-Spawns, KI-Ziele und Stationsverteidigung vor die Andockbucht verlegt.
- Steuerung: **F4** HQ-Inspektion (Front / Profil / Draufsicht), **F6** Referenzebenen ein/aus; Editor-Vorschau Scenes/Stations/HQPreview.tscn.
- Verifiziert: dotnet build (Client + Dedicated Server), dotnet test **53/53**, Godot Import/Export, MCP-Screenshots Front/Profil/Draufsicht und unabhängige Zylinderrotation.
