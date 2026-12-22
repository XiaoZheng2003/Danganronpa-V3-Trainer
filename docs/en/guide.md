**English** · [简体中文](../zh-CN/guide.md) · [繁體中文](../zh-TW/guide.md) · [日本語](../ja/guide.md)

# V3 Studio 1.6.0 · User guide

[Project](../../README.md) · [Documentation](../README.md) · [Build & test](build.md)

V3 Studio runs on 64-bit Windows with .NET Framework 4.8. It opens in offline mode and looks for Steam saves. Starting the app does not change your save, connect to the game or enable speed control.

| Section | Jump to |
| --- | --- |
| Start | [Getting started](#getting-started) · [Backups and recovery](#backups-and-recovery) · [Game speed](#game-speed) |
| Development | [Current board](#current-board) · [Graduates and cards](#graduates-and-cards) |
| Dungeon | [Despair Dungeon](#despair-dungeon) · [Materials and equipment](#materials-and-equipment) · [Draw history](#draw-history) |
| Other modes | [Story and Class Trials](#story-and-class-trials) · [Salmon Mode](#salmon-mode) |
| Reference | [Troubleshooting](#troubleshooting) · [Shortcuts](#shortcuts) · [Test coverage](#test-coverage) |

> The screenshots use sample data from a simulated session. Select any image to open it at full size.

## Getting started

1. [Download v1.6.0](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0), extract the ZIP and run `V3Studio-1.6.exe`. The bundled HTML manual is in Simplified Chinese. If upgrading, finish your drafts, restore normal speed and close older Studio windows first. Drafts do not transfer.
2. Choose a language in the lower-left corner. The first launch follows the Windows display language. Switching checks and stages valid inputs, preserves undo history and updates item names and CSV headings. Save titles, chapter names, paths and the game language stay unchanged. Studio remembers your choice in `%LOCALAPPDATA%\V3Studio\language.txt`.
3. For an **offline edit**, exit the game, wait for Steam Cloud, verify the account, slot and date, and choose **Export copy**. See [Backups and recovery](#backups-and-recovery) before replacing a slot.
4. For a **live edit**, load a save and stay at a stable menu. Click **Connect**. Check the character, party or balance before editing. Connecting only reads the current state.

<p align="center">
  <a href="images/connection.png"><img src="images/connection.png" width="640" alt="Live connection after loading a save"></a><br>
  <em>Live connection after loading a save</em>
</p>

| What you want to change | Where to pause the game | Where to go in Studio |
| --- | --- | --- |
| Student, fragments or hand | Board dice menu | Current board |
| Active party or dungeon G | Dungeon base or equipment menu | Despair Dungeon |
| Draw balance or history | Single or 10-pull selector | Draw history |
| Story, presents or affection | Story or Salmon handbook | Story & trials, Presents or Salmon Mode |
| Speed alone | A stable scene | Game speed |

Press **Enter** to stage an edit. Switching pages also stages valid inputs. Choose **Review & apply**, check the target and the before-and-after values, then select **Apply to game**. Filtering the preview only changes what you see. Confirming applies all staged edits. Reopen the in-game menu to verify the result. Save to a separate slot in the game to keep the change.

> [!WARNING]
> Live editing and speed control are experimental. They require the verified Steam build `2186010` of `Dangan3Win.exe`. Avoid battles, transitions, cutscenes and saving. Disconnecting leaves applied values in memory. To undo the last live edit, stay in the same menu and choose **Live connection → Revert last live edit** before the data changes or you reconnect.

## Current board

Stay at the dice menu until **Live board** appears. Compare the name, school year, month, level, eight stats, fragments and skills with the in-game status screen. Green numbers show current and maximum Influence and Focus.

<p align="center">
  <a href="images/development.png"><img src="images/development.png" width="640" alt="Current board and hand"></a><br>
  <em>Current board and hand</em>
</p>

The example shows **Akane Owari, Year 1, April** with 18 Influence and 15 Focus. If you see the wrong student, refresh at the dice menu with **F5** before editing. A graduate and a student on the board have separate records. **Offline run** requires a valid suspended game in the selected save.

You can change level, rarity, stats, skills, fragments, hand and month. **All colors 999**, **Level 99** and **Stats 999** stage presets. Month changes stay within the current school year, April through March. They keep the board position but may affect events.

### Add or repair a card

1. Close the in-game card list. At the dice menu, find **Current hand → Add card** or select a free slot. You can hold up to five cards, including duplicates. **Move 0** stays in place and occupies a slot.
2. Choose one of 16 cards. To replace a card, use its dropdown, even with a full hand. If the game offers an extra card, finish the in-game choice first. Refresh after drawing, playing a card or starting another run.
3. After using an older release, press **F5**. If **Actual effect** appears in red, **Match face** repairs the marked effects. You can also replace just one card. Studio blocks hand edits if it cannot verify an effect.
4. Review each change and apply it. Reopen the in-game card list. For an offline run, **Review & save** affects only the suspended run in that file.

<details>
<summary>Screenshots · Add a card / Review a card effect repair</summary>

| Add a card | Review a card effect repair |
| :---: | :---: |
| [![Add a card](images/hand-picker.png)](images/hand-picker.png) | [![Review a card effect repair](images/hand-repair.png)](images/hand-repair.png) |

</details>

**Double Move** doubles one roll. **Double** doubles the next space's effect. **Success** triggers automatically during surgery and **Hope** on a Despair space.

## Graduates and cards

| Graduates and saved slots | Character cards by rarity |
| :---: | :---: |
| [![Graduates and saved slots](images/graduates.png)](images/graduates.png) | [![Character cards by rarity](images/cards.png)](images/cards.png) |

Find the right character, rarity and slot. Each character can have up to three graduates. The green **Party** tag marks a party member.

| Control | Effect |
| --- | --- |
| Level and stats | Levels 1–99 recalculate base stats, keep extra growth up to 999 and refill Influence and Focus. Enter totals of 1–999 before gear. The arrow shows an estimate with gear. Hover for the breakdown. |
| Skills | Choose up to five different skills from 49, each at level 1–10. A preset replaces all five slots. |
| Batch boost | Choose all graduates or the party, then select level, stats, rarity, healing or skills. One undo reverses the staged batch. |
| Character cards | Unlock a single card, all U cards or all 159. Changing a graduate's rarity unlocks the matching card. Unlocking a card alone leaves the roster unchanged. |

**New** creates a graduate in a free slot and unlocks the corresponding card. This is an experimental offline operation. Export a copy first.

<details>
<summary>Screenshots · New graduate in a free slot / Batch boost options</summary>

| New graduate in a free slot | Batch boost options |
| :---: | :---: |
| [![New graduate in a free slot](images/new-graduate.png)](images/new-graduate.png) | [![Batch boost options](images/batch.png)](images/batch.png) |

</details>

## Despair Dungeon

1. Pause at the base or a stationary status screen and look for **Active party**. Check the party order and select **Edit** next to the member. The live party can differ from the saved lineup and the graduates.
2. Check the green stats including gear and the current and maximum Influence and Focus. Inputs show totals before gear. Press **Enter** to preview equipment bonuses.
3. Use **Heal** or **Heal party** to restore current values. Changes to an active member's level, rarity, stats and skills affect this expedition only. They do not unlock cards. Rebuilding the party or switching scenes may reload the member.
4. To change the underlying character, choose **Graduates** and check the slot. Confirm the target in the preview. Wait for combat, floor changes and autosaves to finish.

| Despair Dungeon with the active party | Current stats for one party member |
| :---: | :---: |
| [![Despair Dungeon with the active party](images/dungeon.png)](images/dungeon.png) | [![Current stats for one party member](images/member.png)](images/member.png) |

In the example, Akane Owari is the second party member. Her Influence is **223/245**, Focus is **210/294**, and Fortitude rises from **188** to **225** with gear. Compare the green totals with the game.

The dungeon tracks G, materials, gear and the deepest floor reached. G ranges from 0 to 9,999,999. The floor record may differ from your current floor. Chest and boss progress stay intact. At the draw machine use [Draw history](#draw-history).

**Edit party** works offline. You can swap or replace existing members without changing party size. Choose the character and graduation slot together.

<details>
<summary>Screenshots · Party in the offline save / Replace or reorder party members</summary>

| Party in the offline save | Replace or reorder party members |
| :---: | :---: |
| [![Party in the offline save](images/saved-party.png)](images/saved-party.png) | [![Replace or reorder party members](images/formation.png)](images/formation.png) |

</details>

## Materials and equipment

| Materials and drop floors | Equipment and recipes |
| :---: | :---: |
| [![Materials and drop floors](images/materials.png)](images/materials.png) | [![Equipment and recipes](images/equipment.png)](images/equipment.png) |

- **Materials** lists 200 types and their drop floors. Adjust quantities, top up owned types to 99 or fill all types offline.
- **Equipment** lists 200 items with bonuses, recipes, stock and owners. Add individual pieces or sets, prepare materials and G for a recipe, then craft in the game.
- Use an offline copy to add stock, change gear or prepare a recipe. Equipping items updates both the inventory ID and ownership. Check which missing pieces a V3 loadout will add.

<details>
<summary>Screenshots · Review a V3 loadout</summary>

<p align="center">
  <a href="images/loadout.png"><img src="images/loadout.png" width="640" alt="Review a V3 loadout"></a><br>
  <em>Review a V3 loadout</em>
</p>

</details>

## Draw history

Open the draw machine from Development or Despair Dungeon. Pause at the single or 10-pull selector. Connect or press **F5**, then wait for **Current machine** and **Recording** before drawing.

| Draw history and machine odds | Results and rates for a 10-pull |
| :---: | :---: |
| [![Draw history and machine odds](images/gacha.png)](images/gacha.png) | [![Results and rates for a 10-pull](images/gacha-detail.png)](images/gacha-detail.png) |

### Read the odds

**G draw odds** shows the machine's N, S and U rates for normal G pulls, alongside the current level and prices. **Estimated from deepest floor** is a reference available offline or before entering the draw menu. Rates and machine levels are read-only.

**Observed** shows the share of matching cards in the selected sample. To compare with the machine's rates, select one level and G payments, leaving all rarities and results selected. S and U ticket guarantees appear separately. In the example, Lv.4 offers a 0.5% U rate for G draws. The sample contains three U cards in 22 pulls, so **Observed** shows **13.6%**. Filtering the results changes the observed share and leaves the machine rate at 0.5%.

### Fix a balance mismatch

**Available** is what the machine can spend, **Wallet** is the shared balance and **Display** is the menu amount. Earlier releases could leave these out of sync. **Waiting for G sync** pauses recording while keeping the machine rates visible.

1. At the draw selector, choose **Use wallet** to keep the shared balance, or enter 0–9,999,999 G.
2. Choose **Review & apply**. Check all three values and confirm. Wait for verification before spending. A new purchase or scene invalidates the preview.
3. Wait through confirmation dialogs, animations and autosaves. This operation changes G only. Tickets, rates and machine level are unaffected. Offline dungeon saves have one shared G value.

<details>
<summary>Screenshots · When G balances differ / Review the balance changes</summary>

| When G balances differ | Review the balance changes |
| :---: | :---: |
| [![When G balances differ](images/wallet.png)](images/wallet.png) | [![Review the balance changes](images/review.png)](images/review.png) |

</details>

### Filter and export

- **Details** shows the machine level and odds at purchase, cost, remaining G or tickets, each card in order, new or duplicate status and converted materials. Inventory limits can reduce the amount received. Older batches may have no level.
- Studio records verified payments and results while minimized or on another page. Only one window records a given game. After **Pause**, let Studio check the starting balance again. Connecting late or leaving too quickly can miss a batch. **Previous · Excluded** shows a cached result outside the totals. The collection cannot reconstruct past purchases.
- Filter by session, level, draw size, payment, rarity, result or character. Pull counts include matching cards. Spending and materials include their full batches. **Export CSV** writes one row per card. Batch cost, remaining balance and materials appear on the first matching row per batch. Choose a new filename.
- `%LOCALAPPDATA%\V3Studio\pulls-v1.tsv` combines all Steam accounts and slots for the Windows user. **Clear** removes the entire local log, including hidden batches. Exported CSVs and game saves remain intact.

## Story and Class Trials

You can edit Story before unlocking Development. For live edits, leave the board or dungeon and open the handbook in Story or Salmon Mode. Wait for a stable menu and press **F5**. Avoid active trials and story scenes.

| Story resources and trial settings | Presents and quantities |
| :---: | :---: |
| [![Story resources and trial settings](images/story.png)](images/story.png) | [![Presents and quantities](images/presents.png)](images/presents.png) |

| Page | What you can change |
| --- | --- |
| Resources | 0–999 Monocoins and friendship fragments, 0–999,999,999 casino coins. These are separate from G. |
| Protagonist | Level 1–99 or total XP 0–168,500. A level sets its starting XP. Staging XP updates the level and skill capacity. |
| Class Trials | Set logic and action difficulty separately. You may have to re-enter the trial. |
| Bonds | Kaede's stages run from 0–3 and Shuichi's from 0–6. Self and unrecognized records are unavailable. Skipping stages can miss events and does not grant rewards. |
| Trial skills | Learn one or all 48. Equipped skills and fragments stay intact. Equip skills in-game within the capacity limit. |
| Presents | Search 116 items by name or number. Use 0 for none or 1–999 for stock. Bulk actions top up regular gifts only, keeping higher counts and excluding story keepsakes. |

<details>
<summary>Screenshots · Bond stages by protagonist / Learned trial skills</summary>

| Bond stages by protagonist | Learned trial skills |
| :---: | :---: |
| [![Bond stages by protagonist](images/bonds.png)](images/bonds.png) | [![Learned trial skills](images/skills.png)](images/skills.png) |

</details>

## Salmon Mode

<p align="center">
  <a href="images/salmon.png"><img src="images/salmon.png" width="640" alt="Salmon Mode affection and date items"></a><br>
  <em>Salmon Mode affection and date items</em>
</p>

Adjust affection for 15 partners from 0 to 100 or use **All to 100**. Affection is separate from story bonds. Check the names and values in the preview. Days, dates, story flags and endings do not advance automatically.

Edit **Date Ticket**, **Monomergen-C** and **Key of Love** individually. **Supplies × 99** tops up each count below 99. These items share their quantities with **Presents**.

## Game speed

<p align="center">
  <a href="images/speed.png"><img src="images/speed.png" width="640" alt="Game speed and measured frame rate"></a><br>
  <em>Game speed and measured frame rate</em>
</p>

1. In **Game speed**, choose **Read frame rate** if disconnected. You can use this page without loading a save into Studio.
2. Choose 1.25×, 1.5×, 2×, 2.5×, 3× or 4× and click **Enable**. Start at 1.5×. Selecting a speed alone leaves the current speed unchanged.
3. Select another rate and click **Switch to** to change it. **Restore 1×** or **Normal speed** stops acceleration and keeps your drafts. Return to 1× for timing challenges, cutscenes and saving.
4. Optionally enable **Alt + F8**. It works when the game or Studio is in the foreground. If another program uses the shortcut, use the buttons. Disconnecting the timer or closing Studio releases the shortcut.

### Resume after applying edits

**Resume speed after a verified edit or revert** is on by default for this window. An active 2× session pauses for the write and resumes at 2× after verification. A pending speed selection is ignored. At 1×, it stays at 1×.

Clear the resume option in the confirmation dialog for a single edit. Opening or canceling a preview leaves the speed unchanged. Manually stopping acceleration during review, failed writes and timer errors prevent automatic restart.

> [!IMPORTANT]
> If you see **Applied to game** but speed did not resume, verify your changes and restart speed manually in a stable scene. Do not apply the edit twice.

**Target setting** belongs to this window. If another Studio window controls the timer, stop it there first. **Measured rate** samples logic frames every 0.5 seconds. 60 fps is 1× and 120 fps is about 2×. Hardware load, VSync and scenes can limit speed. Some media use their own clock.

Speed continues while minimized. It stops when the timer or live link disconnects, Studio closes, the timer changes or logic frames stall for over ten seconds. The game resets timing on the next frame. The system clock, game files and save remain unchanged.

## Backups and recovery

<p align="center">
  <a href="images/backups.png"><img src="images/backups.png" width="640" alt="Backups for the selected slot"></a><br>
  <em>Backups for the selected slot</em>
</p>

1. Close the game and wait for Steam Cloud. Studio prefers the most recent compatible save. Slots start at 00. Verify the account, date and character, or drag in one `.dat` file.
2. After editing, use **Export copy** outside Steam Cloud. To replace the original, choose **Review & save**, check the full path and changes, then select **Back up & save**. Studio checks the original, verifies the backup, replaces the file via a temporary file and reads it back.
3. Load the selected slot manually. The in-game timestamp stays unchanged until you save in the game. In a cloud conflict, keep both versions before comparing their contents and timestamps.

The usual path is `Steam\userdata\<account>\567640\remote\SAVE-DATAxx.dat`. Only recognized 279,528-byte retail saves are supported. Unlock and save Development or Dungeon in-game before using their pages.

**Back up now** copies the file on disk, excluding drafts. Backups are grouped by the original path under `%LOCALAPPDATA%\V3Studio\Backups`. Keep their original names and locations.

**To restore**, exit the game, wait for sync, choose the original slot and select **Backups → Review restore**. Check the timestamp. Restoring replaces the entire slot, including story progress. Studio preserves the current file first, using `.damaged` for corrupt files.

If the original is missing, copy the matching `.bak` to a separate folder, rename the copy to the original `SAVE-DATAxx.dat` and check it in Studio. Return it to the original location only after the game exits and sync finishes.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Connection fails | Use the verified Steam build and matching privileges. Enter a playable menu, then reconnect. Use offline mode for unsupported builds. |
| Wrong student or party | Check **Live board** or **Active party**. Version 1.2 could show a saved party after a swap. Version 1.0 could confuse the student or map position with the current student or month. If a map looks wrong after an old edit, back up progress and review the earlier backup. |
| Retrying | Studio temporarily displays the previous reading and blocks writes. Stay in a stable menu. After restarting the game, load your save and press **F5**. |
| Last read with a draft | Press **F5**. Choose **Back to editor** to keep it or **Discard draft** to refresh. A stale draft never follows a new party. |

While visible with no dialog open, Studio checks every 1.5 seconds. With no draft, injuries, party swaps and floor changes refresh automatically. Replacing a member closes their details. An unverified active party hides the saved lineup.

## Shortcuts

| Shortcut | Action |
| --- | --- |
| Alt + F8 | Toggle speed if enabled |
| Ctrl + O | Open a save |
| Ctrl + S | Review pending changes before writing |
| Enter | Validate and stage the current input |
| Ctrl + Z / Ctrl + Y | Undo or redo up to 60 steps. Text fields use native text undo. |
| F5 | Refresh the save or live data. On Game speed, refresh the timer only. |
| Esc | Close a dialog or cancel unstaged inputs on the page |

## Test coverage

Read-only Steam checks covered board identity and stats, calendar, fragments, five skill slots, all 16 card effects, party order, health, equipment, G, depth, timing, Story, Salmon Mode and a retained 10-pull. All ten machine tiers were checked for thresholds, odds, prices and ticket rules.

Writes, reverts, all 240 directed card replacements, G synchronization, purchase detection, speed and recovery, party changes and interrupted reads were tested in a separate process. Real-game writes and acceleration remain unverified. This unofficial tool includes no game binaries, artwork, audio or player saves.

---

[Project](../../README.md) · [Documentation](../README.md) · [Build & test](build.md)
