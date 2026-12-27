# Multiplayer-Konzept – SPACE FRONTIER

Stand: 2026-12-27 | Status: **verbindliches Zielkonzept** (noch nicht implementiert)

## 1. Grundmodell

- **Player-Host über ENet:** Ein Spieler startet in seiner eigenen Spielanwendung einen Server über Godots `MultiplayerAPI` mit `ENetMultiplayerPeer`. Der Host ist gleichzeitig **autoritativer Server** und zählt als einer der maximal **10 Spieler** (1 Host + 9 Clients).
- **Einzelspieler:** Identischer Aufbau mit 0 Remoteclients; der lokale Host simuliert und speichert die Welt.
- **Kein verpflichtender Dedicated Server**; die Trennung von Simulationskern und Godot-Netzwerkschicht (`Architecture.md`) ermöglicht später einen Dedicated Server.

> API-Hinweis: Vor Implementierung werden die konkreten C#-Signaturen von `ENetMultiplayerPeer` (`create_server` / `create_client`), `MultiplayerAPI`, `Node.Rpc` / `[Rpc]` sowie ggf. `MultiplayerSpawner` / `MultiplayerSynchronizer` gegen die installierte Godot `4.8.stable.mono` geprüft. Es werden keine unverifizierten Godot-APIs angenommen.

## 2. Netzwerkkomponenten (Konzeptrollen, Master Prompt §3)

| Komponente | Aufgabe |
|---|---|
| `NetworkManager` | Aufbau/Abbau des ENet-Peers, Verbindungsstatus, Adress-/Portkonfiguration, Dispatch |
| `HostManager` | Host-Lebenszyklus, Fixed-Tick-Treiber, Autorität, Sitzungs-/Weltstart |
| `ClientManager` | Verbindung zum Host, Heartbeat, Verbindungsabbruch, Wiederverbindung |
| `LobbyManager` | Lobby mit max. 10 Plätzen, Spielerliste, Bereit-Status, Start der Sitzung |
| `SessionManager` | Sitzungsstart/-ende, Einfrieren der Welt bei Host-Ende, Sitzungsversion |
| `PlayerManager` | Stabile `player_id` (`Guid`), Spielernamen, Zuordnung Peer-ID ↔ Spieler |
| `ReplicationManager` | Snapshots, Deltas, Relevanzfilterung, Prediction-/Reconciliation-Daten |
| `NetworkObjectRegistry` | Stabile Netzwerk-IDs für Schiffe, Station, Module, NPCs, Projektile |
| `NetworkEventSystem` | Ereignis- und Anfrageverteilung (Input/Build/Join, Events, Acks) |
| `PersistenceManager` | Speichern/Laden der Welt ausschließlich auf dem Host |
| `PermissionManager` | Rollen-/Berechtigungsprüfung und Audit-Log (`Architecture.md`, `DataModel.md`) |

Die ersten neun Komponenten liegen in `Scripts/Networking/`, `PersistenceManager` in `Scripts/Persistence/`, `PermissionManager` in `Scripts/Permissions/`.

## 3. Verbindung, Lobby und Verbindungsstatus

**Unterstützte Abläufe (Ziel):**
- **Host erstellen:** Konfigurierbarer UDP-Port (`create_server`), Lobby öffnen, maximale Spielerzahl 10 inkl. Host.
- **Spiel beitreten:** IP/Hostname + Port + Spielername (`create_client`), Übermittlung der stabilen `player_id` in der `JoinRequest`.
- **Verbindungsstatus:** `Disconnected` → `Connecting` → `Connected` → `InLobby` → `Playing`; zusätzlich `Reconnecting` und `Error` (mit Fehlerursache für die UI).
- **Verbindungsabbruch / Spieler verlassen:** Freigabe des Lobby-Platzes, Entfernung des Spielerschiffs nach Host-Regeln, Persistenz des Weltzustands, Ereignis in `events`/`audit_log`.
- **Wiederverbindung:** Client meldet sich mit persistierter `player_id` (und künftig einem Sitzungs-Token); der Host ordnet den Spieler wieder zu, prüft die Sitzungsversion und sendet einen Voll-Snapshot zur Resynchronisation. Detaildesign und Tests stehen noch aus.
- **Host beendet Sitzung:** Alle Änderungen speichern, Clients trennen, Welt einfrieren (`§7`).

**Lobby:** Anzeige aller Teilnehmer (Name, Rolle, Stabil-ID, Bereit-Status), Start nur durch berechtigten Host, Kapazitätsprüfung gegen 10 Spieler auf dem Host.

## 4. Server Authority und Validierung

Der Host ist die **einzige** Instanz, die verbindliche Spielzustände festlegt. Clients senden ausschließlich Eingaben und Anforderungen; sie setzen keine eigenen Ressourcen-, Schadens-, Treffer- oder Produktionswerte.

| Nachricht | Host-Validierung (Ziel) |
|---|---|
| `InputCommand` | Sitzungs-/Spielerzuordnung, gültiger Tick-/Sequence-Bereich, Plausibilität/Clamp von Schub, Rotation, Boost, Feuerrate; keine Positions-/Schadenswerte vom Client |
| `BuildRequest` | Rolle/Berechtigung, Modultyp, freier Stationsslot, Ressourcenbestand, Energie, eindeutige `operation_id`/`idempotency_key`, Transaktion |
| Waffenaktion | Cooldown, Energie/Munition, Ziel-/Reichweitenplausibilität; Treffer und Schaden **nur** auf dem Host |
| Handel / Ressourcen | Bestand, Kapazität, Berechtigung, Preis, atomare Buchung über `operation_ledger` |
| Mission / Interaktion | Missionsstatus, Berechtigung, Zeitlimit, Koop-Bedingungen |

Ablehnungen erhalten einen Grundcode, lösen keine Zustandsänderung aus und werden im `audit_log` protokolliert.

## 5. Nachrichtentypen (eigene C#-Verträge)

Die folgenden Typen sind **projekt eigene Datenverträge** (keine Godot-APIs), übertragen über ENet als RPC-Argumente oder Pakete; konkrete Serialisierung und Transfer-Modi werden bei Implementierung festgelegt und getestet:

| Typ | Richtung | Inhalt (Ziel) |
|---|---|---|
| `JoinRequest` | Client → Host | `player_id` (Guid), `display_name`, `protocol_version`, `session_token?` |
| `JoinResponse` / `LobbyState` | Host → Client | Annahme/Ablehnung, Grundcode, Sitzungsversion, Spielerliste (max. 10), eigene Rolle |
| `InputCommand` | Client → Host | `player_id`, `tick`, `sequence`, quantisierte 6DOF-Achsen, Boost, Feuer, Zielwechsel |
| `BuildRequest` | Client → Host | `player_id`, `operation_id` (Guid), `idempotency_key`, `module_type`, `slot` |
| `CommandResult` / `Ack` | Host → Client | `operation_id`/`sequence`, `ack_tick`, `accepted`, `reason`, korrigierter Zustand |
| `Snapshot` | Host → Client | `tick`, `ack_sequence`, `baseline_tick`, `relevance_scope`, `is_full`, geänderte Entitäten (Schiffe, Station/Module, Ressourcen, Missionen, NPCs, Projektile/Explosionen, Ereignisse), `checksum` |
| `EventNotification` | Host → Client | Spielereignisse (Treffer, Explosion, Bau, Diplomatie, Missionsfortschritt) |

**Transport-Ziel:** `reliable` für Join, Build/Handel, Kontroll- und Voll-Snapshots; `unreliable_ordered` für hochfrequente `InputCommand`s. Godot `MultiplayerSynchronizer`/`MultiplayerSpawner` können ergänzt werden, ersetzen aber nicht die hostseitige Validierung und Relevanz-/Delta-Logik.

## 6. Tick-Rate und Synchronisierung

- **Simulations-/Netzwerktick:** Zielwert 30 Hz fix auf dem Host (zu messen; bei Bedarf anpassen). Snapshot-Versand mit adaptiver Rate (Vorschlag 10–20 Hz, abhängig von Relevanz und Bandbreite).
- **Client Prediction:** Eigenes Schiff wird lokal aus `InputCommand`s sofort voraussimuliert (demselben reinen C#-Flugmodell wie der Host).
- **Server Reconciliation:** Bei `CommandResult`/`Snapshot` mit `ack_tick` vergleicht der Client den autoritativen Zustand, übernimmt ihn und simuliert nicht bestätigte Eingaben erneut; Abweichungen werden begrenzt geglättet.
- **Interpolation / Extrapolation:** Andere Schiffe, NPCs und Projektile werden über gepufferte Snapshots interpoliert (Puffer typisch 1–2 Ticks); Extrapolation nur kurz und mit anschließender Korrektur.
- **Relevanzfilterung & Delta-Kompression:** Station, Ressourcen und Missionen an alle; bewegliche Objekte nach Sektor/Reichweite pro Client. Delta-Snapshots übertragen nur geänderte Felder relativ zu `baseline_tick`, ergänzt durch periodische Voll-Snapshots und Prüfsumme. Mindestens ein `Heartbeat`/Timeout-Mechanismus erkennt stille Verbindungsabbrüche.

## 7. NAT, Portfreigaben und optionale Relay-Erweiterung

- **UDP-Portfreigabe (primär):** Der Host konfiguriert einen festen UDP-Port, leitet ihn im Router auf seinen Rechner weiter und lässt ihn in der Windows-Firewall zu. Clients verbinden sich über die öffentliche IP (oder DynDNS) des Hosts. Genauer Port ist konfigurierbar; ein Vorschlagswert wird erst bei Implementierung festgelegt und dokumentiert.
- **IPv4/IPv6:** Beide Adressfamilien sind zu prüfen; bei Dual-Stack ist die tatsächlich erreichbare Adresse anzuzeigen.
- **UPnP (optional, diskutiert):** Kann als Komfortfunktion die Portfreigabe automatisieren, ist aber routerabhängig, nicht garantiert funktionsfähig und aus Sicherheitsgründen nur explizit/opt-in einzusetzen. UPnP ist **keine** Voraussetzung.
- **Grenzen / Relay:** Bei CGNAT oder Double-NAT ist eine Portfreigabe nicht möglich. Eine **optionale Relay-Erweiterung** (späterer, separater Relay-Dienst, den Host und Clients verbinden) ist als Erweiterung denkbar, gehört aber nicht zum verpflichtenden Player-Host-Betrieb und ersetzt keinen autoritativen Host.

## 8. Offline-Host-Verhalten

Beendet der Host die Sitzung:
1. Alle Änderungen werden transaktional gespeichert, Snapshot/Backup geschrieben.
2. Clients werden getrennt, die Sitzung geschlossen.
3. **Die Welt wird eingefroren:** keine Ressourcenproduktion, keine Forschung, keine NPC-Simulation, keine Missionstitmer.
4. Beim nächsten Start lädt der Host den gespeicherten Zustand (`PersistenceConcept.md`).
5. Ein optionaler Offline-Fortschritt kann später anhand gespeicherter Zeitpunkte berechnet werden; er ist **nicht** Teil der ersten Implementierung.

## 9. Späterer Dedicated Server / Host-Wechsel

- Die Architektur wird so aufgebaut, dass Weltzustand (`world_id`) und Spieleridentitäten (`player_id` = Guid) **unabhängig von einer Client-/Peer-ID** gespeichert werden und der Weltzustand vollständig serialisierbar ist (`DataModel.md`).
- Ein neuer Host kann somit einen gespeicherten Spielstand übernehmen; **zunächst wird kein automatischer Host-Migrationsmechanismus implementiert** (Master Prompt §4).
- Ein späterer Dedicated Server nutzt denselben reinen C#-Simulationskern und dasselbe SQLite-Schema; der Player-Host bleibt der Standardbetrieb.

## 10. Prüfziele (vor „Fertig“)

- 1 Host + 9 verbundene Clients (10 gesamt) mit stabiler Lobby und Kapazitätsgrenze.
- Host lehnt manipulierte Input-, Schadens-, Ressourcen- und Bauanfragen ab und protokolliert sie.
- Prediction/Reconciliation divergiert nicht über mehrere Minuten; Relevanzfilterung begrenzt Snapshot-Größe.
- Verbindungsabbruch, Wiederverbindung mit gleicher `player_id`, Host-Ende mit eingefrorener Welt.
- Last-/Langzeittest mit zehn simulierten Clients sowie Latenz und Paketverlust.
