<p align="center">
  <a href="../../README.md">English</a> &nbsp;·&nbsp; <a href="../zh-CN/README.md">简体中文</a> &nbsp;·&nbsp; <a href="../zh-TW/README.md">繁體中文</a> &nbsp;·&nbsp; <strong>日本語</strong>
</p>

<p align="center">
  <img src="../assets/v3-studio.png" alt="V3 育成工房" width="72" height="72">
</p>

<h1 align="center">V3 育成工房</h1>
<p align="center">Steam 版『<strong>ニューダンガンロンパＶ３</strong>』用の非公式ツール。セーブデータの編集とプレイ中の変更に対応。</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0"><img src="../assets/release.svg" alt="release v1.6.0" height="20"></a>
  <img src="../assets/platform.svg" alt="platform Windows x64" height="20">
  <img src="../assets/runtime.svg" alt="runtime .NET Framework 4.8" height="20">
  <a href="../../LICENSE"><img src="../assets/license.svg" alt="license MIT" height="20"></a>
</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/Danganronpa-V3-Trainer-v1.6.0-win-x64.zip"><strong>ZIP をダウンロード</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/V3Studio-1.6.exe">EXE 単体</a> &nbsp;·&nbsp;
  <a href="guide.md">画像付きガイド</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0">リリースノート</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt">SHA-256</a>
</p>

**1.6 の新機能** · 本編と紅鮭団の編集に対応しました。ガチャ画面で 3 か所の G 残高をそろえられます。接続後に記録した履歴には、抽選時のマシンのレベルと確率も残ります。

## 主な機能

| ページ | できること |
| --- | --- |
| [育成中](guide.md#育成中) | ボード上のキャラのレベル、8 項目の能力値、スキル、3 色のカケラ、月を調整。手札は最大 5 枚で、追加や交換ができます。 |
| [育成キャラとキャラカード](guide.md#育成キャラとキャラカード) | キャラごとに最大 3 枠の卒業データを比較。一括強化のほか、全 159 枚のキャラカードを個別に解放できます。 |
| [絶望のダンジョン](guide.md#絶望のダンジョン) | 出撃中の編成と装備の補正を確認し、発言力と集中力を回復。所持 G の変更や、オフラインでの編成変更もできます。 |
| [素材と装備](guide.md#素材と装備) | 素材 200 種の入手階層と装備 200 種のレシピを検索。オフラインで在庫の補充、装備変更、素材の準備ができます。 |
| [ガチャ履歴](guide.md#ガチャ履歴) | N・S・U の設定確率と実績を比較。引いた順番、重複で得た素材、支出を確認し、絞り込んだ結果を CSV に出力できます。 |
| [本編と学級裁判](guide.md#本編と学級裁判) | メダル、カジノコイン、経験値、裁判の難易度、絆段階を調整。裁判スキル 48 種とプレゼント 116 品を管理できます。 |
| [紅鮭団](guide.md#紅鮭団) | 15 人の好感度を調整し、デートチケット、モノナミンV3、愛の鍵を補充。好感度だけでエンディングは始まりません。 |
| [ゲーム速度](guide.md#ゲーム速度) | 1.25×～4× の 6 段階から選択し、実測倍率を確認。**Alt + F8** を有効にすると、倍速と等速を切り替えられます。 |

## はじめに

**Windows x64** と **.NET Framework 4.8** が必要です。ZIP を展開し、`V3Studio-1.6.exe` を起動します。起動直後はオフラインです。言語は左下で切り替えられます。

- **セーブを編集する**　ゲームを終了し、Steam クラウドの同期を待ちます。スロットと日時を確認します。編集後はまず「コピーを出力」で別ファイルに保存してください。元のスロットを上書きする前に[バックアップを自動作成](guide.md#バックアップと復元)します。
- **プレイ中に編集する**　ロード後、サイコロのメニュー、ダンジョンの拠点、ガチャの回数選択画面、手帳のいずれかで「接続」を選びます。対象が合っていれば「確認して適用」を押します。ゲーム側でメニューを開き直して結果を確認し、残す場合は別のスロットにセーブします。

> [!IMPORTANT]
> リアルタイム編集と倍速は Steam ビルド `2186010` 専用の試験機能です。実機では読み取りのみを確認し、書き込みと倍速は[別のテスト用プロセスで検証](guide.md#検証範囲)しました。戦闘中、ムービー再生中、場面の切り替え中、セーブ中は変更を適用しないでください。

## よくある質問

<details>
<summary>出撃中の能力値が卒業データと違うのはなぜですか？</summary>

出撃後に受けたダメージや装備の補正が反映されます。「絶望のダンジョン」の右上に「出撃中」と表示されていることを確認し、緑の欄の数値とゲーム画面を比較してください。交代後も古い編成が表示される場合はメニューが安定してから **F5** を押します。[出撃メンバーの確認例](guide.md#絶望のダンジョン)

</details>

<details>
<summary>手札を交換しても以前の効果が残る場合は？</summary>

ゲーム内のカード一覧を閉じ、サイコロのメニューで再読み込みします。「実際の効果」が赤く表示されたら「表示に合わせる」を選び、変更内容を確認して適用します。[手札の修復手順](guide.md#手札を追加交換修復する)

</details>

<details>
<summary>財布の G がガチャで使えない場合は？</summary>

単発か 10 連を選ぶ画面で「ガチャ履歴」を開き、「使用可」「財布」「表示」を比較します。財布の金額を使う場合は「財布に合わせる」を選び、確認して適用します。「記録中」が表示されてから引いてください。[残高の同期方法](guide.md#所持-g-が一致しないとき)

</details>

<details>
<summary>変更を適用した後に倍速は再開しますか？</summary>

初期設定では、書き込み中だけ加速を止め、照合に成功すると元の倍率に戻ります。今回だけ等速にするには確認画面で再開のチェックを外してください。[倍速の設定](guide.md#変更後に倍速を再開する)

</details>

## ドキュメントとサポート

[画像付きガイド](guide.md) · [ショートカット](guide.md#ショートカット) · [困ったとき](guide.md#困ったとき) · [ビルドとテスト](build.md) · [各言語の資料](../README.md) · [問題を報告](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/issues)

本ツールは [MIT ライセンス](../../LICENSE) で公開しています。ゲーム本体やプレイヤーのセーブデータは含みません。
