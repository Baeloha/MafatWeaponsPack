# Mafat Weapons Pack

New drones and munitions for [Nuclear Option](https://store.steampowered.com/app/2168680/Nuclear_Option/) 0.35 (BepInEx 5).

![LM-50 Hornet in flight](docs/photos/LM-50.jpg)

**[Download the mod](https://github.com/Baeloha/MafatWeaponsPack/releases/latest)** · **[Read the brochure (PDF, 12 pages, covers version 0.6.0)](docs/Mafat-Weapons-Pack-brochure.pdf)**

> A fan-made mod. The name is a nod only: it has no connection to any real organization, including the Israeli defence R&D directorate, or to Shockfront Studios.

## How to use it: the J key

Most weapons in the pack fly to a **target point** that you set on the map:

1. Open the full map.
2. Point at a spot with the mouse and press **J**.
3. Close the map. The flight display shows where the point is and how far.
4. Select the weapon, fly within range and fire.

Press **J** on the point again to clear it. There is one point, shared by all weapons that use one.

| Weapon | Aim with | Range or height |
|---|---|---|
| LM-50 Hornet | Map point (**J**) | Within 15 km |
| Firefly | Selected unit, or map point (**J**) | Within 10 km |
| RQ-4D Hammerhead | Selected ground unit, ship or building, or map point (**J**) | Flies there by itself |
| Armed Q-4D | Selected unit, or map point (**J**), or neither | Flies there by itself |
| Chandelier | Nothing: fly toward the area and release | 300 to 3,000 m above the ground |
| Popeye-HE, Popeye-BB | Selected ground unit, ship or building | 7.5 to 45 km at sea level, up to 90 km from 10,000 m |
| MPB-1000 | Selected ground unit, ship or building | Dropped from above, like the PAB-250 |
| MPB-1000G | Selected ground unit, ship or building | 18 km from 1,000 m, 34 km from 3,000 m, 42 km from 5,000 m, 50 km from 10,000 m |
| Derby-LR | Selected aircraft, like the Scimitar | Up to 120 km |
| Dragon | Up to 6 selected ground units, ships or buildings | 10 to 62 km from 1,000 m, up to 175 km from 10,000 m |

A selected unit that the weapon can use comes before the map point. The LM-50 always uses the point.

With a Caracal targeting pod on board, **J** also works in flight with the map closed: it selects the closest known enemy that the selected weapon can hurt. Press it again for the next one.

You can change both keys: `MapPointKey` and `PodTargetKey` in `BepInEx/config/com.baeloha.mafatweaponspack.cfg`.

## What it adds

**RQ-4D Hammerhead: recon drone (C-75)**
Release it at a selected ground unit or at a map point. It circles there at a 500 m radius and shares the enemies it sees with your team: ground units within 1,250 m of it, and aircraft and missiles on its radar. It evades missiles and flies home when fuel is low.

![Drawing of the RQ-4D](docs/photos/RQ-4D.jpg)

**LM-50 Hornet: loitering munition (Chicane, Ibis, Tarantula, A-19 Brawler, CI-22 Cricket)**
Fly up to 15 km to a map point, circle for up to 5 minutes, and dive on an enemy vehicle, air defence unit, gun or missile emplacement, or helicopter. Two per pod, up to four in the air per player. With no target it dives on the point when the time runs out. Also fits the AH-31 Kukri and RAH-72 Knockout if those mods are installed.

![LM-50 Hornet, open and folded](docs/photos/LM-50-folded-and-open.jpg)

**Firefly: illumination missile (same aircraft as the LM-50)**
Flies to a selected unit or a map point within 10 km and opens 900 m above it. The flare burns for 3 minutes under a parachute, lights the ground and shows your team every enemy vehicle, building and ship within 1.5 km, even behind hills. Enemy aircraft are shown only when they are below the flare. It does no damage and can't be shot down. Everyone sees the light and its ring on the map, also the enemy.

![Firefly, closed and open](docs/photos/Firefly.jpg)
![Two Fireflies on their rack](docs/photos/Firefly-rack.jpg)
![A Firefly flare at night](docs/photos/Firefly-at-night.jpg)

**Chandelier: illumination bomb (fighters, trainers, bombers, EW-25 Medusa)**
Opens one second after release and leaves three Firefly flares in a line ahead of you, 1 km apart. Together they light and reveal about 5 x 3 km for 3 minutes. The flares light at the height of the drop: 300 to 800 m is brightest, 3,000 m is nearly dark at first. Also fits mod aircraft that carry similar bombs.

![Chandelier, closed](docs/photos/Chandelier.jpg)
![Chandelier, opening](docs/photos/Chandelier-opening.jpg)
![Three Chandelier flares at night](docs/photos/Chandelier-at-night.jpg)

The night pictures are artist's views: the light in the game may look different. If the ground stays dark, check that the game's Max Lights graphics setting isn't None.

**Popeye-HE and Popeye-BB: heavy air-to-ground missiles (Revoker, Vortex, Ifrit, A-19 Brawler)**
One under each wing. Select a ground unit, ship or building and fire: the missile cruises high and ends in a steep dive. HE has the big blast, BB is the bunker buster. The range is 45 km at sea level and grows with your height, to 90 km from 10,000 m. The minimum is 7.5 km. If contact is lost, it flies to the last known position.

**MPB-1000 and MPB-1000G: 1-ton general purpose bombs (wherever the game's GPO-2P Auger fits)**
Optically guided, with four times the blast of the PAB-250. The G has a wing kit that opens after release and glides up to 50 km; the 3D flight display shows its range like the PAB-250LR's. Both follow slow vehicles like the game's own bombs and fly to the last known position if contact is lost. The Darkreach carries 24, the Alkyon 8. About 1 in 4 computer aircraft that can carry them do.

**Derby-LR: long-range air-to-air missile (Revoker, Vortex, Ifrit, Alkyon)**
Up to 120 km, with its own radar and a second boost for the end of the flight. One under each wing of the fighters, two in each bay of the Alkyon. Fired at an aircraft your team has lost, it flies to the last known place and searches there.

**Dragon: pallet of six cruise missiles (C-75, and the MC-260 if that mod is installed)**
Select up to 6 ground units, ships or buildings and drop the pallet from the cargo bay, at least 1,000 m above the ground. It hangs under a parachute while the missiles leave one after another, open their wings, start their engines, fly high and dive. Each selected target gets one missile; with fewer than 6 targets, some share. The C-75 carries 3 pallets and the MC-260 carries 2, one per press. If contact is lost, a missile flies to the last known position.

**Cub C7: a flyable fighter, based on the IAI Kfir C.7**
A single-seat delta jet with its own model, a working cockpit, drop tanks and a brake parachute. It carries the pack's Popeye, Derby-LR, Caracal, LM-50, Firefly and Chandelier. It is a separate plugin in the `Cub C7` folder inside the pack: delete that folder if you don't want the plane. Keys, weapons and numbers: [CubC7/README.md](CubC7/README.md).

**Lion L1: a flyable strike fighter, based on the IAI Lavi**
A single-seat jet with 11 weapon places, a 50 km radar, one 30 mm gun, a built-in jammer, a drop tank and a brake parachute. It carries the same Mafat weapons as the Cub. It is a separate plugin in the `Lion L1` folder: delete that folder if you don't want the plane. Keys, weapons and numbers: [LionL1/README.md](LionL1/README.md).

**Caracal: targeting pod (A-19 Brawler, Vagrant, CI-22 Cricket, Revoker, Vortex, Ifrit)**
Shows your team ground units and ships within 20 km and aircraft within 75 km, all around, where it has a clear line of sight. Its laser marks up to 6 targets within 15 km. It hangs under the body, or under the left wing of the three fighters.

**Mod aircraft**
The Popeyes, Derby-LR and Caracal also go on aircraft from other mods that have a suitable pylon.

**Target selection for armed Q-4D drones**
The Q-4D (A2A) and (A2G) now attack the target you choose:

- Select an enemy or neutral unit and release: the drone attacks only that unit until it is destroyed. Several selected: one drone each.
- No unit selected, but a map point set: it attacks enemies within 5 km of the point, or circles there until one appears.
- Neither: a normal Q-4D that picks its own targets.
- If the drone can't hurt the selected unit, the launch is blocked and a message says why.

This also works for the Q-4D Strike, Fighter and EWAR from Aryx's Weapons Pack, if you have it. That mod is optional.

![Drawing of an armed Q-4D](docs/photos/Armed-Q-4D.jpg)

## Install

Close the game, download `MafatWeaponsPack.zip` from the [latest release](https://github.com/Baeloha/MafatWeaponsPack/releases/latest) and copy the `Mafat Pack` folder from it into `Nuclear Option\BepInEx\plugins\`. It should look like this:

```
BepInEx\plugins\Mafat Pack\
    MafatWeaponsPack.dll
    Cub C7\
        CubC7.dll
        README.md
    Lion L1\
        LionL1.dll
        README.md
```

Delete older copies from `plugins`: the `MafatWeaponsPack` folder of earlier versions, and any separate `CubC7.dll` or `LionL1.dll`.

The [NOMM](https://github.com/Combat787/NuclearOptionModManager) mod manager still has version 0.15.2, without the two planes. The two versions don't work together in multiplayer.

## Multiplayer

- **The host and every player need the same version, and the same planes: all with the Cub C7 or all without it, and the same for the Lion L1.** Players without them can get errors when their weapons are used. The host sees a message when a player doesn't have the pack.
- The host runs the drones and munitions. On a host without the pack, don't load its weapons. The mod warns you.
- Map markers for the drones and munitions are sent to their own team only. Burning flares are shown to everyone.

## Build

Needs the .NET SDK and your own copy of the game with BepInEx 5. No game files are included here. The source of the Lion L1 is not in this repository yet, so a build of your own has everything except that plane.

```bash
GAME_DIR="/path/to/Nuclear Option" ./build.sh
```

## Credits and licence

- Code, LM-50, Firefly, Chandelier, Popeye, Derby-LR, Caracal, Dragon, MPB-1000, Cub C7 and Lion L1 models, drawings and icons: Baeloha, [MIT licence](LICENSE). Made with substantial AI assistance (Claude).
- The weapons reuse the game's own objects while it runs. No game assets are included in this repository or in the DLLs.
- Aryx's Weapons Pack is by Aryx. Nothing from it is included.
