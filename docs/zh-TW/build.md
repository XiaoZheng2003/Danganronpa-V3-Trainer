[English](../en/build.md) · [简体中文](../zh-CN/build.md) · **繁體中文** · [日本語](../ja/build.md)

# V3 育成工坊 1.6.0 · 建置與測試

[專案首頁](README.md) · [文件目錄](../README.md) · [使用說明](guide.md)

V3 育成工坊是 64 位元 Windows WPF 應用程式。原始碼、介面、內嵌資源與測試都在同一個儲存庫，不需要外部 NuGet 套件。一般操作請參閱[圖文使用說明](guide.md)。

## 在 Windows 建置

安裝支援 SDK 樣式專案的 .NET SDK 及 **.NET Framework 4.8 Developer Pack**。發行版使用 SDK **9.0.316**。請在[儲存庫根目錄](../../)開啟 PowerShell 並執行以下命令。

```powershell
chcp 65001
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
dotnet build .\V3Studio.csproj -c Release -o .\build
```

輸出檔為 `build\V3Studio.exe`。SDK 產生的組態檔不含使用者偏好。正常啟動時只會尋找本機 Steam 存檔，不會自動連線到遊戲、變更玩家資料或存取網路。

## 重現免安裝版

使用 [v1.6.0](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/tree/v1.6.0) 原始碼及上述 SDK 版本。發行版會停用原始碼管理查詢，以免 SDK 將目前的提交識別碼寫入組件。

```powershell
dotnet build .\V3Studio.csproj -c Release -p:EnableSourceControlManagerQueries=false -o .\build
Get-FileHash -LiteralPath .\build\V3Studio.exe -Algorithm SHA256
```

請將結果與已發行的 `V3Studio-1.6.exe` 的 SHA-256 比對。

`d52a93119118ee7fbb2f2d2e31ac2f0d619af37f07924ef190365a1c59ffa07a`

[發行頁面](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0)附有 [SHA256SUMS.txt](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt)，可檢查 ZIP 與獨立執行檔。

## 測試

> [!TIP]
> 建議用較短的工作目錄，例如 `C:\src\v3`。測試會在 `work` 下建立多層備份資料夾。若建立備份時出現 `DirectoryNotFoundException`，但上層資料夾存在，請改用較短的路徑再試。

### 主控台測試

```powershell
dotnet build .\Tests\Tests.csproj -c Release
& .\Tests\bin\Release\net48\V3Studio.Tests.exe
```

不加參數時，程式會在 `work` 下產生模擬資料。關閉遊戲可測試檔案替換與還原。遊戲執行中則檢查是否阻擋寫入。

也可傳入測試用的 `.dat` 副本或範例資料夾，額外檢查成長表、技能、庫存和編隊。範例須有有效的畢業角色及空欄位。請在 Steam 雲端目錄外進行測試。

### 介面測試

```powershell
dotnet build .\Tests\Tests.csproj -c Release -p:GuiChecks=true -o .\ui-test
& .\ui-test\V3Studio.UiChecks.exe
```

介面測試會產生範例存檔，以子程序模擬棋盤、出戰隊伍、庫存及獨立的繪圖和邏輯計時，檢查語言切換、草稿、確認、套用、復原、變速、停止和中斷連線。截圖存於 `work/ui-<編號>`，無須提供個人存檔或啟動遊戲。

### 選用的實機唯讀檢查

請依遊戲所在畫面選擇命令。

| 參數 | 使用時機 |
| --- | --- |
| `--read-live` | 停在棋盤擲骰選單、迷宮據點、手冊或抽卡選單。抽卡頁會顯示可用 G、錢包、顯示值、等級、機率與價格。本篇可再傳入相同進度的存檔路徑以比對可編輯欄位。未存檔的進度可能有差異。 |
| `--read-clock` | 只讀取幀數，不會啟用倍速。 |
| `--read-story` | 開啟本篇或紅鮭魚的手冊後讀取目前資料。 |

```powershell
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-live
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-clock
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-story
```

## 專案結構

| 原始碼 | 用途 |
| --- | --- |
| [Model/GameData.cs](../../Model/GameData.cs) · [Model/Changes.cs](../../Model/Changes.cs) | 驗證存檔與角色，計算能力值，在副本上建立草稿，記錄差異、復原和重做。 |
| [Model/Inventory.cs](../../Model/Inventory.cs) · [Model/Options.cs](../../Model/Options.cs) | 裝備持有人、備料、編隊與手牌檢查。 |
| [Storage/SaveFiles.cs](../../Storage/SaveFiles.cs) | 搜尋、驗證、備份、替換及還原檔案。 |
| [Live/GameLink.cs](../../Live/GameLink.cs) · [Live/ActiveBoard.cs](../../Live/ActiveBoard.cs) · [Live/ActiveDungeon.cs](../../Live/ActiveDungeon.cs) | 檢查版本與目前模式，區分即時和存檔資料，寫入前重新核對，完成後驗證。 |
| [Live/GameClock.cs](../../Live/GameClock.cs) · [SpeedPage.cs](../../SpeedPage.cs) · [Monitor.cs](../../Monitor.cs) | 計時、快捷鍵、每 1.5 秒檢查資料，以及過期草稿的處理。 |
| [Live/ActiveGacha.cs](../../Live/ActiveGacha.cs) · [Live/DrawResults.cs](../../Live/DrawResults.cs) · [Model/DrawHistory.cs](../../Model/DrawHistory.cs) · [Model/DrawOdds.cs](../../Model/DrawOdds.cs) | 識別機台、消費及結果，保留抽卡當時的機率。 |
| [DrawMonitor.cs](../../DrawMonitor.cs) · [Storage/DrawLog.cs](../../Storage/DrawLog.cs) · [DrawPage.cs](../../DrawPage.cs) | 協調多個視窗、保存抽卡紀錄、篩選及匯出 CSV。 |
| [Model/Story.cs](../../Model/Story.cs) · [Model/StoryChanges.cs](../../Model/StoryChanges.cs) · [Live/ActiveStory.cs](../../Live/ActiveStory.cs) · [StoryPage.cs](../../StoryPage.cs) | 本篇、學級審判、羈絆、禮物及好感度。 |
| [Model/Locale.cs](../../Model/Locale.cs) · [Model/Text.tsv](../../Model/Text.tsv) · [Model/Names.tsv](../../Model/Names.tsv) · [Model/Catalog.tsv](../../Model/Catalog.tsv) · [Model/Story.tsv](../../Model/Story.tsv) | 內嵌資源。介面文字依簡中、繁中、英文、日文排列。名稱表由識別碼及三種翻譯組成。`\s` 表示保留空格。 |
| [Shell.xaml](../../Shell.xaml) · [Tests](../../Tests) | 視窗配置及獨立測試專案。發行版不含測試入口與模擬資料。 |

## 相容性與版本沿革

支援的 Steam 遊戲主程式為 `Dangan3Win.exe`，組建版本為 `2186010`。遊戲主程式的 SHA-256 是 `503073A67A2CC0056B7D11D400FB9736C65EEC46EC6877478E6FF1CCB6526438`。檢查工坊的建置結果時，請使用上方的工坊雜湊值。

即時棋盤、中斷存檔、畢業角色與出戰成員各自核對。無法辨識的欄位維持原樣。重新讀取可定位到新連線，但套用與復原只能在原連線且資料仍相符時執行。

| 版本 | 測試重點 |
| --- | --- |
| 1.6 | 核對三處 G，確認抽卡扣款及結果，保留機台等級與機率。新增本篇、紅鮭魚與四種介面語言。 |
| 1.5 | 手牌支援新增、重複與修復，驗證全 240 種不同卡片間的替換。 |
| 1.4 | 套用或復原成功後可恢復倍速。測試取消、手動停止、寫入中斷與雙視窗。 |
| 1.3 | 追蹤實際出戰成員，重新讀檔或換人時保留原草稿並停止套用。 |
| 1.2 | 讀取目前學生和日期，調整月份時保留位置。加入倍速、實測倍率與選用快捷鍵。 |

[簡體中文技術記錄](../zh-CN/build.md#适配记录)保留完整欄位配置與歷次測試細節。

## 驗證範圍與參考資料

Steam 實機檢查採唯讀方式，涵蓋棋盤、隊伍、本篇、紅鮭魚、計時、抽卡機價格與機率，以及保留的十連結果。寫入、復原、消費判定、多視窗與倍速恢復使用獨立測試程序。實際效果可能受場景、驅動程式及系統負載影響。

格式與存檔位置參考了 [V3SaveManager](https://github.com/IndacoSub/V3SaveManager) · [Danganronpa-Tools](https://github.com/yukinogatari/Danganronpa-Tools/tree/master/drv3) · [danganronpa-v3-tools](https://github.com/wdominik/danganronpa-v3-tools) · [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Danganronpa_V3:_Killing_Harmony)。

相容性測試另使用了 [Savegame.pro](https://savegame.pro/pc-danganronpa-v3-killing-harmony-savegame/) · [3DM](https://dl.3dmgame.com/patch/116090.html) 的範例。儲存庫不含這些存檔或第三方程式。
