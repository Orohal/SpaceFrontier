# SPACE FRONTIER

Godot 4.8 .NET / C# Prototyp-Basis für ein persistentes Koop-Weltraumspiel (Player-Host, max. 10 Spieler inkl. Host, gemeinsame Station, gemeinsame Ressourcen).

## Verbindliche Architektur (aktueller Stand)

- **Player-hosted Multiplayer**: Host startet ENet-Server in der Spielanwendung (`ENetMultiplayerPeer`), Clients verbinden per IP/Port. Host ist autoritativer Server.
- **Persistente Welt**: SQLite-Snapshot (`user://Saves/world.sqlite`) mit atomarem Schreiben, Integritätsprüfung und Backups.
- **Gemeinsame Station/Ressourcen**: ein Stationszustand, gemeinsamer Ressourcenpool, Rollen/Berechtigungen + Audit-Log, idempotente Operation-IDs.
- **Simulation**: deterministischer C#-Kern (`Scripts/*` ohne Godot-Abhängigkeit für Kernlogik), Godot für Szene/UI/Netzwerk.

## Voraussetzungen

- Windows 10/11
- .NET SDK 10.0.x
- Godot 4.8 .NET (Mono) — lokal verwendet: `D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`

## Build / Test

```powershell
dotnet build SpaceFrontier.csproj
dotnet test Tests/SpaceFrontier.Tests.csproj
```

Godot-Import (Headless):

```powershell
& "D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --headless --path . --import --quit
```

## Start (Editor)

1. Godot 4.8 Mono öffnen, Projektordner `D:\tmp\SPACE FRONTIER` importieren.
2. Hauptszene: `Scenes/MainMenu/MainMenu.tscn`.
3. Host: Spielername/Port setzen, „Host erstellen“ oder „Einzelspieler starten (lokaler Host)“.
4. Client: IP/Port/Name setzen, „Spiel beitreten“.

## Steuerung (Prototyp)

- `W/S` Schub vor/zurück, `A/D` Strafe links/rechts, `R/F` hoch/runter
- Pfeile Pitch/Yaw, `Q/E` Roll, `Shift` Boost, `Space`/LMT Feuer
- `T` Ziel wechseln, `Tab` Kamera, `B` Stationsbau, `Esc` Sitzung verlassen

## Netzwerk-Hinweis

- Standard-Port: UDP `7777` (konfigurierbar). Für Internet-Host muss UDP-Port im Router/Firewall freigegeben werden.
- NAT/UPnP/Relay sind noch nicht implementiert; siehe `Documentation/MultiplayerConcept.md`.

## Dokumentation

- `Documentation/Technical-Analysis.md`
- `Documentation/Architecture.md`
- `Documentation/DataModel.md`
- `Documentation/MultiplayerConcept.md`
- `Documentation/PersistenceConcept.md`
- `Documentation/Roadmap.md`

## Status

Prototyp-Basis mit automatisierten Kern-Tests (18/18). Kein Anspruch auf „fertiges“ Gameplay/Netzwerk-End-to-End; siehe Roadmap.

## Lizenz / License

Dieses Projekt steht unter der **MIT-Lizenz**. Siehe [LICENSE](LICENSE).

Drittanbieter-Lizenzen: siehe [THIRD-PARTY-LICENSES.md](THIRD-PARTY-LICENSES.md).

Original-Universum: Alle Namen, Designs, Geschichten und Fraktionen sind originale Schöpfungen.
Atmosphärisch inspiriert von Babylon 5, aber kein Inhalt wurde aus bestehenden Franchises übernommen.

