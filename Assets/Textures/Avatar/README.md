# Spieler-Avatar-Texturen

Die vier Vorlagen in `Refs/` wurden vom Nutzer bereitgestellt und dienen als **Visions-/Texturvorlagen**
für den 1,80 m Avatar (nicht automatisch im Export enthalten, nur Referenz):

| Datei | Ansicht |
|---|---|
| `Refs/avatar_front.jpg` | Front |
| `Refs/avatar_back.jpg` | Rücken |
| `Refs/avatar_side_left.jpg` | Seite links |
| `Refs/avatar_side_right.jpg` | Seite rechts / 3/4 |

Daraus abgeleitete, im Spiel verwendete Texturen:
- `suit_basecolor.png` — elfenbeinfarbener Raumanzug mit Nähten & Taschen (aus der Farbpalette der Vorlagen)
- `suit_normal.png`, `suit_roughness.png` — CC0 1.0 Kohlefaser-Mikrodetail (3d.freegameui.net)
- `face.png` — Helmsicht/Gesicht (Ausschnitt aus `avatar_front.jpg`)
- `backpack.png` — Rückenpack-Detail (Ausschnitt aus `avatar_back.jpg`)

Zuordnung in `Scripts/Gameplay/PlayerAvatar.cs`: Anzug/Helm → `suit_*`, Visier → `face.png`,
Rucksack → `backpack.png`, Handschuhe & Stiefel → dunkles Anthrazit.
