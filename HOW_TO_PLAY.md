# Slum Shooter

A developer wants the slum for luxury towers and has hired a gang to clear it. You are the
**Aamchi Mumbaikar**, you grew up here. Take back all six zones.

**New player?** Click **TUTORIAL** on the title screen. It walks you through every button step by step
(it also runs automatically the first time you press PLAY). ENTER skips a step, F1 skips it all.

## Play without Unity
Double-click `Builds\Windows\SlumShooter.exe`.

## Play inside Unity
1. Open **Unity Hub** → **Projects** → **SlumShooter**.
2. In the **Project** window open `Assets/Scenes/SlumWorld`.
3. Press **Play**, then click **PLAY** on the title screen.

## Controls (PC)
| Action | Key |
|---|---|
| Move / sprint / jump | W A S D / Shift / Space |
| Look, shoot, aim | Mouse, left click, right click (hold) |
| Reload / switch gun | R / 1–6, Q or mouse wheel |
| Cricket bat / iron rod (melee, silent) | F or middle mouse |
| Throw a Molotov (pool of fire) | G |
| Throw a smoke grenade (blocks the gang's view) | T |
| Get in / out of an auto-rickshaw | E (then W/S drive, A/D steer) |
| Pause | Esc or P |
| Graphics level (Auto / Low / Medium / High) | F2 |
| Frame rate (locked & smooth / uncapped) | F3 |
| Window / fullscreen | Alt+Enter |

On a phone: drag the left side to move, drag the right side to look, and use the FIRE / AIM / JUMP /
RELOAD / SWAP / USE buttons, plus BAT, FIRE (Molotov) and SMOKE. II pauses.

## Weapons
You start with a pistol. The others are in weapon crates (one per zone, glowing cyan ring) or dropped by gang members.
| Key | Weapon | Notes |
|---|---|---|
| 1 | Pistol | accurate, 12 rounds |
| 2 | SMG | very fast, weak, 32 rounds |
| 3 | Rifle | the all-rounder, 30 rounds |
| 4 | Shotgun | 9 pellets, deadly up close |
| 5 | Sniper | one-shot kills, scope zoom when aiming |
| 6 | LMG | 100-round belt, heavy recoil |
| F | Cricket bat → iron rod | melee; the iron rod (hits harder) lies somewhere in the Workshop Lanes |
| G | Molotov | start with 2, carry up to 4; ammo boxes refill |
| T | Smoke grenade | start with 2, carry up to 4; gang members can't see through the smoke |

## The gang
Every member wears red (bandana, cap, armband or headwrap) so you can tell them from civilians.
| Type | Looks like | Behaviour |
|---|---|---|
| Thug | white vest, checked lungi, red bandana | average, pistol |
| Runner / **The Fighter** | T-shirt and cap, or (The Fighter) black vest, long hair, red bandana | fast, flanks you, SMG |
| Gunman | black tee, cargo pants, chest rig | keeps distance, strafes, rifle |
| Bruiser | big, leather jacket | charges straight at you, tough, shotgun |
| **The Shadow** (marksman) | black hoodie, hood up, face mask, on high ground | sniper; a red laser shows where they aim: move! Smoke blinds them. |
| **The Don** (boss) | floral shirt, beard, gold chain, LMG | waits at the Tower Site, very tough |

## The six zones
| Zone | Where | What's special |
|---|---|---|
| Main Road | centre, north–south | autos, stalls, crowds, the loader |
| Potters' Quarter | north-west | kilns whose smoke hides you, stacks of pots |
| Recycling Yards | north-east | sack mountains, plastic-bale walls, scrap heaps |
| Workshop Lanes | south-west | a maze of narrow alleys, cloth hung overhead |
| Railway Edge | south-east | homes against the tracks; a train passes every 45 s (it sounds its horn first) |
| Tower Site | north, behind a gate | opens after the other five are liberated; the Enforcer waits there |

A zone is liberated when every gang member in it is down. Liberate all six to win.
Gang members sometimes drop ammo or first aid. Your health slowly comes back if you avoid fire for 6 seconds.
The two cross lanes (one north, one south of the middle) lead from the Main Road to the side zones.

## Menu: SlumShooter (inside Unity)
- **Rebuild World (quick, no light bake)**: regenerates the whole level from code in about a minute (hand edits are lost).
- **Rebuild World + Bake Lighting**: same, then bakes the lighting on the GPU (about 3 more minutes). Use this before a release build.
- **Apply Player Settings**: game name, landscape on phones, Android 64-bit settings.
- **Build Windows game**: makes `Builds/Windows/SlumShooter.exe`.
- **Build Android APK**: makes `Builds/Android/SlumShooter.apk`.

## Smooth play
- **Plug the laptop in.** On battery, Windows slows the graphics card down a lot, and the game gets choppy.
- The frame rate is **locked** to an even value for your screen (60 on a 60 Hz or 120 Hz screen, 72 on 144 Hz),
  so every frame takes the same time. F3 switches to uncapped if you prefer.
- Graphics are on **Auto**: if the game can't hold the locked frame rate it lowers the quality by itself. F2 sets it by hand.

## Install on an Android phone
1. On the phone: Settings → About phone → tap **Build number** 7 times, then turn on **USB debugging**.
2. Copy `Builds/Android/SlumShooter.apk` to the phone and open it (allow "install unknown apps"),
   or in Unity use **File → Build Profiles → Android → Build And Run** with the phone plugged in.

## Where things are
- `Assets/SlumShooter/Scripts`: game code (player, camera, guns, enemies, civilians, vehicles, train, zones, menus, HUD)
- `Assets/SlumShooter/Editor/WorldBuilder*.cs`: builds the level
- `Assets/SlumShooter/Editor/BuildTools.cs`: player settings and builds

## How the graphics work (all generated by code)
- **Procedural modelling**: shacks, roofs, autos, train, guns, pots and people are built from code (`ProcMesh.cs`).
- **Procedural textures**: brick, plaster, tin, tarp, dirt, road, fabrics, faces and signs are painted by code (`ProcTex.cs`), saved in `Assets/SlumShooter/Generated`.
- **Baked lighting** (sun bounce, kiln glow), light probes for moving characters, a reflection probe.
- **Exponential fog**, **bloom**, **motion blur**, **colour grading** (ACES, warm split-toning, vignette, film grain) in `Generated/PostFX.asset`.
- **Emissive materials**: fairy lights, shop tube lights, lit signs, kiln fires, headlights, tower warning lights.
- **Planar reflections** in puddles and gutters (`PlanarReflection.cs` + `Shaders/PlanarWater.shader`).
- **GPU instancing**: thousands of stones, litter, bricks, weeds, bulbs, pots and sleepers (`InstancedProps.cs`).
- **Scanned textures and sky**: real-world plaster, brick, tin, road and dirt scans plus a sunset sky from Poly Haven (CC0), in `Assets/SlumShooter/Scanned`.
- On phones, motion blur, film grain and reflection resolution are reduced automatically (`GraphicsQuality.cs`).

## Real 3D characters and animations (optional, Mixamo)
1. Sign in at mixamo.com (free Adobe account).
2. **Characters**: pick 6–8 casual-looking characters, download each as **FBX for Unity**, **T-pose**,
   into `Assets/SlumShooter/Mixamo/Characters`. Put "female" in the file name of female characters.
3. **Animations**: with any character selected, download each as **FBX for Unity**, **Without Skin**,
   tick **In Place**, into `Assets/SlumShooter/Mixamo/Animations`, keeping these names:
   Idle, Walking, Running, Jump, Rifle Aiming Idle, Rifle Walk, Rifle Run, Strafe Left, Strafe Right,
   Firing Rifle, Reloading, Pistol Idle, Pistol Walk, Pistol Run, Hit Reaction, Dying.
4. Rebuild the world (menu below). The characters and animations are set up automatically;
   without them the game uses its own code-built people.

## Self-test (for development)
`SlumShooter.exe -autotest -shots <folder>` visits every zone, saves screenshots and logs the frame rate,
the worst frame time and the number of hitches each second.
