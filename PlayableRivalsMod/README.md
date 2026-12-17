# Playable Rivals v0.1.20

English | [简体中文](README.zh-CN.md)

Four playable replacement characters for Annihilated. Author: Brick. Requires Windows x64 and **Steam Build 27471082**. Uses **MelonLoader 0.7.3**. Mod-added in-game text is currently in Chinese.

## One-click online installation

1. Close the game and extract this entire ZIP to a folder.
2. Double-click `Install.cmd` (or `一键安装.cmd`). The installer detects the Steam game folder. You can also drag the folder containing `Annihilated.exe` onto the CMD file, or select it when prompted.
3. Wait for installation to finish, then launch the game normally. The first launch generates interop assemblies; wait until the title screen appears.

The first installation needs internet access. Missing MelonLoader 0.7.3, portable .NET 6.0.36, Cpp2IL and Unity dependencies are downloaded from upstream sources and hash-checked. The installer checks game fingerprints and refuses incompatible builds or conflicting loader versions.

Upgrades back up replaced mod DLLs under `UserData/AnnihilatedModsInstaller/backups/` in the game folder, preserving other mods and saves. All required character artwork is embedded in the mod DLL.

## Characters and saves

Start a new save to choose a replacement companion during the prologue: Hero → Outcast, Warrior → Villainess, Mage → Dropout, Priest → Held. Back up existing saves outside of combat. vanilla saves without the mod's character marker are not converted automatically.

Held controls the soldier with the hairstyle opposite to the protagonist and fights alone. This version grants **one base action per round**, retaining native bonus actions and the free form switch. Eating is available from round one with no cooldown. Split is also initially available, then unavailable for the rest of that round and the next round. Multiple non-acting, uncontrollable split bodies may coexist.

Directly killing your own split body grants strength for the current battle. Predation form takes 50% more direct enemy damage after defenses and grants an extra 10% maximum-HP heal when consuming a split body. Both forms require an enemy to be broken before normal weapon theft. This release keeps existing healing, stats and cooldown values; only Held's fixed second base action was removed in v0.1.19.

Long- and short-haired artwork, normal and predation forms, and standing/downed pixel sprites are included. Some expression and story Mini assets still use the existing fallbacks.

[Download v0.1.20](https://github.com/BrickAZ/Annihilated-Mods/releases/download/v1.0.7/Annihilated-PlayableRivals-Build27471082-Online.zip) · [中文说明](README.zh-CN.md)

Version 0.1.20 updates combat commands, life steal and the final battle for Steam Build 27471082. Tested character selection, combat effects, Held's Split and consumption, and the phase transitions of the Slime and Priest bosses. Full playthroughs of every route remain unverified.

To uninstall, back up your character saves, close the game and move `AnnihilatedPlayableRivals.dll` out of `Mods`.
