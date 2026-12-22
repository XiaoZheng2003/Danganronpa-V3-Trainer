**English** · [简体中文](../zh-CN/build.md) · [繁體中文](../zh-TW/build.md) · [日本語](../ja/build.md)

# V3 Studio 1.6.0 · Build & test

[Project](../../README.md) · [Documentation](../README.md) · [User guide](guide.md)

V3 Studio is a 64-bit WPF application for Windows. The app, resources and tests are in one repository. No external NuGet packages are required. For normal use, see the [illustrated user guide](guide.md).

## Build on Windows

Install a .NET SDK that supports SDK-style projects and the **.NET Framework 4.8 Developer Pack**. The release was built with SDK **9.0.316**. Run the following commands in PowerShell from the [repository root](../../).

```powershell
chcp 65001
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
dotnet build .\V3Studio.csproj -c Release -o .\build
```

The output is `build\V3Studio.exe`. The SDK-generated configuration contains no user preferences. A normal launch looks for local Steam saves without connecting to the game, changing player data or using the network.

## Reproduce the portable executable

Start with the [v1.6.0](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/tree/v1.6.0) source and the SDK versions above. The release build disables source-control queries so that the SDK does not embed checkout-specific revision data.

```powershell
dotnet build .\V3Studio.csproj -c Release -p:EnableSourceControlManagerQueries=false -o .\build
Get-FileHash -LiteralPath .\build\V3Studio.exe -Algorithm SHA256
```

Compare the result with the SHA-256 of the published `V3Studio-1.6.exe`.

`d52a93119118ee7fbb2f2d2e31ac2f0d619af37f07924ef190365a1c59ffa07a`

The [release](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0) includes [SHA256SUMS.txt](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt) for both the ZIP and the standalone executable.

## Tests

> [!TIP]
> Use a short working directory such as `C:\src\v3`. The test suite nests backups under `work`. If a backup raises `DirectoryNotFoundException` even though its parent exists, rerun from a shorter path.

### Console tests

```powershell
dotnet build .\Tests\Tests.csproj -c Release
& .\Tests\bin\Release\net48\V3Studio.Tests.exe
```

With no arguments the suite creates synthetic files under `work`. Keep the game closed to exercise file replacement and recovery. With the game running, it checks that writes are blocked.

You may also pass a test copy of a `.dat` file or a folder of samples for additional checks of growth, skills, stock and party composition. These checks require valid graduates and free slots. Keep tests and sample copies outside Steam Cloud.

### Interface tests

```powershell
dotnet build .\Tests\Tests.csproj -c Release -p:GuiChecks=true -o .\ui-test
& .\ui-test\V3Studio.UiChecks.exe
```

The UI suite generates a sample save and runs a child process that simulates a board, dungeon party, inventory and independent rendering and logic clocks. It checks drafts, language switching, previews, applying and reverting edits, speed changes, stopping and disconnecting. Screenshots go to `work/ui-<id>`. No personal save or running game is required.

### Optional read-only checks in the game

Run the command for the menu you have open.

| Flag | When to use it |
| --- | --- |
| `--read-live` | Stay at the board dice menu, dungeon base, handbook or draw selector. At the machine it reports available G, wallet, display, level, rates and prices. In Story you may append the matching save path to compare editable fields. Unsaved progress can differ. |
| `--read-clock` | Sample the frame counter without enabling acceleration. |
| `--read-story` | Open the handbook in Story or Salmon Mode to read the active record. |

```powershell
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-live
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-clock
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-story
```

## Project layout

| Source | Responsibility |
| --- | --- |
| [Model/GameData.cs](../../Model/GameData.cs) · [Model/Changes.cs](../../Model/Changes.cs) | Validate the save and roster, compute stats, stage edits on a copy and track field differences, undo and redo. |
| [Model/Inventory.cs](../../Model/Inventory.cs) · [Model/Options.cs](../../Model/Options.cs) | Inventory ownership, recipes, party replacement and hand validation. |
| [Storage/SaveFiles.cs](../../Storage/SaveFiles.cs) | Discover saves, verify originals, back up, replace and restore files. |
| [Live/GameLink.cs](../../Live/GameLink.cs) · [Live/ActiveBoard.cs](../../Live/ActiveBoard.cs) · [Live/ActiveDungeon.cs](../../Live/ActiveDungeon.cs) | Check the supported build and current mode, distinguish live and saved data, recheck targets before committing and verify changes. |
| [Live/GameClock.cs](../../Live/GameClock.cs) · [SpeedPage.cs](../../SpeedPage.cs) · [Monitor.cs](../../Monitor.cs) | Frame timing, shortcuts, visible refresh every 1.5 seconds and stale-draft handling. |
| [Live/ActiveGacha.cs](../../Live/ActiveGacha.cs) · [Live/DrawResults.cs](../../Live/DrawResults.cs) · [Model/DrawHistory.cs](../../Model/DrawHistory.cs) · [Model/DrawOdds.cs](../../Model/DrawOdds.cs) | Identify the machine and verified purchases, track results and preserve rates at purchase time. |
| [DrawMonitor.cs](../../DrawMonitor.cs) · [Storage/DrawLog.cs](../../Storage/DrawLog.cs) · [DrawPage.cs](../../DrawPage.cs) | Coordinate windows, store local draws, filter and export CSV. |
| [Model/Story.cs](../../Model/Story.cs) · [Model/StoryChanges.cs](../../Model/StoryChanges.cs) · [Live/ActiveStory.cs](../../Live/ActiveStory.cs) · [StoryPage.cs](../../StoryPage.cs) | Story resources, trials, bonds, presents and affection. |
| [Model/Locale.cs](../../Model/Locale.cs) · [Model/Text.tsv](../../Model/Text.tsv) · [Model/Names.tsv](../../Model/Names.tsv) · [Model/Catalog.tsv](../../Model/Catalog.tsv) · [Model/Story.tsv](../../Model/Story.tsv) | Embedded resources. Text columns are Simplified Chinese, Traditional Chinese, English and Japanese. Names use an ID followed by three translations. In localized strings `\s` preserves a space. |
| [Shell.xaml](../../Shell.xaml) · [Tests](../../Tests) | Window layout and separate test targets. The release excludes the test entry points and simulated data. |

## Compatibility and history

The supported Steam executable is `Dangan3Win.exe`, build `2186010`. Its SHA-256 is `503073A67A2CC0056B7D11D400FB9736C65EEC46EC6877478E6FF1CCB6526438`. This identifies the game executable. Use the separate Studio hash above to check your build.

Studio treats a live board, a saved run, graduates and deployed members as separate records. The editor preserves unknown fields. A refresh may locate a new session, but a pending edit or revert remains tied to its original session and matching values.

| Version | Changes relevant to testing |
| --- | --- |
| 1.6 | Balance checks across three G values. Draw history verifies payment and results and preserves machine level and rates. Story, Salmon Mode and four interface languages. |
| 1.5 | The five-card hand supports additions, duplicate cards and repairs. Tests cover all 240 replacements between different card types. |
| 1.4 | Active speed can resume after a verified edit or revert. Tests include cancellation, manual stops, interrupted writes and two windows. |
| 1.3 | The dungeon follows the deployed party. Stale drafts stay with the previous session when the game reloads or the party changes. |
| 1.2 | The board follows the current student and calendar. Month edits preserve board position. Added measured game speed and an optional shortcut. |

The [original engineering notes in Chinese](../zh-CN/build.md#适配记录) retain the detailed layout and regression history.

## Verification limits and references

Steam verification was read-only. It covered board and party data, Story, Salmon Mode, frame measurements, machine prices and odds, and a retained 10-pull. Writing, reverting, draw accounting, multiple windows and speed recovery were tested in isolated processes. Real-game effects may depend on the scene, drivers and system load.

Format and save location references include [V3SaveManager](https://github.com/IndacoSub/V3SaveManager) · [Danganronpa-Tools](https://github.com/yukinogatari/Danganronpa-Tools/tree/master/drv3) · [danganronpa-v3-tools](https://github.com/wdominik/danganronpa-v3-tools) · [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Danganronpa_V3:_Killing_Harmony).

Additional compatibility samples came from [Savegame.pro](https://savegame.pro/pc-danganronpa-v3-killing-harmony-savegame/) · [3DM](https://dl.3dmgame.com/patch/116090.html). The repository does not distribute those samples or third-party programs.
