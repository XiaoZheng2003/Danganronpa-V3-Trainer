<p align="center">
  <strong>English</strong> &nbsp;·&nbsp; <a href="docs/zh-CN/README.md">简体中文</a> &nbsp;·&nbsp; <a href="docs/zh-TW/README.md">繁體中文</a> &nbsp;·&nbsp; <a href="docs/ja/README.md">日本語</a>
</p>

<p align="center">
  <img src="docs/assets/v3-studio.png" alt="V3 Studio" width="72" height="72">
</p>

<h1 align="center">V3 Studio</h1>
<p align="center">An unofficial save editor and live trainer for <strong>Danganronpa V3: Killing Harmony</strong> on Steam.</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0"><img src="docs/assets/release.svg" alt="release v1.6.0" height="20"></a>
  <img src="docs/assets/platform.svg" alt="platform Windows x64" height="20">
  <img src="docs/assets/runtime.svg" alt="runtime .NET Framework 4.8" height="20">
  <a href="LICENSE"><img src="docs/assets/license.svg" alt="license MIT" height="20"></a>
</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/Danganronpa-V3-Trainer-v1.6.0-win-x64.zip"><strong>Download Windows ZIP</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/V3Studio-1.6.exe">Standalone EXE</a> &nbsp;·&nbsp;
  <a href="docs/en/guide.md">Guide &amp; screenshots</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0">Release notes</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt">SHA-256</a>
</p>

**New in 1.6** · Edit Story and Salmon Mode, sync your G balance at the draw machine and see the machine level and odds for each recorded batch.

## Features

| In V3 Studio | What you can do |
| --- | --- |
| [Current board](docs/en/guide.md#current-board) | Adjust the current student’s level, eight stats, skills, fragments and month in the Talent Development Plan. Add or replace cards in a five-card hand. |
| [Graduates and cards](docs/en/guide.md#graduates-and-cards) | Compare up to three graduation records per character. Upgrade a group at once or unlock any of the 159 character cards. |
| [Despair Dungeon](docs/en/guide.md#despair-dungeon) | Follow the active party as members change. Check gear bonuses, restore Influence and Focus, or adjust G. Edit the saved lineup offline. |
| [Materials and equipment](docs/en/guide.md#materials-and-equipment) | Find where 200 materials drop and browse recipes for 200 pieces of equipment. Add stock and change gear offline. |
| [Draw history](docs/en/guide.md#draw-history) | Compare N/S/U odds with draws recorded after you connect. See what you spent and what each duplicate yielded, then export a filtered CSV. |
| [Story and Class Trials](docs/en/guide.md#story-and-class-trials) | Edit currencies, XP, difficulty and bonds. Manage 48 trial skills and 116 presents. |
| [Salmon Mode](docs/en/guide.md#salmon-mode) | Adjust affection for 15 partners and restock date items. Story flags and endings stay unchanged. |
| [Game speed](docs/en/guide.md#game-speed) | Choose one of six speeds from 1.25× to 4×. Check the measured rate and enable **Alt + F8** to toggle between your chosen speed and 1×. |

## Quick start

V3 Studio requires **Windows x64** and **.NET Framework 4.8**. Extract the ZIP and run `V3Studio-1.6.exe`. The app starts offline. Change the language in the lower-left corner.

- **Edit a save** — Close the game and let Steam Cloud finish syncing. Check the slot and date. Use **Export copy** to save your edits to a separate file. Studio [backs up the original](docs/en/guide.md#backups-and-recovery) before replacing it.
- **Edit while playing** — Load your save and stay at the dice menu, dungeon base, draw selector or handbook. Select **Connect**, check the target, then choose **Review & apply**. Reopen the menu to verify the result. Save to a separate slot in-game to keep your changes.

> [!IMPORTANT]
> Live editing and speed control are experimental and require Steam build `2186010`. We verified game data in read-only mode and [tested writes and speed changes separately](docs/en/guide.md#test-coverage) in a simulated session. Avoid edits during combat, transitions and saving.

## Common questions

<details>
<summary>Why do my party member’s stats differ from their graduate record?</summary>

A deployed member can have injuries and gear bonuses. In **Despair Dungeon**, look for **Active party** and compare the green totals with the game. If the old party still appears after a swap, wait for the menu to settle and press **F5**. [Check the active party](docs/en/guide.md#despair-dungeon)

</details>

<details>
<summary>Why does a card still have its old effect?</summary>

Close the in-game card list and refresh at the dice menu. If **Actual effect** appears in red, choose **Match face**, review the changes and apply them. [Repair a hand](docs/en/guide.md#add-or-repair-a-card)

</details>

<details>
<summary>Why can’t I spend the G shown in my wallet?</summary>

At the single or 10-pull selector, open **Draw history** and compare **Available**, **Wallet** and **Display**. Select **Use wallet** to synchronize them, then review and apply. Wait for **Recording** before drawing. [Check all three balances](docs/en/guide.md#fix-a-balance-mismatch)

</details>

<details>
<summary>Will speed resume after an edit?</summary>

By default, Studio pauses acceleration while writing and resumes the previous rate after verification. Clear the option in the confirmation dialog to stay at 1× for that edit. [Speed settings](docs/en/guide.md#resume-after-applying-edits)

</details>

## Resources

[Illustrated guide](docs/en/guide.md) · [Shortcuts](docs/en/guide.md#shortcuts) · [Troubleshooting](docs/en/guide.md#troubleshooting) · [Build and test](docs/en/build.md) · [All languages](docs/README.md) · [Report an issue](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/issues)

V3 Studio is licensed under [MIT](LICENSE). It includes no game files or player saves.
