# HQ-Orthografie-Referenzebenen

Die drei PNGs sind **originale Kalibrierungsrisse** des gemeinsamen HQ (1 Pixel-Koordinate = exakte Meter-Proportion).
Sie werden von `Scripts/Stations/StationHeadquarters.cs` automatisch geladen und sind standardmäßig **aus**.

| Datei | Ansicht | Ebene | Größe (m) | Bildgröße |
|---|---|---|---|---|
| `profile.png` | Seitenansicht / Profile View | vertikal, parallel zur Z-Achse, X = +920 m | 8.064,5 × 1.600 | 2520 × 500 |
| `plan.png` | Draufsicht / Plan View | horizontal, Y = +1050 m | 1.600 × 8.064,5 | 500 × 2520 |
| `front.png` | Frontalansicht / Front View | XY am Andockpunkt, Z = +120 m | 1.600 × 1.600 | 1024 × 1024 |

## Verwendung im Spiel / Editor
- **F6** schaltet die Referenzebenen im Spiel ein/aus (`StationView.ShowReferencePlanes`).
- **F4** wechselt zwischen HQ-Front-, Profil- und Draufsicht (`CameraMode.HqFront/HqProfile/HqPlan`).
- Editor-Vorschau: `Scenes/Stations/HQPreview.tscn` (enthält `StationHQ` mit `[Tool]`-Skript und drei Kameras).

## Externe Blueprints einsetzen
Hochauflösende kostenlose Mehrseiten-Risse findest du in der Babylon-5-Rubrik auf **The-Blueprints.com**
sowie Querschnitts-/Seitenansichten bei **The Lurker's Guide to Babylon 5**.
Diese sind **nicht** im Repository enthalten (Urheberrecht). Kopiere eigene, legal bezogene
Orthografie-Bilder unter denselben Dateinamen in diesen Ordner; die Ebenen passen sich automatisch
an die exakten Maße an:

- Gesamtlänge: **8.064,5 m** (5 Meilen), entlang **-Z** ab Andockspitze `Z = 0`
- Hauptzylinder: **840 m** Durchmesser (Radius 420 m), 55 % der Länge = **4.435,475 m**
- Kühlfinnen: 4 Flügel, **380 m** über den Rumpf hinaus → **1.600 m** Gesamtdurchmesser
- Sektionen: vorn 20 % (**1.612,90 m**) · Zylinder 55 % (**4.435,475 m**) · Heck 25 % (**2.016,125 m**)
- Der rotierende Hauptzylinder (`RotatingMainCylinder`) dreht sich unabhängig um die Längsachse Z;
  Andock-Sphäre und Reaktor-Träger stehen still.

Neue Kalibrierungs-PNGs kannst du jederzeit mit `python Tools/generate_station_refs.py` neu erzeugen.
