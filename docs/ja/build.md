[English](../en/build.md) · [简体中文](../zh-CN/build.md) · [繁體中文](../zh-TW/build.md) · **日本語**

# V3 育成工房 1.6.0 · ビルドとテスト

[プロジェクト](README.md) · [ドキュメント一覧](../README.md) · [使い方](guide.md)

V3 育成工房は Windows x64 向けの WPF アプリです。コード、画面、埋め込みリソース、テストは同じリポジトリにあります。外部の NuGet パッケージは不要です。操作方法は[画像付きガイド](guide.md)をご覧ください。

## Windows でビルドする

SDK スタイルのプロジェクトに対応する .NET SDK と **.NET Framework 4.8 Developer Pack** をインストールします。リリースで使用した SDK は **9.0.316** です。[リポジトリのルート](../../)で PowerShell を開いて実行します。

```powershell
chcp 65001
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
dotnet build .\V3Studio.csproj -c Release -o .\build
```

出力先は `build\V3Studio.exe` です。SDK が生成する構成ファイルにはユーザー設定は含まれません。通常の起動時はローカルの Steam セーブを探すだけで、ゲームへの接続、データの変更、ネットワーク通信は行いません。

## 配布版の実行ファイルを再現する

[v1.6.0](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/tree/v1.6.0) のソースと上記の SDK を使用します。配布版では、チェックアウトしたリビジョン固有の情報がアセンブリに入らないよう、ソース管理への問い合わせを無効にしています。

```powershell
dotnet build .\V3Studio.csproj -c Release -p:EnableSourceControlManagerQueries=false -o .\build
Get-FileHash -LiteralPath .\build\V3Studio.exe -Algorithm SHA256
```

公開された `V3Studio-1.6.exe` の SHA-256 と比較してください。

`d52a93119118ee7fbb2f2d2e31ac2f0d619af37f07924ef190365a1c59ffa07a`

[リリースページ](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0)の [SHA256SUMS.txt](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt) には ZIP と単体 EXE のハッシュが記載されています。

## テスト

> [!TIP]
> 作業ディレクトリには `C:\src\v3` などの短いパスをお勧めします。テストは `work` の下に深い階層のバックアップを作ります。親フォルダーがあるのに `DirectoryNotFoundException` が出る場合は短いパスで再実行してください。

### コンソールテスト

```powershell
dotnet build .\Tests\Tests.csproj -c Release
& .\Tests\bin\Release\net48\V3Studio.Tests.exe
```

引数を省略すると `work` 以下にテスト用ファイルを作成します。ゲーム終了中はファイルの置換と復元を、ゲーム起動中は書き込みのブロックを確認します。

`.dat` のテスト用コピーやサンプルフォルダーを渡すと、成長、スキル、在庫、編成も検査できます。有効な卒業データと空き枠が必要です。Steam クラウドの外で実行してください。

### 画面テスト

```powershell
dotnet build .\Tests\Tests.csproj -c Release -p:GuiChecks=true -o .\ui-test
& .\ui-test\V3Studio.UiChecks.exe
```

テスト用セーブを生成し、子プロセスでボード、出撃メンバー、在庫、描画とロジックの独立した計時を再現します。言語切り替え、下書き、確認画面、適用、取り消し、倍速切り替え、停止、切断を検査します。画面は `work/ui-<ID>` に保存されます。個人のセーブやゲームの起動は不要です。

### 任意の実機読み取りテスト

ゲームで開いているメニューに合わせてコマンドを選びます。

| 引数 | 用途 |
| --- | --- |
| `--read-live` | サイコロのメニュー、拠点、手帳、ガチャの選択画面で実行します。ガチャでは使用可能な G、財布、表示額、レベル、確率、料金を確認します。本編では同じ進行状況のセーブパスを続けて指定すると編集可能な項目を比較できます。未保存の変更があると差が出ます。 |
| `--read-clock` | 倍速を有効にせずフレーム数を計測します。 |
| `--read-story` | 本編または紅鮭団の手帳を開き、現在のデータを読み取ります。 |

```powershell
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-live
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-clock
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-story
```

## ソース構成

| ファイル | 役割 |
| --- | --- |
| [Model/GameData.cs](../../Model/GameData.cs) · [Model/Changes.cs](../../Model/Changes.cs) | セーブとキャラの検証、能力値の計算、コピー上の編集、差分、取り消しとやり直し。 |
| [Model/Inventory.cs](../../Model/Inventory.cs) · [Model/Options.cs](../../Model/Options.cs) | 装備者、レシピ、編成変更、手札の検証。 |
| [Storage/SaveFiles.cs](../../Storage/SaveFiles.cs) | セーブの検索、元ファイルの確認、バックアップ、置換、復元。 |
| [Live/GameLink.cs](../../Live/GameLink.cs) · [Live/ActiveBoard.cs](../../Live/ActiveBoard.cs) · [Live/ActiveDungeon.cs](../../Live/ActiveDungeon.cs) | 対応ビルドとモードの判定。プレイ中と保存済みのデータを区別し、適用の前後に検証します。 |
| [Live/GameClock.cs](../../Live/GameClock.cs) · [SpeedPage.cs](../../SpeedPage.cs) · [Monitor.cs](../../Monitor.cs) | 計時、ショートカット、表示中の 1.5 秒ごとの確認と古い下書きの保護。 |
| [Live/ActiveGacha.cs](../../Live/ActiveGacha.cs) · [Live/DrawResults.cs](../../Live/DrawResults.cs) · [Model/DrawHistory.cs](../../Model/DrawHistory.cs) · [Model/DrawOdds.cs](../../Model/DrawOdds.cs) | マシン、支払い、結果の照合と購入時点の確率の記録。 |
| [DrawMonitor.cs](../../DrawMonitor.cs) · [Storage/DrawLog.cs](../../Storage/DrawLog.cs) · [DrawPage.cs](../../DrawPage.cs) | 複数ウィンドウの調整、履歴の保存、絞り込み、CSV 出力。 |
| [Model/Story.cs](../../Model/Story.cs) · [Model/StoryChanges.cs](../../Model/StoryChanges.cs) · [Live/ActiveStory.cs](../../Live/ActiveStory.cs) · [StoryPage.cs](../../StoryPage.cs) | 本編の資源、学級裁判、絆、プレゼント、好感度。 |
| [Model/Locale.cs](../../Model/Locale.cs) · [Model/Text.tsv](../../Model/Text.tsv) · [Model/Names.tsv](../../Model/Names.tsv) · [Model/Catalog.tsv](../../Model/Catalog.tsv) · [Model/Story.tsv](../../Model/Story.tsv) | 埋め込みリソース。表示文は簡体字、繁体字、英語、日本語の順です。名前の表は ID と 3 言語の訳で構成され、`\s` は保持する空白です。 |
| [Shell.xaml](../../Shell.xaml) · [Tests](../../Tests) | ウィンドウと独立したテスト。配布版にはテストのエントリーポイントや模擬データは入りません。 |

## 対応バージョンと変更履歴

対応するゲーム本体は Steam ビルド `2186010` の `Dangan3Win.exe` です。ゲーム本体の SHA-256 は `503073A67A2CC0056B7D11D400FB9736C65EEC46EC6877478E6FF1CCB6526438` です。工房のビルド結果と比較する場合は、上記の配布版のハッシュを使います。

育成中、中断セーブ、卒業生、出撃メンバーのデータは個別に照合し、識別できない項目は保持します。再読み込みでは新しい接続先を探せますが、適用や取り消しは元の接続と値が一致する場合に限ります。

| バージョン | テストに関わる主な変更 |
| --- | --- |
| 1.6 | 3 か所の G を照合。ガチャの支払いと結果を確認し、抽選時のマシンのレベルと確率を保存。本編、紅鮭団、4 言語の表示に対応。 |
| 1.5 | 手札の追加、重複、修復に対応。別のカードへの交換を全 240 通り検証。 |
| 1.4 | 適用や取り消しが成功した後の倍速再開に対応。キャンセル、手動停止、書き込み中断、複数ウィンドウを検証。 |
| 1.3 | 出撃メンバーの変化に追従。ロードや交代で無効になった下書きを保持し、適用を停止。 |
| 1.2 | 育成中のキャラと日付を読み取り、月の変更時に位置を保持。倍速、実測倍率、任意のショートカットを追加。 |

データ配置や回帰テストの詳細は[簡体字中国語の技術記録](../zh-CN/build.md#适配记录)に残しています。

## 検証範囲と参考資料

実機では読み取りのみでボード、編成、本編、紅鮭団、フレーム数、ガチャの料金、確率、保持された 10 連の結果を確認しました。書き込み、取り消し、支払い判定、複数ウィンドウ、倍速の再開は独立したテスト用プロセスで検証しました。実際の動作は場面、ドライバー、負荷によって変わることがあります。

形式やセーブの場所については [V3SaveManager](https://github.com/IndacoSub/V3SaveManager) · [Danganronpa-Tools](https://github.com/yukinogatari/Danganronpa-Tools/tree/master/drv3) · [danganronpa-v3-tools](https://github.com/wdominik/danganronpa-v3-tools) · [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Danganronpa_V3:_Killing_Harmony) を参照しています。

互換性の確認には [Savegame.pro](https://savegame.pro/pc-danganronpa-v3-killing-harmony-savegame/) · [3DM](https://dl.3dmgame.com/patch/116090.html) のサンプルも使用しました。これらのセーブや第三者のプログラムは同梱していません。
