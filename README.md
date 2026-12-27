# Beat Ledger

beatmania IIDX INFINITAS の記録を、別の PC で見るための Windows アプリです。
ゲーム PC で動く [Reflux API Server（reflux-api）](https://github.com/kun-9821/reflux-api) に LAN 経由でつなぎ、
自己ベスト・プレー履歴・ライバル・全国クリアレートなどを手元の SQLite にためて表示します。ゲームのメモリには触りません。

株式会社コナミデジタルエンタテインメント（KONAMI）とは関係のない非公式のツールです。使う場合は自己責任でお願いします。
beatmania IIDX は株式会社コナミデジタルエンタテインメントの登録商標です。

## できること

| タブ | 内容 |
|---|---|
| 曲スコア一覧 | SP・DP（と DOUBLE BATTLE の部門）ごとに、レベル・シリーズ・楽曲パック・頭文字・クリアマーク・DJ LEVEL のフォルダ（SP☆12 は ☆12参考表・CPI のフォルダも）で全譜面のスコアを一覧。フォルダランプ、DJ POINT、DJ LEVEL までの点差、クリアレート、追加日 |
| 自己ベスト更新 | プレーごとに記録された「プレー直前の自己ベスト」と比べて、いつ・何が・どれだけ更新されたか（ランプ・EX スコア・ミスカウント）を年・月・日ごとに。リザルト画面の画像も開ける |
| 統計 | レベル・フォルダごとのクリアマーク・DJ LEVEL の集計。セルから対象の譜面一覧。過去の日付の時点での集計 |
| 狙い目 | あと少しで DJ LEVEL・クリアランプに届く譜面、途中で落ちた譜面 |
| ライバル比較 | ゲームのライバル（SP・DP 各5人、段位も表示）と、公式CSVで取り込んだ人と1譜面1行で比較。勝敗の集計と帯グラフ（クリックで絞り込み）、フォルダごとの勝敗の帯、EX スコアの差 |
| AC比較 | beatmania IIDX の公式サイト（KONAMI）からダウンロードしたアーケード版のスコア CSV を取り込んで比較 |
| プレー履歴・Reflux設定 | プレーの記録、Reflux API Server の動作設定 |
| マスター | ゲームのマスター表（初期設定では出さない。メニューの「表示」→「マスタータブを表示」で出す） |

どの表もコピー（TSV）と Excel への書き出しができます。1人分の曲スコア一覧・自己ベスト更新・プレー履歴・統計・AC比較を、
静的な HTML（そのまま Web に置ける）にも書き出せます（コマンドラインからも可）。

## 使い方

配布物の「はじめにお読みください.txt」（[distribution/BeatLedger/](distribution/BeatLedger/)）を見てください。
ゲーム PC 側の準備は reflux-api の配布物の説明書にあります。

- 公式サイトの INFINITAS のスコア CSV（ダウンロードにはプレミアムパスが必要）を持っていれば、使い始めるときに一度取り込んでおくのがおすすめです（必須ではありません）。Beat Ledger を使う前のプレーの日付が、プレー履歴・自己ベスト更新・統計の「時点」に入ります（各譜面の最後にスコアを更新したプレーだけ。判定の内訳やオプションは入りません）。メニューの「ファイル」→「INFINITAS の公式CSV」→「自分の公式CSVを取り込む...」で、Reflux API Server から一度スコアを取ってから行います

- 必要な Reflux API Server: **1.16.6-custom.2 以降**（[Releases](https://github.com/kun-9821/reflux-api/releases)。古い版につなぐと、画面上部の状態欄に赤字で出ます）。自分の段位・都道府県を出すには **1.16.6-custom.4 以降**、保留中のリザルト画像を残すには **1.16.6-custom.5 以降**（Reflux API Manager も）

- データは `%LOCALAPPDATA%\BeatLedger`（`client.json`・`beat-ledger.db` など）。ヘルプ →「データフォルダを変更...」で別のフォルダにもできる
- `plugins\*.dll` を置くと、列・表・ボタンを足すプラグインを読み込みます（[docs/BeatLedger_データと設定.md](docs/BeatLedger_データと設定.md) の「プラグイン」）

## ビルド

- .NET SDK 9（`net9.0-windows`、WinForms）。`dotnet build BeatLedger.sln`
- 配布物: `build-dist-self-contained.bat`（.NET ランタイム同梱、約 50MB）/ `build-dist-framework-dependent.bat`（.NET 9 デスクトップ ランタイムが必要、約 13MB）で `dist\` に作る（Releases で配っているのはランタイム同梱版だけ）。自分の PC に入れるのは `install-client.bat [フォルダ] [種類]`

## 資料

- 画面: [docs/BeatLedger_GUI仕様.md](docs/BeatLedger_GUI仕様.md)
- 起動・データの置き場所・設定ファイル・プラグイン: [docs/BeatLedger_データと設定.md](docs/BeatLedger_データと設定.md)
- HTML 書き出し: [docs/BeatLedger_HTML書き出し仕様.md](docs/BeatLedger_HTML書き出し仕様.md)
- DOUBLE BATTLE の部門分け: [docs/DB部門分類.md](docs/DB部門分類.md)
- 公式サイトのスコア CSV との情報の違い: [docs/公式CSVとReflux_情報の違い.md](docs/公式CSVとReflux_情報の違い.md)
- 版ごとの変更: [CHANGELOG.md](CHANGELOG.md)

## 謝辞

beatmania IIDX という、長く遊び続けられる素晴らしいゲームを開発・運営し続けてくださっている株式会社コナミデジタルエンタテインメント様に、
心より感謝申し上げます（Beat Ledger は KONAMI とは関係のない非公式のツールです）。

Beat Ledger がつなぐ Reflux API Server は、olji 氏の [Reflux](https://github.com/olji/Reflux) をもとにしています。
INFINITAS の記録を読み取る Reflux を作成・公開してくださった olji 氏に、心より感謝申し上げます。

Beat Ledger relies on Reflux API Server, which is based on [Reflux](https://github.com/olji/Reflux) by olji.
Many thanks to olji for creating and publishing Reflux.

SP☆12 の難易度表として、[☆12参考表](https://iidx-sp12.github.io/)（地力／個人差）と [CPI](https://cpi.makecir.com/)（適正CPI）の評価を、
曲スコア一覧などのフォルダと列に利用させていただいています。難易度表を作成・公開し、評価を続けてくださっている各サイトの運営者の皆様と、
評価にご協力いただいている皆様に、心より感謝申し上げます。

評価の内容はそれぞれのサイトに帰属します。Beat Ledger は「難易度表...」のボタンを押したときにページを1回読むだけです。
HTML 書き出しには、出典（サイト名・リンク）と取り込んだ日付を付けて入れます（入れない表は「難易度表...」のチェックで選べます）。

## ライセンス

MIT（[LICENSE](LICENSE)）
