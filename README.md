UnhobbleX (unofficial build)

Many PhysX games from about 2010 run their CPU physics effects on one core. Examples are debris, fluids and cloth. In heavy scenes, that core limits the whole game. UnhobbleX spreads the same physics work across the other cores, with the same effects.

This repository is a fork of [villevu/UnhobbleX](https://github.com/villevu/UnhobbleX). The UnhobbleX authors did not build this fork and do not support it. The fork adds a command line, a Chocolatey package and a Scoop package. Report problems with this fork in its [Issues](https://github.com/kalishxern/UnhobbleX/issues).

This fork uses release 0.0.2 of the author.

Video by the author, "Fixing the single core problem in PhysX": https://www.youtube.com/watch?v=Ij-DpQiO3Fw

NEW IN 0.0.2

1. Alice: Madness Returns (Steam) and the full Cryostasis (GOG) are new games.
2. UnhobbleX now knows the newer PhysX that the GOG version of Metro 2033 installs.
3. UnhobbleX+ raises the 30 FPS limit of Alice to 144. It also lifts limits in Mirror's Edge and Borderlands 2.
4. Each game can have its own frame rate limit.
5. Physics is faster in Mirror's Edge, Alice, Cryostasis and the large debris piles of Arkham Asylum.
6. It fixes a crash when fluids empty in Alice, Arkham City and Borderlands 2.
7. It fixes the missing overlay in Metro: Last Light on some PCs.
8. You can pick a game by its EXE.
9. A unified physics core for particle effects is new and experimental.

KNOWN ISSUES OF 0.0.2

1. Mirror's Edge can freeze after Alt+Tab from full screen, also without UnhobbleX.
2. The test scenes of Mirror's Edge can open full screen.
3. The Venice test scene of Metro: Last Light can crash while it closes.
4. The end of the second Scarecrow nightmare in Arkham Asylum is still slow.
5. Cryostasis (GOG) can crash at the first bonfire. See [issue 62](https://github.com/villevu/UnhobbleX/issues/62).
6. UnhobbleX can refuse the GOG version of Mirror's Edge. See [issue 48](https://github.com/villevu/UnhobbleX/issues/48).

INSTALL WITH CHOCOLATEY

The package is [unhobblex-unofficial](https://community.chocolatey.org/packages/unhobblex-unofficial) on [Chocolatey](https://chocolatey.org). A moderator must approve a version before this command finds it.

```
choco install unhobblex-unofficial
```

The package installs in `%ProgramFiles%\UnhobbleX` and adds a Start menu shortcut. It changes no game. To set up each supported game during the install, add the package parameter `/SetupAll`.

```
choco install unhobblex-unofficial --params "'/SetupAll'"
```

INSTALL WITH SCOOP

The bucket is [kalishxern/scoop-bucket](https://github.com/kalishxern/scoop-bucket). The [Scoop](https://scoop.sh) install step sets up each supported game. Scoop runs without administrator rights, so setup of a game in a protected folder can fail.

```
scoop bucket add kalishxern https://github.com/kalishxern/scoop-bucket
scoop install kalishxern/unhobblex-unofficial
```

INSTALL FROM THE ZIP

1. Download the ZIP from the [releases of this fork](https://github.com/kalishxern/UnhobbleX/releases).
2. Extract it and run `UnhobbleX.exe`.
3. Keep the `UnhobbleX-files` folder next to it.

That folder holds the PhysX loader, the test scenes and the minigame. You do not need source code, a compiler or Python. The build of the author is on the [releases page of the author](https://github.com/villevu/UnhobbleX/releases/latest).

This fork releases no setup program. [DEVELOPMENT.md](DEVELOPMENT.md) shows how to build one.

REQUIREMENTS

UnhobbleX needs Windows 10 or 11, .NET Framework 4.x and Windows PowerShell. The author tested UnhobbleX on Windows 10 and 11. The tests of this fork ran on Linux under Wine. Nobody tested a game setup of this fork on Windows.

FIRST SETUP

1. On an NVIDIA card, set the PhysX processor to CPU in NVIDIA Control Panel. UnhobbleX cannot speed up GPU PhysX.
2. Close your games. Open UnhobbleX and go to Games / install.
3. Check the list of games. UnhobbleX finds Steam installs. It should also find GOG and Epic installs, but nobody tested that on real installs.
4. For other games, use Browse for Game Folder or Browse for Game EXE.
5. Pick the setup action for each game, or set up all games at once. Read the changes and confirm.
6. Make sure that PhysX effects are on in the game. Then start the game.

Setup backs up the original loader. It adds a private PhysX runtime where the game needs one. It turns on PhysX effects if it finds the game settings. The panel connects by itself. "Ready to play" means that the files are in place. "Working" means that it found parallel physics.

A new game install has no settings yet. Start the game once, close it, then press Rescan Games. If the panel cannot read the effects setting, check it in the game:

1. Borderlands 2: PhysX Effects on Medium or High.
2. Metro games: Advanced PhysX on.
3. Mafia II: APEX PhysX on Medium or High.
4. Batman: Arkham games: PhysX on Normal or High.
5. Alice: PhysX on High, in the video options.
6. Cryostasis (GOG): PhysX effects on, with shader model 4.

For Cryostasis, the panel can raise the shader model. It warns you first, because old saves can then fail to load.

Borderlands 2 locks its PhysX option when PhysX runs on the CPU. The panel should set the option during setup, or with Turn effects on, while the game is closed. By hand, set `PhysXLevel=2` (High, or 1 for Medium) in `Documents\My Games\Borderlands 2\WillowGame\Config\WillowEngine.ini`. On an NVIDIA card, you can also set PhysX to the GPU. Then change the option in the game and set PhysX back.

COMMAND LINE

1. `UnhobbleX.exe --setup-all` sets up every supported game that it finds, with the steps of the Games page and no window.
2. `--remove-all` puts the original files back in every game.
3. `--list` shows each game and its state.

Run `UnhobbleX.exe` as administrator if a game folder needs that. The command line does not unpack the PhysX installer of a game, and it does not raise a shader model. The panel does both when you set up the game there. With PhysX on an NVIDIA GPU, `--setup-all` and `--list` also show a notice.

In a command prompt, use `start /wait` to wait for the result. These are the exit codes:

```
0  done
1  a game failed
2  the command did not start
3  --setup-all found no supported game
```

The log is `UnhobbleX-data\setup.log`. It lists the searched places and the folder of each game.

Setup finds the games of the Windows account that runs it. It searches the same places as the panel, and the first two folder levels of each local drive (for example `H:\Mafia II`). It saves the folder of each game that it finds, so the panel shows that game too. If it finds no game, add the game in the panel.

Without administrator rights, the panel saves your settings in `%LOCALAPPDATA%\UnhobbleX`. If Windows asks for the password of another account, use the panel instead.

SUPPORTED GAMES

UnhobbleX patches only the PhysX builds that it knows, and it does not touch other builds. Editions and patches can ship different PhysX files, so check the Games tab for your install. The Games tab and `physx_loader.log` give the reason for an unsupported build.

1. Alice: Madness Returns (Steam). Particles and fluids.
2. Borderlands 2 (Steam). Mostly done. Cloth still needs some work.
3. Metro 2033, original, Steam or GOG. Works. Redux is not supported yet. The author has not tested the GOG version.
4. Metro: Last Light, original. Works. Redux is not supported yet.
5. Batman: Arkham Asylum GOTY (Steam). Particles, fluids and cloth. Some frame spikes remain.
6. Batman: Arkham City GOTY (Steam). Particles, fluids and cloth. Some frame spikes remain.
7. Mafia II Classic and Public Demo (Steam). Particles and cloth.
8. Mirror's Edge (Steam). Very fast now.
9. Cryostasis, full game (GOG) and Tech Demo. Particles and fluids. Start the full game from UnhobbleX.

Metro 2033, Mafia II, Arkham Asylum and the Cryostasis Tech Demo use the PhysX of the system. Where the game ships a PhysX installer, setup unpacks a private copy from it. Thus each PC runs the same build. UnhobbleX reads that installer and runs nothing from it. It installs nothing for the whole system. The full Cryostasis needs the PhysX System Software of NVIDIA.

The UnhobbleX mode (internal name Exact) tries to give the same physics results as the original. In a real game, a higher frame rate changes the time steps. Thus effects can look different from run to run.

In Arkham Asylum, UnhobbleX also wakes cloth that the game leaves frozen in the air on CPU PhysX. This looks like a bug in the original. An empty `par_noclothwake.txt` file next to the loader turns that off. Threaded cloth can still differ from the original. An empty `par_noclothsplit.txt` file gives a careful comparison. Restart the game after you add either file.

SCREENSHOTS

Live monitor. Switch modes during play. It shows the frame rate, the CPU load and the physics step time.

<p align="center"><img src="assets/readme/live-monitor.png" width="825" alt="Screenshot of the live monitor, connected to Metro: Last Light."></p>

Games / install. It lists each game that UnhobbleX found, with its state.

<p align="center"><img src="assets/readme/games.png" width="825" alt="Screenshot of the Games page with eight games."></p>

Test scenes. Repeatable runs that restore your saves and settings at the end.

<p align="center"><img src="assets/readme/test-scenes.png" width="825" alt="Screenshot of the test scenes for Borderlands 2."></p>

Minigame. A physics arena that compares one thread with many threads.

<p align="center"><img src="assets/readme/minigame.png" width="825" alt="Screenshot of the minigame and its demo menu."></p>

MODES

1. Original PhysX. The stock PhysX on one thread, with no change.
2. UnhobbleX. PhysX on more CPU threads. It aims to match the original physics.
3. UnhobbleX+. Experimental, and different in each game.
4. UnhobbleX Max. For Borderlands 2 and Mirror's Edge. Mainly for tests.

UnhobbleX+ can have cheaper fluids, better particles and cloth, and higher frame rate limits. UnhobbleX Max adds effects, flight and noclip. In Borderlands 2, it also gives unlimited ammo and grenades. Use it only in single player.

For faster smoke and fog in both Arkham games, turn on "Experimental: unified physics core" under Extra settings. Then pick UnhobbleX+ before a level loads. It can look a little different.

KEYS

1. F5 and F6: previous and next mode.
2. F8: show or hide the overlay.
3. F7: change between the simple and the full overlay.

To change the keys, open Live monitor, then Extra settings, then Keyboard shortcuts. Click a key and press the new one (Esc cancels). You can turn actions on or off, or reset them. Optional keys include Off / Exact (try Ctrl+Alt+P) and overlay position (Ctrl+Alt+M).

For flight in UnhobbleX Max, hold Space for one second to start and climb. Press C to go down, Shift to boost, Ctrl to land and WASD to move. Flight has its own switch and keys. It works only in Max, with the game in focus.

UnhobbleX saves the shortcuts for each Windows user. They reach a running game in about half a second, even with the panel closed. This needs a current loader (update it on Games / install, then restart the game). Enable panel shortcuts turns the global keys of the panel on or off.

An empty `par_nokeys.txt` file next to the loader turns off the keys in the game. The game also sees the keys. For example, F5 is Quick Save in Metro 2033.

FRAME RATE AND THREADS

Set a frame rate limit for each game in Live monitor. It applies to UnhobbleX+ and Max, unless you tick "Also apply to Original and UnhobbleX". VSync and some limits of a game can still apply.

The default is 12 physics threads on a CPU with 8 cores and 16 threads, and 8 on other CPUs. The Metro games, Mirror's Edge and Cryostasis start at 12 on each CPU that has that many threads. This is a good start, but not always the fastest setting. UnhobbleX keeps your own choice. The limit is 32 threads, or the thread count of your CPU if that is lower.

Windows decides where the threads run. UnhobbleX has no special code for hybrid cores, X3D cache, NUMA or large workstations. It runs on Intel and AMD x86 CPUs, also with 32 bit games on 64 bit Windows.

MEASURE

Live monitor shows frame times and physics load. Compare Original PhysX and UnhobbleX in the same heavy scene with the same settings. Frame rates change a lot between fights, so repeat the scene a few times. Files, scripts and logs use the internal mode names `off`, `exact`, `enhanced` and `promax`.

QUESTIONS

Do games look different? Not in UnhobbleX mode, which aims to match the original. Effects can still differ a little, because a higher frame rate changes the time steps. UnhobbleX+ and UnhobbleX Max can look different.

What changes on the PC? Setup backs up the original loader and puts its own loader in the game folder. It adds a private PhysX copy where needed. Nothing installs for the whole system. Remove UnhobbleX puts the original loader back. Settings and benchmark runs stay in `UnhobbleX-data` next to `UnhobbleX.exe`.

Do I need an NVIDIA card? No. UnhobbleX speeds up PhysX on the CPU, so it works with Intel, AMD and NVIDIA systems.

Is it safe to use online? These are old games. As far as the author knows, none of them uses competitive anticheat. UnhobbleX Max gives unlimited ammo and flight, so do not use it in coop with other people.

Why does Windows warn about the download? The builds are not signed. Download only from the releases page, or use a package. Each package checks the SHA-256 of the ZIP. For a ZIP download, check the files against `SHA256SUMS.txt`. If they match and Windows shows "Windows protected your PC", click More info, then Run anyway.

EXTRAS

Alice: her hair and dress shake a little above 30 FPS. The community [MadnessPatch](https://github.com/Wemino/MadnessPatch/releases/latest) by Wemino fixes that. The panel links to it and does not download it.

Borderlands 2: after setup, pick UnhobbleX+ or UnhobbleX Max in Live monitor while you are in a level. If an old version installed a mode 3 effects mod, Update removes it. The shared BL2 mod SDK and your other mods stay.

Mirror's Edge: setup also installs its experimental effects bridge and glass package for the known executable. If Steam keeps the original loader in `Binaries\PhysXLocal`, leave it there. Setup adds its own loader next to `MirrorsEdge.exe`.

Cryostasis: the Details of the full game can switch it to windowed mode, or give it 4 GB of memory. The 4 GB option changes the game EXE and keeps a copy of the old one.

Minigame: the fifth tab is a small first person physics playground. The author first built it in the Blender Game Engine, for a demo in the first video about PhysX: https://www.youtube.com/watch?v=WtfTqV2ZPO0

The new version uses the open source Jolt Physics library and the water and cloth code of this project. Thus it does not need PhysX. Play it in the tab or in its own window (F11 changes full screen). It comes in the `UnhobbleX-files` folder.

Test scenes and benchmarks: these are repeatable test runs, and you do not need them to play. Some are experimental or need a save. Mirror's Edge needs one normal start first. They swap game files and settings for the run and restore them at the end. Let a run finish before you start another. Video capture needs ffmpeg.

UPDATE AND REMOVE

To update with Chocolatey, run `choco upgrade unhobblex-unofficial`. To update with Scoop, run `scoop update`, then `scoop update unhobblex-unofficial`.

To update a ZIP install, close your games and extract the new ZIP over your UnhobbleX folder. Then run `UnhobbleX.exe` and click Update all on the Games page. Your `UnhobbleX-data` folder stays. If you used the setup program, run the newer setup program.

To remove UnhobbleX from one game, close it, open Details and choose Remove UnhobbleX. This restores the original loader, or removes the added one. It also removes the private PhysX copies and bridges. If the panel changed the window mode or the EXE of Cryostasis, those go back too. Shared SDKs and other mods stay. PhysX effects stay on, and the old settings files stay as `.unhobblex.bak`.

To remove a package, run `choco uninstall unhobblex-unofficial` or `scoop uninstall unhobblex-unofficial`. Both restore the original files in each game first, so close your games before. Both keep the `UnhobbleX-data` folder.

To remove a ZIP install, press Remove all on the Games page, then delete the folder. The ZIP keeps nothing in AppData or the registry, unless you extract it under Program Files. Game folders keep `PhysXLoader.dll.orig` and the `.unhobblex.bak` copies. You can set PhysX back in NVIDIA Control Panel.

To remove after the setup program, open Apps and Features, choose UnhobbleX and click Uninstall. It restores the files in every game first. It asks before it deletes `UnhobbleX-data`, and it keeps `%LOCALAPPDATA%\UnhobbleX`. If you added a game folder in the panel, remove UnhobbleX from that game first. The setup program writes one uninstall entry in the registry, and nothing else of UnhobbleX writes there.

Steam Verify can put the original loader back. Run setup again after it. If setup reports a failure, check the row of that game. Then retry, update or remove.

TROUBLESHOOTING

1. Windows blocks a write to the game folder. Close the game, accept the restart as administrator, and retry.
2. The panel says "NVIDIA GPU PhysX". Set the PhysX processor to CPU in NVIDIA Control Panel and restart the game.
3. No speed change. Turn on PhysX effects, set PhysX to CPU on NVIDIA, and go to a scene with effects. Check the row of the game and the loader log.
4. Missing `PhysXLoader.dll` or unsupported build. Verify the game files and press Rescan Games. Do not copy PhysX files from another game.
5. An effect waits or stops. Update the setup of the game and restart it. Use mode 2 until then.
6. Setup failed or stopped. The backups stay. Read the error, then retry or remove. If Steam Verify repairs game files, run setup again.
7. Windows warns about an unsigned download. Check the files with `Get-FileHash -Algorithm SHA256` against `SHA256SUMS.txt`. Do not turn off Windows protection.

To report a problem, open an issue in [this fork](https://github.com/kalishxern/UnhobbleX/issues). Include the version, game and edition, mode, error or row text, effects settings and steps. `physx_loader.log` is next to the installed loader. Logs and screenshots can hold local paths or player names, so read them before you share them. Do not upload saves or game files.

BUILD FROM SOURCE

[DEVELOPMENT.md](DEVELOPMENT.md) covers builds, tests and releases. The author describes how to send changes in [CONTRIBUTING.md](https://github.com/villevu/UnhobbleX/blob/main/CONTRIBUTING.md).

LICENSE

The code of the project uses the MIT license: [LICENSE](LICENSE). The third party notices are in [one file](loader/par_overlay_font.LICENSE.txt), which the package ships as `THIRD_PARTY_NOTICES.txt`. They cover the Bitstream and DejaVu license of the overlay font, the Stanford Bunny credit and the MIT license of Jolt Physics.

UnhobbleX is not affiliated with NVIDIA or any game publisher. It patches your own installed PhysX in memory. It includes no NVIDIA SDK and no game files.

Generated with [Claude Code](https://claude.com/claude-code) using Claude Sonnet 5.6. Writing style: ASD-STE100 2025.
