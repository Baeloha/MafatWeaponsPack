# Lion L1

A flyable single-seat strike fighter based on the IAI Lavi, for Nuclear Option 0.35 with BepInEx 5. It comes with the Mafat Planes & Weapons Pack, in its own `Lion L1` folder.
A fan-made mod with no connection to IAI or to Shockfront Studios. The model, paints and pictures are our own. No game files are included.

It is new: an earlier build has flown well in the game. The split middle screen (0.1.2), the rearranged lines under the glass sight (0.1.3) and the easier takeoff (0.1.4) have not been tried there yet. Please report anything odd as an issue.

Find it in the aircraft list and the encyclopedia: rank 3, $75m, five paints. It starts from land airbases, not from carriers.

**Don't want the plane?** Delete the `Lion L1` folder. The rest of the pack works without it. In multiplayer everyone must then do the same. Missions saved with the Lion need it to load.

**Had a separate `LionL1.dll` before?** Delete it. If both are there, BepInEx loads only one of them.

## Weapons, 11 places
| Place | Game | Mafat | Aryx |
|---|---|---|---|
| Centerline | drop tank, AGM-99, GPO-500, GBM-500LR, GPO-2P Auger | Popeye, Derby-LR | |
| Front Left, Front Right | AGM-48 x2, Eyeball Mk.II x2, AGM-68, AGR-24 Kingpin x4, PAB-125, PAB-250, PAB-250LR | Caracal (left) | AGR-37 Jester, AGM-27 |
| Rear body (2) | PAB-125, PAB-250, PAB-250LR, GPO-500 | | |
| Inner wing (2) | AAM-36, AAM-29 x2, AGM-68 x2, AGR-24 Kingpin x12, ARAD-116, AGM-99, AShM-300, CBO-400, PAB-250 x3, GBM-500LR, GPO-2P Auger | Popeye, Derby-LR | AGR-37 Jester x2, AGM-27 x2, AGM-76 Atlatl, AGM-111 Nemesis, MRM-S4 Broadsword |
| Outer wing (2) | AAM-36, AAM-29, AGM-48 x2, AGM-68, Eyeball Mk.II x2, AGR-24 Kingpin x4, AGR-18 rockets, ARAD-116, PAB-250, PAB-250LR | LM-50, Firefly | AGR-37 Jester, AGM-27, MRM-S4 Broadsword |
| Wing tips (2) | MMR-S3, AAM-29 | | |

The pack's MPB-1000 and MPB-1000G go where the GPO-2P Auger fits: the centerline and the inner wing. The Aryx column appears only with Aryx's Weapons Pack installed.

## Keys
Change them in `BepInEx/config/com.baeloha.lionl1.cfg`. Joystick buttons work too.

| Key | Does |
|---|---|
| Page Up | Left screen: weapons, or systems |
| Insert | Middle screen: the whole target camera with its data below, or a close-up of the camera alone |
| Page Down | Right screen: map with threats, or threats only |
| Delete | Drops the fuel tank |
| End | Opens the brake parachute on the runway; again to let it go |
| Home | Cockpit voice on or off |

The Cub C7 uses the same keys. Only the jet you sit in reacts.
The parachute also opens by itself when you brake after touchdown with the throttle closed (can be turned off).
The radar jammer (ECM) is the Revoker's own, used the same way. Its charge is on the left screen.

## Takeoff
Use full throttle. Above 85% throttle the jet gets some extra push while its wheels are on the runway, and it fades within 3 seconds of leaving the ground. Simulated, it needs about 595 m to reach 15 m height without weapons, and 1,320 m with 5 tons of them.
Pull gently from about 80 m/s (290 km/h). If you pull hard, the two fins under the tail can touch the runway.

## Numbers
Empty 7,031 kg, at most 19,277 kg. Simulated: 1,370 km/h at sea level, 1,930 km/h high up, 9 g when light and about 7 g with a full load.
RCS 0.15. Radar 50 km. One 30 mm gun with 150 rounds. Drop tank 900 kg.

## Not there yet
Its own engine sound (it uses the Revoker's), a refuelling probe, mouse clicks in the cockpit.
