# SAH-24 Wild Vepr

A heavy assault helicopter for the Boscali Defense Force in **Nuclear Option**: a century-old gunship airframe rebuilt with a faceted skin, covered landing gear and modern sights. Its looks nod to the Mi-24 "Super Hind" upgrades.

![SAH-24 Wild Vepr](media/hero.png)

**Pre-release.** Made for game version 0.35. Multiplayer is **experimental**; expect that everyone on the server needs the mod.

## What you get

- Rank 2, price 34M, crew of two
- Its own flight model: faster in a straight line than the Chicane, heavier in every turn, and its wings carry part of the weight at speed
- Ducted tail fan, covered landing gear, and damage and break-up in the style of the game
- Own cockpit with start-up screens, weapon page, damage page and a small cooling fan for each of the crew
- Four choices in the nose: 30 mm cannon, 40 mm cannon, 20 mm twin cannon, 75 kW laser. Each cannon can carry a mixed belt, only high explosive, only armour piercing, both kinds to switch between, or a light load
- Ten weapon slots: nose, cabin, inner, middle and outer pylons, wingtip rails
- AT-60 Klyk, its own anti-tank missile in six-tube launchers; the rear caps blow out at launch
- Seven things to put in the cabin: soldiers, a drum of AGM-48 missiles, a drum of 16 IRM-S1 missiles, a 105 mm recoilless side gun with laser guided shells, a jammer room, a magazine with more rounds for the nose gun, or an extra fuel tank. With the laser fitted, its capacitors fill the cabin
- Takes helicopter weapons of other installed weapon packs on its pylons
- Fourteen skins: seven for Boscali, seven for Primeva

![Skins](media/skins.jpg)

![Six more skins](media/skins_new.jpg)

![From behind](media/rear.jpg)

![105 mm side gun](media/sidegun.jpg)

**More weapons:** [Kuznia Arsenal](https://github.com/HoneyCEP/kuznia-arsenal) is a separate, optional weapon pack made to match, with a belt-fed rotary gun just for the Wild Vepr.

## Install

**You need:** Nuclear Option 0.35, BepInEx 5 and [Blueprinter](https://github.com/nikkorap/NOBlueprinter-Releases) 2.2.1 or newer.

1. Close the game.
2. Download `SAH24_Wild_Vepr.zip` from Releases.
3. Unpack it into `BepInEx/plugins/SAH24_Wild_Vepr/`. Keep the `.nobp` and the `.dll` together.
4. Updating? Delete the old `.nobp` first, so only one version is there.

## Make your own camo

Download `SAH24_Wild_Vepr_skin_kit.zip` from Releases. It has the plain sheet, a layer with panel lines and shade, a map of the sheet, the eight skins as examples and a short guide.

## Known limits

- Multiplayer is experimental.
- Not made for ships: it takes off from airfields and pads on land.
- Saved loadouts from private test builds may show an empty slot.

Found a problem? Open an issue and add your `BepInEx/LogOutput.log`.

## How it was made

- **AI-assisted.** The model, textures, code and builds were made with substantial help from an AI agent (Claude), directed and flight-tested by HoneySelect.
- The airframe, the nose guns, the Klyk and all textures in the mod were made for it.
- Seats, soldiers, sounds, effects and other stock parts are the game's own. They are linked through Blueprinter and are not included as files. Some settings and prefabs are edited copies of the game's, made with Blueprinter.
- `WildVeprRules.dll` is a small helper. Its full source is in [`src`](src).

## Credits

- HoneySelect: idea, design direction, testing
- nikkorap: [Blueprinter](https://github.com/nikkorap/NOBlueprinter-Releases)
- Shockfront Studios: Nuclear Option

A fan project, not affiliated with Shockfront Studios. Terms of use: [LICENSE.md](LICENSE.md).
