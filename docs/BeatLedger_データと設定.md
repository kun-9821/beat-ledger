# Beat Ledger のデータと設定

`BeatLedger.exe` の起動のしかた、データの置き場所、設定ファイル、プラグインの仕様。画面は [BeatLedger_GUI仕様.md](BeatLedger_GUI仕様.md)、静的 HTML の書き出しは [BeatLedger_HTML書き出し仕様.md](BeatLedger_HTML書き出し仕様.md)。

## 1. 起動とデータの置き場所

| 項目 | 内容 |
|---|---|
| 起動 | 引数なし → 画面。`--export-html` など → 画面を出さずに HTML を書き出す（HTML の仕様書の「実行のしかた」）。`--export-csv` → 画面を出さずに公式風CSV を書き出す（下）。プラグインが足したコマンド（3章）もある（`--help` に出る） |
| データの保存先 | `%LOCALAPPDATA%\BeatLedger`。exe の隣に `client.json` か `beat-ledger.db` があればそちら（持ち運び用）。起動時にステータスバーに表示。別のフォルダにするときは、ヘルプ →「データフォルダを変更...」（下） |
| `datafolder.txt` | データの保存先を別のフォルダにするときの指定（1行目にフォルダのパス。環境変数も使え、相対パスはこのファイルの場所から）。置き場所は exe の隣（持ち運び用のとき）か `%LOCALAPPDATA%\BeatLedger`。指定したフォルダが使えないとき（外付けのドライブが無いなど）は、画面なら既定のフォルダで起動するか聞き、コマンドラインは何もせずに終了コード 1 |
| `client.json` | 接続先と画面の設定（2章） |
| `beat-ledger.db` | SQLite。曲・譜面・自己ベスト・クリアレート・ライバル・プレー履歴・AC のスコア・フォルダ（スキーマは `ScoreDatabase.cs` の先頭） |
| `screenshots/` | リザルト画像のキャッシュ（Reflux API Server から取ったもの。Reflux API Server の同じ画像と大きさが違えば取り直す。拡張子を変えたもの（PNG を JPEG に変換したなど）はそのまま使う） |
| `music-alias.tsv` | AC の曲名の別名（同梱、exe の隣） |
| `music-alias.user.tsv` | 自分で足した別名（データの保存先） |
| `ac-different-charts.tsv` | AC比較で INF と AC で別の譜面として扱う譜面（同梱、exe の隣） |
| `ac-different-charts.user.tsv` | 上の一覧の自分の補正（データの保存先、AC比較の右クリックで書く） |
| `inf-csv-names.tsv` | 公式サイトの INFINITAS のスコア CSV が、ゲームと違う書き方をしている曲のタイトル・アーティスト（同梱、exe の隣。[GUI 仕様の 8章](BeatLedger_GUI仕様.md)） |
| `export-pb.log` | コマンドラインの書き出し（HTML・CSV）のログ |
| `html-analytics.html` | HTML 書き出しに入れる閲覧数の計測のコード（「HTMLエクスポート...」のウィンドウで書く。コマンドラインは `--analytics-file` で指したときだけ読む） |
| `logs\BeatLedger_yyyyMM.log` | 画面のときも含めたログ（月ごとのファイル、クライアントは消さない）。1行 = `日時 [出どころ] 内容`。ほかのサイトへのアクセス（難易度表の取り込み: URL・文字数・時間・失敗）、プラグインの読み込みの失敗・処理の失敗（出どころ `plugins`）、プラグインが書いたもの（出どころはプラグインの名前） |

### データフォルダの変更

ヘルプ →「データフォルダを変更...」でフォルダを選ぶと、`datafolder.txt` を書いて Beat Ledger を起動し直す（元のフォルダのデータは消さない）。

- 選んだフォルダにデータ（`client.json` か `beat-ledger.db`）が無いとき: 「今のデータをコピーして移る」（閉じたあとに今のデータフォルダの中身をコピー。持ち運び用のときは `client.json`・`beat-ledger.db`・`music-alias.user.tsv`・`ac-different-charts.user.tsv`・`export-pb.log`・`logs\`・`screenshots\`・`plugins\` の設定だけ。exe・dll はコピーしない。同じ名前のファイルがあれば残す）か「空のデータで始める」
- データがあるとき: そのデータで起動し直す（今のデータはコピーしない）
- 今のデータフォルダの中のフォルダは選べない。既定の場所（`datafolder.txt` を置く場所）を選ぶと `datafolder.txt` を消す
- コピーや `datafolder.txt` の書き込みに失敗したら、今のデータフォルダのまま起動し直す

### 公式風CSVの書き出し（コマンドライン）

```
BeatLedger.exe --export-csv [出力先フォルダ] [--no-sync] [--no-rivals]
```

- 自分（と、ゲームのライバル）のスコアを、KONAMI の公式サイトの INFINITAS のスコア CSV に似せた形式（公式風CSV）で書く（`C-xxxx-xxxx-xxxx_sp_score.csv` / `_dp_score.csv`。中身は [GUI 仕様の 8.3](BeatLedger_GUI仕様.md)）。同じ名前のファイルを上書きし、中身が変わらなければ書かない
- 出力先を省略すると `client.json` の `CsvExportDir`（画面から書き出したフォルダ）、それも無ければ `ドキュメント\BeatLedger\csv`
- 先に `client.json` の接続先の Reflux API Server から、曲・自己ベスト・クリアレート・ライバル・新しいプレーを取る（つながらなければ手元の DB のまま）。`--no-sync` で取らない
- `--no-rivals`: 自分の分だけ（省略時は `client.json` の `CsvExportRivals`）
- 終了コード: 0 = 成功、1 = 失敗、2 = 引数の誤り。ログは `export-pb.log`
- タスク スケジューラーで毎日実行し、出力先を Google Drive などの同期フォルダにすれば、公式サイトの CSV を読むツールに毎日のスコアを渡せる（公式サイトからのダウンロードはログインの手間がかかるため）

配布物を作って入れるときは `build-dist-*.bat` のあと `install-client.bat [フォルダ] [self-contained|framework-dependent]`（既定は `C:\BeatLedger`。起動中は入れられない）。

## 2. 設定ファイル（client.json）

| キー | 初期値 | 内容 |
|---|---|---|
| `Host` / `Port` / `ApiKey` | localhost / 8790 / 空 | Reflux API Server の接続先 |
| `PollIntervalMs` | 2000 | 状態を見る間隔（最小 500） |
| `AcNormalizeTitles` | false | AC の曲名を機械的に正規化しても照合する |
| `AcVersion` | null | AC比較で比べる AC のバージョン（null は最新） |
| `PbDanAboveAssist` | true | 段位Gクリアを ASSIST CLEAR の上に置く |
| `ShowDanClear` | false | 曲スコア一覧・統計・狙い目で段位Gクリアを FAILED と ASSIST CLEAR の間に出す |
| `FolderDjLevelLamp` | true | 曲スコア一覧のフォルダランプに DJ LEVEL も出す |
| `FolderLampAnimation` | true | 曲スコア一覧のフォルダランプを光らせる（FAILED・EXHARD・FC） |
| `ScoreBreakdownOpen` | true | 曲スコア一覧の「クリアランプ・DJ LEVEL の内訳」を開いておく |
| `ScoreBreakdownIncludeLocked` | false | 曲スコア一覧に未解禁（LOCKED・NOT DISPLAYED）の譜面も出す（一覧・フォルダの件数・内訳） |
| `ScoreBreakdownOneRow` | false | 曲スコア一覧の内訳のクリアランプと DJ LEVEL を左右に並べて1段で出す |
| `RivalStandingsOpen` | true | ライバル比較の勝敗表を開いておく（閉じると見出しの1行だけ） |
| `RivalBreakdownOpen` | true | ライバル比較の「クリアランプ・DJ LEVEL の内訳」（自分と比べる相手）を開いておく |
| `RivalBreakdownOneRow` | true | ライバル比較の内訳のクリアランプと DJ LEVEL を左右に並べる（それぞれ自分と比べる相手の2段） |
| `RivalTreeBarScore` | true | ライバル比較のツリーの帯を EX スコアの勝敗にする（false はクリアランプの勝敗） |
| `RivalFilterTarget` | `both` | ライバル比較の絞り込みの対象: `all`（全譜面）・`both`（両方プレー済み）・`theirs`（相手だけプレー済み） |
| `RivalFilterScore` / `RivalFilterClear` | なし | ライバル比較の絞り込みのスコア・クリアの勝敗: `win`・`lose`・`draw`（無ければ「すべて」） |
| `RivalFilterOr` | false | ライバル比較でスコアとクリアの両方を絞り込んだとき「または」にする（false は「かつ」） |
| `StatsBarsColor` | なし | 統計の帯グラフの色: `lamp`（クリアランプ）・`dj`（DJ LEVEL）・`pair`（両方（行ごと））・`split`（両方（上下））。無いときは `StatsBarsDjLevel` に従う |
| `StatsBarsDjLevel` | false | 以前の版の設定（統計の帯グラフを DJ LEVEL で塗る）。`StatsBarsColor` が無いときだけ使う |
| `StatsBarsByCount` | false | 統計の帯グラフの棒の長さを譜面数に合わせる（false はどの行も同じ長さ） |
| `StatsBarsReverse` | false | 統計の帯グラフの行を下から並べる（合計の行は最後のまま） |
| `StatsBarsLampColumns` | ASSIST・EASY・CLEAR・HARD・EXHARD の5つ | 統計の帯グラフ（クリアランプ）の右に出す割合（`["PLAYED", "ASSIST CLEAR", "EASY CLEAR", "CLEAR", "HARD CLEAR", "EXHARD CLEAR", "FULLCOMBO CLEAR"]` から） |
| `StatsBarsDjColumns` | ["B", "A", "AA", "AAA", "MAX-"] | 統計の帯グラフ（DJ LEVEL）の右に出す割合（`["PLAYED", "B", "A", "AA", "AAA", "MAX-", "MAX"]` から。B を足す前の初期値 ["A", "AA", "AAA", "MAX-"] のままなら、一度だけ B を足す（`StatsBarsDjHasB`）） |
| `StatsBarsNameWidth` / `StatsBarsCountWidth` / `StatsBarsShareWidth` | 0 | 統計の帯グラフの名前・譜面数・右の割合（1列）の列の幅（96 dpi の px、0 は文字に合わせる） |
| `PbShowBest` | true | 自己ベスト更新で、更新しなかった欄に自己ベストを併記（HTML の初期状態も） |
| `MaskRivalNames` | true | 画像の表示でライバルの DJ NAME を隠す |
| `PbHtmlExportDir` | null | HTML の書き出し先（前回のフォルダ。コマンドラインの省略時も） |
| `PbHtmlMaskRivalNames` | true | HTML の画像でライバルの DJ NAME を隠す（画面のチェックとは別） |
| `PbHtmlComments` | true | HTML の自己ベスト更新（とプレー履歴）に、プレーのコメントを出す |
| `HtmlExportSides` | ["SP", "DP", "DB"] | HTML に書き出す部門（「HTMLエクスポート...」のウィンドウで最後に選んだもの。コマンドラインは読まず、`--sides` を省くと全部門） |
| `HtmlAnalytics` | false | HTML 書き出しに閲覧数の計測のコード（`html-analytics.html`）を入れる（「HTMLエクスポート...」のウィンドウのチェック。コマンドラインは読まず、`--analytics-file` を省くと入れない） |
| `HtmlExportPlays` | false | HTML にプレー履歴タブを書き出す（「HTMLエクスポート...」のウィンドウで最後に選んだもの。コマンドラインの `--plays` / `--no-plays` を省いたときも） |
| `HtmlImageWidth` | 1920 | HTML のリザルト画像の幅（px。縮めるだけ、0 は撮ったまま）。変えても書き出し済みの画像はそのまま |
| `HtmlImageQuality` | 90 | HTML のリザルト画像の JPEG の品質（1〜100。0 は撮ったままの大きさ・形式＝PNG は PNG のまま）。変えても書き出し済みの画像はそのまま |
| `HtmlExportPlayImages` | true | HTML のプレー履歴タブに、自己ベスト更新でないプレーのリザルト画像も載せる（コマンドラインの `--play-images` / `--no-play-images` を省いたときも） |
| `HtmlExcludedTables` | [] | HTML 書き出しに入れない難易度表（`DifficultyTable.Key`。「難易度表...」の一覧のチェックを外したもの） |
| `CsvExportDir` | null | 公式風CSV の書き出し先（前回のフォルダ。コマンドラインの省略時も。null は `ドキュメント\BeatLedger\csv`） |
| `CsvExportRivals` | true | 公式風CSV に、ゲームのライバルの分も書く |
| `Targets` | （GUI 仕様の 3.4） | 狙い目の閾値（初期値は [GUI 仕様の 3.4 狙い目](BeatLedger_GUI仕様.md)） |
| `TargetAcVersion` | null | 狙い目の AC再現で比べる AC のバージョン（null は AC歴代自己ベスト＝取り込んだ全バージョンの一番良いもの） |
| `DjNames` | {} | INFINITAS ID → DJ NAME（Reflux API Server から覚えたもの） |
| `Profiles` | {} | INFINITAS ID → `{ PrefId, GradeSp, GradeDp }`（都道府県の番号と SP / DP の段位の番号。Reflux API Server から覚えたもの。プレイヤーの札と HTML の見出し用） |
| `Window` | null | 閉じたときのウィンドウの位置・大きさ（仮想画面の座標なのでディスプレイも。最大化していたときは元の大きさと `Maximized`）。null は初期の大きさで中央 |
| `Splitters` | {} | 各タブの仕切りの位置（画面上の場所 → 位置） |
| `ColumnWidths` | {} | 各表の列の幅（画面上の場所 → 見出し → 幅。初期値から変えたものだけ） |
| `ColumnLayouts` | {} | 表示設定で選んだ列（列の組 → `Order`（並び）・`Hidden`（隠す列））。今いない列の分も残す（[GUI 仕様の 10章](BeatLedger_GUI仕様.md)） |
| `ShortChartTypes` | なし | 「譜面」の列を1文字（B / N / H / A / L）で出すか、タブごと（`scores`・`compare`・`target`・`ac`）。無いタブは曲スコア一覧（`scores`）だけオフ、ほかはオン（以前の `ShortChartType` が true なら全部オン） |
| `ClearMarkStyle` | 1 | クリアマーク・クリアランプの列の書き方（0 = FULLCOMBO CLEAR、1 = FULLCOMBO、2 = FC） |
| `ExcelAllColumns` | false | Excel の書き出しで、隠している列も書く（書き出す前のウィンドウで選んだ方） |
| `ShowMastersTab` | false | マスタータブを出す（ゲームのデータの表を確かめるためのもので、スコアの管理には要らないので初期値はオフ。メニューの「表示」→「マスタータブを表示」で切り替える） |
| `MenuBarVisible` | true | メニューバーを出す（「表示」→「メニューバーを表示」。隠しているときは Alt キーか上の行の「≡」で一時的に出す） |
| `ShowDoubleBattle` | false | DOUBLE BATTLE を出す（[GUI 仕様の 7章](BeatLedger_GUI仕様.md)。DB はやらない人も多いので初期値はオフ） |

## 3. プラグイン

exe のフォルダの `plugins\*.dll` を起動時に読み込む（画面・コマンドラインとも。`Plugins.cs`）。読めなかった DLL は起動時のステータスバーに理由を出す。

- `BeatLedger.Plugins.IClientPlugin`（引数なしのコンストラクタを持つ public クラス）を実装し、クライアントの exe のアセンブリ（net9.0-windows）を参照してビルドする。Microsoft.Data.Sqlite などはクライアントのものを使う
- `IClientHost`（`ApiVersion` = 2）でできること: Reflux API Server の API の GET、クライアントの SQLite（同期・書き出しと順番に使う）、同期のたびの通知（Reflux API Server の `status.pluginRevisions` を見て取得する。データを変えたら true を返すと表示を更新する）、表示の更新の前の通知、曲スコア一覧の右端の列（DOUBLE BATTLE の一覧に出すかどうかも）と一覧の下の文、マスターの表、メニューの「ツール」の項目、ステータスバーの文。`ApiVersion` 2 から、分類ツリーのフォルダのグループ（ツリーを作るたびに DB から作る。SP・DP のどちらかだけにも出せる。フォルダの条件は本体のフォルダと同じく `v_chart` の列に対する SQL の式）と、ボタンなどでデータを変えたあとの表示の更新、メニューの「ツール」の「難易度表...」の一覧に並べる表（`DifficultyTable`: 名前・説明・今の取り込み・取り込みの処理。本体の ☆12参考表・CPI の後ろに並ぶ）。本体の `SongMatcher`（難易度表の曲名の照合）と `DifficultyTables`（取り込みの報告など）も使える。曲スコア一覧の列（`ScoreColumn`）は `ApiVersion` 2 から、Lv の右に置く（`NextToLevel`）ことと、一覧の譜面によって出すかどうかを決める（`ShownFor`。難易度表なら `DifficultyTables.ShownForRatedLevels` で「一覧の譜面がすべて表のレベルで、値のある譜面があるとき」）ことができる
- `ApiVersion` 2 では、使う予定がまだ無いものも含めて、次の差し込み口も用意してある

| 種類 | `IClientHost` | 呼ばれるとき・できること |
|---|---|---|
| 起動・終了 | `OnDatabaseOpened` | DB を開いた直後（画面・コマンドラインとも、ほかより先）。プラグインの表を作る・作り直す |
| | `OnClosing` | 画面を閉じるとき・コマンドラインの終わり（DB はまだ開いている） |
| | `OnConnectionChanged` | 「API接続」（true）・「切断」（false） |
| | `CurrentInfinitasId` | Reflux API Server が今読んでいるプレイヤー |
| 同期 | `SyncContext.NewPlays` | その同期で取ったプレー（`OnSync` の引数） |
| 画面 | `AddTab` | Reflux設定の前にタブを足す（画面を作るときに1回だけ作る） |
| | `AddChartMenuItem` | 曲スコア一覧・ライバル比較の右クリックメニューの項目（選んだ譜面、使えるかどうかも決められる） |
| | `AddPlayMenuItem` | プレー履歴・譜面ごとの履歴・自己ベスト更新の右クリックメニューの項目（選んだプレー） |
| | `AddPlayColumn` | プレー履歴（譜面ごとの履歴・Excel も）の右端の列。表示設定（[GUI 仕様の 10章](BeatLedger_GUI仕様.md)）で出し入れ・並べ替えできる |
| | `AddScoreColumn` | 曲スコア一覧・ライバル比較の列（`NextToLevel` で Lv の右、`ShownFor` で出す条件、`ShownNote` で表示設定の「表示の条件」に出す短い説明。無ければ「対象のフォルダのみ」、`HiddenByDefault` で表示設定の初期値をオフ）。表示設定で出し入れ・並べ替えできる |
| | `ShowChartPlays` | 譜面ごとのプレー履歴を開く |
| 書き出し | `OnHtmlExport` | HTML 書き出しのファイルを書いたあと（フォルダ・プレイヤー・DB の接続・ログ。書き出しが DB を使っている間なので `WithDatabaseAsync` は使わない） |
| コマンドライン | `AddCommand` | `BeatLedger.exe <名前> [引数]`（本体のコマンドの名前は使えない。DB は開いていて、Reflux API Server にはつながない。終了コードはプラグインが返す） |
| ログ | `Log` | `logs\BeatLedger_yyyyMM.log` にプラグインの名前付きで書く（ほかのサイトから何を取ったか、失敗など） |

- プラグインの設定は、データフォルダの `plugins\` に各プラグインが自分で持つ（`client.json` には入れない）
- HTML 書き出しにはプラグインの列・表・フォルダは入らない。フォルダは曲スコア一覧・統計・ライバル比較・AC比較のツリーで、本体のグループの後ろに出る
- 例外は難易度表（`AddDifficultyTable`）: `DifficultyTable.Key`（短い ID。キーが `Key + "."` で始まるフォルダのグループがその表のもの。グループには `DifficultyTable = true` を付ける）と `Columns`（`AddScoreColumn` にも渡した列）を持つ表は、HTML 書き出しの `data/tables.js` に列の値・フォルダ・出典が入る（「難易度表...」でチェックを外した表と、取り込んでいない表は入らない）
