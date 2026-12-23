<p align="center">
  <a href="../../README.md">English</a> &nbsp;·&nbsp; <a href="../zh-CN/README.md">简体中文</a> &nbsp;·&nbsp; <strong>繁體中文</strong> &nbsp;·&nbsp; <a href="../ja/README.md">日本語</a>
</p>

<p align="center">
  <img src="../assets/v3-studio.png" alt="V3 育成工坊" width="72" height="72">
</p>

<h1 align="center">V3 育成工坊</h1>
<p align="center">適用於 Steam 版《<strong>槍彈辯駁 V3</strong>》的非官方單機工具，支援存檔編輯與即時修改。</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0"><img src="../assets/release.svg" alt="release v1.6.0" height="20"></a>
  <img src="../assets/platform.svg" alt="platform Windows x64" height="20">
  <img src="../assets/runtime.svg" alt="runtime .NET Framework 4.8" height="20">
  <a href="../../LICENSE"><img src="../assets/license.svg" alt="license MIT" height="20"></a>
</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/Danganronpa-V3-Trainer-v1.6.0-win-x64.zip"><strong>下載免安裝版</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/V3Studio-1.6.exe">單獨下載 EXE</a> &nbsp;·&nbsp;
  <a href="guide.md">圖文說明</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0">版本說明</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt">SHA-256</a>
</p>

**1.6 版新功能** · 支援本篇與紅鮭魚模式。抽卡時可同步三處 G 餘額，連線後記錄的每批抽卡都會保留當時的機台等級與機率。

## 功能一覽

| 工坊頁面 | 可以做什麼 |
| --- | --- |
| [本局育成](guide.md#本局育成) | 調整棋盤上正在育成的學生，包括月份、等級、八項能力值、技能與三色碎片。最多可持有 5 張手牌，可新增或替換。 |
| [育成角色與角色卡片](guide.md#育成角色與角色卡片) | 每位角色最多有 3 個畢業欄位。可批次強化角色，或個別解鎖 159 張角色卡中的任一張。 |
| [絕望迷宮](guide.md#絕望迷宮) | 追蹤目前的出戰隊伍，查看裝備加成，恢復發言力和集中力，或調整持有 G。離線時可變更編隊。 |
| [素材與裝備](guide.md#素材與裝備) | 查詢 200 種素材的掉落樓層與 200 件裝備的配方。離線時可補充庫存、換裝及備料。 |
| [抽卡統計](guide.md#抽卡統計) | 比較 N、S、U 的設定機率與實抽比例。查看出卡順序、重複卡折算的素材和花費，篩選後匯出 CSV。 |
| [本篇與審判](guide.md#本篇與審判) | 調整徽章、賭場代幣、經驗、審判難度與羈絆，管理 48 項辯論技能及 116 項禮物。 |
| [紅鮭魚模式](guide.md#紅鮭魚模式) | 調整 15 位角色的好感度，補充外出票、黑白維他命 V3 和愛情鑰匙。好感度不會自動觸發結局。 |
| [遊戲倍速](guide.md#遊戲倍速) | 提供 1.25× 至 4× 六種倍率，顯示實測倍率。可啟用 **Alt + F8** 切換倍速與原速。 |

## 快速上手

需要 **Windows x64** 和 **.NET Framework 4.8**。解壓縮後執行 `V3Studio-1.6.exe`。工坊啟動時預設為離線模式，左下角可切換語言。

- **編輯存檔**　關閉遊戲，等 Steam 雲端同步完成。核對存檔欄位與日期。修改數值後，先選「導出副本」另存新檔。寫回原欄位前，工坊會[自動備份原檔](guide.md#備份與還原)。
- **即時修改**　在遊戲中讀檔，停留在擲骰選單、迷宮據點、抽卡次數選單或手冊。按「連線遊戲」，確認對象後選「預覽并應用」。回到遊戲重新開啟選單核對數值。若要保留變更，請在遊戲裡另存新檔。

> [!IMPORTANT]
> 即時修改與倍速為實驗功能，僅支援 Steam 組建版本 `2186010`。實機測試僅核對讀取結果，寫入及調速已在[獨立測試程序](guide.md#驗證範圍)中驗證。戰鬥、過場、切換場景及存檔時請勿套用變更。

## 常見問題

<details>
<summary>為什麼出戰隊員的能力值和畢業紀錄不同？</summary>

隊員可能已經受傷，裝備也會影響數值。在「絕望迷宮」確認右上角顯示「即時出戰」，再用綠色區域含裝備的數值與遊戲核對。換人後若仍顯示舊隊伍，等選單穩定後按 **F5**。[查看隊員對照範例](guide.md#絕望迷宮)

</details>

<details>
<summary>換牌後為什麼仍會觸發原本的效果？</summary>

關閉遊戲內的卡片清單，回到擲骰選單重新讀取。若牌名下出現紅字「實際效果」，選擇「按牌面修復」，再預覽並套用。[查看手牌修復步驟](guide.md#新增替換與修復手牌)

</details>

<details>
<summary>為什麼錢包裡有 G，抽卡時卻無法使用？</summary>

停在單抽或十連選單，在「抽卡統計」核對「可用」「錢包」「顯示」三處金額。若要保留錢包金額，請選「按錢包同步」，預覽並套用。等「正在記錄」出現再抽卡。[查看餘額同步範例](guide.md#三處-g-不一致時)

</details>

<details>
<summary>套用變更後會自動恢復倍速嗎？</summary>

預設會。工坊在寫入時暫停加速，核對成功後恢復原倍率。若這次想維持 1×，可在確認視窗取消自動恢復。[查看倍速設定](guide.md#修改後恢復倍速)

</details>

## 文件與回報

[圖文使用說明](guide.md) · [快捷鍵](guide.md#快捷鍵) · [疑難排解](guide.md#常見問題) · [建置與測試](build.md) · [多語言文件](../README.md) · [回報問題](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/issues)

工坊採用 [MIT 授權條款](../../LICENSE)，不包含遊戲檔案或玩家存檔。
