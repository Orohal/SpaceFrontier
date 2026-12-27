# Dedicated Server (Prototype)

## Status

Eigenständiges Godot-4.8-.NET-Serverprojekt unter `DedicatedServer/` (Headless). Nutzt den gemeinsamen Simulations-/Netzwerk-/Persistenz-Code aus `Scripts/` (per csproj-Link, keine Duplikate).

**Verifiziert:**
- `dotnet build DedicatedServer/SpaceFrontier.DedicatedServer.csproj` ✅
- Headless-Start: `Godot_v4.8-stable_mono_win64_console.exe --headless --path DedicatedServer` startet, lädt/erstellt DB, öffnet UDP 27015 ✅
- Bestehende Sim-/Persistenz-Tests: 18/18 ✅ (inkl. 10 Spieler, 11. abgewiesen, Save/Restore)

**Nicht end-to-end verifiziert:** echter Multi-Prozess-Join von 10 realen Clients, Lasttest CPU/RAM/Tick unter Netzlast, Godot-Exportpaket (Export-Templates nötig).

## Start

```powershell
& "D:\Tools\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --headless --path DedicatedServer
```

Oder `Tools/StartServer.bat` (Pfad zur Godot-Exe ggf. anpassen).

## Konfiguration

`DedicatedServer/config/server.ini` (wird beim ersten Start erzeugt). Vorlage: `server.ini.template`.

Wichtige Felder: `port` (UDP, Standard 27015), `max_players` (1-10), `autosave_interval`, `database_path`, `log_directory`, `allow_new_players`, `maintenance_mode`, `server_password` (optional).

## Konsole

`status`, `players`, `kick <name|peerId>`, `save`, `backup`, `announce <msg>`, `maintenance <on|off>`, `shutdown`, `help`.

## Persistenz

SQLite-DB unter `database_path` (relativ zum Arbeitsverzeichnis). Atomarer Save mit Integritätsprüfung + Backup. Beim Start wird der letzte gültige Stand geladen.

## Sicherheit / Grenzen

- Server-authoritative Simulation; Clients senden nur Eingaben/Requests.
- Join-Token (GUID) als Session/Reconnect-Token; optionales Serverpasswort; Maintenance/AllowNewPlayers-Schalter.
- Keine Klartext-Passwortspeicherung für Spieleraccounts (kein Accountsystem).
- Rate-Limiting/Replay-Schutz/Packet-Signing sind noch nicht vollständig implementiert.
- Keine UPnP/NAT-Automatik; UDP-Port muss ggf. freigegeben werden.
