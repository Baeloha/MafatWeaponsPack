# Mafat Weapons Pack

New drones and munitions for [Nuclear Option](https://store.steampowered.com/app/2168680/Nuclear_Option/) 0.35 (BepInEx 5).

![LM-50 Hornet in flight](renders/3_flying.png)

> A fan-made mod. The name is a nod only: it has no connection to any real organization, including the Israeli defence R&D directorate, or to Shockfront Studios.

## What it adds

**RQ-4D Hammerhead: recon drone (C-75)**
Release it at a selected ground unit or at a map point. It circles there at a 500 m radius and shares the enemies it sees with your team: ground units within 1,250 m of it, and aircraft and missiles on its radar. It evades missiles and flies home when fuel is low.

**LM-50 Hornet: loitering munition (Chicane, Ibis, Tarantula, A-19 Brawler, CI-22 Cricket)**
Fly up to 15 km to a map point, circle for up to 5 minutes, and dive on an enemy vehicle, air defence unit or helicopter. Two per pod, up to four in the air per player. With no target it dives on the point when the time runs out. Also fits the AH-31 Kukri and RAH-72 Knockout if those mods are installed.

![LM-50 Hornet, folded and open](renders/5_folded_and_open.png)

**Target selection for armed Q-4D drones**
The Q-4D (A2A) and (A2G) now attack the target you choose:

- Select an enemy or neutral unit and release: the drone attacks only that unit until it is destroyed. Several selected: one drone each.
- No unit selected, but a map point set: it attacks enemies within 5 km of the point, or circles there until one appears.
- Neither: a normal Q-4D that picks its own targets.
- If the drone can't hurt the selected unit, the launch is blocked and a message says why.

This also works for the Q-4D Strike, Fighter and EWAR from Aryx's Weapons Pack, if you have it. That mod is optional.

## Controls

With the full map open, point at a spot and press **J** to set the target point. Press J on the point again to clear it. The key can be changed in `BepInEx/config/com.baeloha.mafatweaponspack.cfg`.

## Install

With [NOMM](https://github.com/Combat787/NuclearOptionModManager), or by hand: put `MafatWeaponsPack.dll` in `Nuclear Option\BepInEx\plugins\MafatWeaponsPack\`.

## Multiplayer

- **The host and every player need the same version.** Players without it can get errors when its weapons are used. The host sees a message when a player doesn't have it.
- The host runs the drones and munitions. On a host without the pack, don't load its weapons. The mod warns you.
- Map markers for the drones and munitions are sent to their own team only.

## Build

Needs the .NET SDK and your own copy of the game with BepInEx 5. No game files are included here.

```bash
GAME_DIR="/path/to/Nuclear Option" ./build.sh
```

## Credits and licence

- Code, LM-50 model and icons: Baeloha, [MIT licence](LICENSE). Made with substantial AI assistance (Claude).
- The weapons reuse the game's own objects while it runs. No game assets are included in this repository or in the DLL.
- Aryx's Weapons Pack is by Aryx. Nothing from it is included.
