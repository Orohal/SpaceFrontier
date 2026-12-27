# Technische Analyse – SPACE FRONTIER

Stand: 2026-12-27 | Geprüft am: 2026-12-27 | Arbeitsverzeichnis: `D:\tmp\SPACE FRONTIER`

> Diese Datei dokumentiert die **verifizierte** Umgebung und den aktuellen Projektstand. Bindend für Architektur und Vorgehen ist der Master Prompt in `C:\Users\johoho\.config\opencode\agents\space-frontier-dev.md` (Godot 4 .NET / C#, Player-Host, max. 10 Spieler, persistente Welt, gemeinsame Station, kein verpflichtender Dedicated Server). Ältere Dokumentation im Git-Verlauf vor Commit `f0ec25b` (eigene Silk.NET-Engine) ist **veraltet** und gilt nicht mehr.

## 1. Verifizierte Umgebung

| Komponente | Verifizierter Wert | Prüfung |
|---|---|---|
| Betriebssystem | Windows 10 Pro, `10.0.19045` (Build), x64 | `[Environment]::OSVersion.Version`, `Win32_OperatingSystem` |
| .NET SDK | `10.0.405` (**ausgewählt**) und `8.0.428` | `dotnet --list-sdks` |
| .NET Runtime | `Microsoft.NETCore.App 10.0.16` (zusätzlich `8.0.34`; ASP.NET/WindowsDesktop entsprechend) | `dotnet --list-runtimes` |
| Zielframework | `net10.0` | `SpaceFrontier.csproj` |
| Godot | `4.8.stable.mono.official.6b1d9928d` unter `D:\Tools\Godot_v4.8-stable_mono_win64` (`Godot_v4.8-stable_mono_win64.exe`, `Godot_v4.8-stable_mono_win64_console.exe`) | `--version` |
| GodotSharp | `4.8.0`, `targetFramework="net10.0"` (nuspec geprüft) | `GodotSharp\Tools\nupkgs\GodotSharp.4.8.0.nupkg` |
| Lokale NuGet-Pakete | `Godot.NET.Sdk.4.8.0.nupkg`, `Godot.SourceGenerators.4.8.0.nupkg`, `GodotSharp.4.8.0.nupkg` + `.snupkg`, `GodotSharpEditor.4.8.0.nupkg` + `.snupkg` in `D:\Tools\Godot_v4.8-stable_mono_win64\GodotSharp\Tools\nupkgs` | Verzeichnisliste |
| NuGet-Quelle | `godot-local` → obiger `nupkgs`-Ordner (aktiviert), zusätzlich `nuget.org` | `dotnet nuget list source` |
| Datenbanktreiber | `Microsoft.Data.Sqlite` `10.0.16` (Paketreferenz im Projekt, im NuGet-Cache vorhanden) | `SpaceFrontier.csproj`, `%USERPROFILE%\.nuget\packages` |
| Git | `2.55.0.windows.5` | `git --version` |
| OpenCode CLI | `C:\Users\johoho\AppData\Roaming\npm\opencode` | Datei vorhanden |
| Agentenkonfiguration / Master Prompt | `C:\Users\johoho\.config\opencode\agents\space-frontier-dev.md` | Datei vorhanden, Inhalt gelesen |
| Paketquelle Erreichbarkeit | `https://api.nuget.org/v3/index.json` → HTTP 200 | Head-Request |

## 2. Aktueller Projektstand (verifiziert)

- `SpaceFrontier.csproj`: `Godot.NET.Sdk/4.8.0`, `net10.0`, `EnableDynamicLoading=true`, `Nullable=enable`, `ImplicitUsings=enable`, `RootNamespace=SpaceFrontier`, `LangVersion=latest`, `AllowUnsafeBlocks=false`, `PackageReference Microsoft.Data.Sqlite 10.0.16`.
- `project.godot`: `config_version=5`, `config/name="SPACE FRONTIER"`, `config/description="Persistent 10-player cooperative 3D space game"`, `run/main_scene="res://Scenes/MainMenu/MainMenu.tscn"`, `config/features=PackedStringArray("4.8", "C#", "Forward Plus")`, `project/assembly_name="SpaceFrontier"`. Enthalten sind Eingabeaktionen `ship_thrust_forward/back`, `ship_strafe_left/right/up/down`, `ship_pitch_up/down`, `ship_yaw_left/right`, `ship_roll_left/right`, `ship_boost`, `ship_fire`, `ship_target_next`, `camera_next`.
- `SpaceFrontier.slnx` und `.gitignore` vorhanden (ignoriert u. a. `.godot/`, `bin/`, `obj/`, `Saves/`).
- Git-HEAD: `f0ec25b` „Remove legacy custom-engine project to start Godot rebuild“. Zum Analysezeitpunkt lagen im Working Tree nur die Bootstrap-Dateien; `Scripts/` wird parallel zur Dokumentation aufgebaut, und die in `project.godot` referenzierte Hauptmenü-Szene `res://Scenes/MainMenu/MainMenu.tscn` war noch nicht vorhanden.
- Damit ist die Umgebung für die Godot-.NET-Entwicklung vollständig vorbereitet. **Diese Analyse erklärt kein Spiel-Feature als fertig**; „Fertig“ setzt Implementierung, erfolgreichen Build und Tests voraus (`Roadmap.md`).

## 3. Verbindliche technische Entscheidungen

1. **Engine/Runtime:** Godot 4.8.stable.mono, C# auf `net10.0`, Rendering-Feature `Forward Plus`.
2. **Schichtung:** Reiner C#-Simulationskern ohne Godot-Abhängigkeit (`System.Numerics`), getrennt von der Godot-Präsentations-/Netzwerkschicht (Details: `Architecture.md`). Grund: Headless-Tests ohne Godot-Runtime und späterer Dedicated-Server-Betrieb.
3. **Persistenz:** SQLite über `Microsoft.Data.Sqlite 10.0.16` als autoritative Welt-Datenbank; JSON für versionierte Konfigurations- und Missionsdateien (Details: `DataModel.md`, `PersistenceConcept.md`).
4. **Multiplayer:** Godot `MultiplayerAPI` + `ENetMultiplayerPeer`, Player-Host als autoritativer Server, max. 10 Spieler inkl. Host (Details: `MultiplayerConcept.md`).
5. **Welt:** Persistent, gemeinsame Raumstation und gemeinsame Ressourcen, stabile Spieler-IDs (`Guid`), kein automatischer Host-Wechsel in frühen Phasen, kein verpflichtender Dedicated Server.

## 4. Randbedingungen und Risiken

- **API-Disziplin:** Vor jeder Verwendung einer Godot-API sind Name und Signatur gegen die installierte 4.8-Version zu prüfen; keine erfundenen APIs, keine ungetesteten Funktionen als „Fertig“ markieren.
- **NAT/Router:** ENet nutzt UDP; bei CGNAT/Double-NAT ist eine Portfreigabe nicht ausreichend (siehe `MultiplayerConcept.md`, optionale Relay-Erweiterung).
- **Autorität:** ENet-Verbindungen sind nicht per se vertrauenswürdig; jede Client-Nachricht wird auf dem Host validiert, Clients setzen keine verbindlichen Zustände.
- **SQLite-Schreibkonflikte:** Nur der Host schreibt; Schreibzugriffe serialisieren, Transaktionen und `operation_id`/Idempotenz-Schlüssel verhindern doppelte Buchungen (siehe `DataModel.md`).
- **Nachweisbarkeit:** „Fertig“ erfordert Implementierung, erfolgreichen Build und Tests (Unit-/Headless-Tests sowie Mehr-Client-Tests ab Phase 4).

## 5. Ergebnis

Die verifizierte Umgebung erfüllt alle Anforderungen des Master Prompts. Nächster Schritt ist Phase 1 der Roadmap (`Roadmap.md`): C#-Kompilierung/Headless-Lauf mit Godot 4.8 verifizieren, Hauptmenü-Szene und Szenenverwaltung anlegen, Scripts/-Namespace-Struktur aufbauen.
