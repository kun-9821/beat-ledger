# DOUBLE BATTLE の部門分類

DOUBLE BATTLE（DB）のプレーを、オプションの組み合わせでどの部門の自己ベストとして扱うかの表。
Reflux / Score Manager だけで管理する（ゲームは DB のスコアを保存しない）。2026-11-15 にユーザーが決めた。

## 部門

左右を入れ替えたものは同じ組み合わせとみなす。

| # | 部門 | 条件 |
|---|---|---|
| 1 | 皿有DB | AUTO SCRATCH なし（乱は問わない） |
| 2 | DBM系 | AUTO SCRATCH あり、片方でも固定（正規・MIRROR）。SYNC・SYMM も仮にここ |
| 3 | DBR系 | AUTO SCRATCH あり、両方 R-RANDOM 以上で、下の 4・5 以外 |
| 4 | DBHR | AUTO SCRATCH あり、両方 H-RANDOM |
| 5 | DBSR | AUTO SCRATCH あり、両方 S-RANDOM |

表示名は 2026-11-15 にユーザーが決めた（最初は AS-DB固定・AS-DBR… だった）。クライアントの内部のコードは DBSC・DBM・DBR・DBHR・DBSR（`RefluxScoreManager/DoubleBattle.cs`。画面の仕様は `ScoreManager_GUI仕様.md` の 9章）

AUTO SCRATCH ありの乱の組み合わせ（21通り）:

| 左 \ 右 | 正規 | MIR | RAN | R-RAN | S-RAN | H-RAN |
|---|---|---|---|---|---|---|
| 正規 | DBM | DBM | DBM | DBM | DBM | DBM |
| MIR | | DBM | DBM | DBM | DBM | DBM |
| RAN | | | DBR | DBR | DBR | DBR |
| R-RAN | | | | DBR | DBR | DBR |
| S-RAN | | | | | DBSR | （起きない） |
| H-RAN | | | | | | DBHR |

- S-RAN と H-RAN の組み合わせは起きない（H-RANDOM は左右共通のスイッチで、オンにすると S-RANDOM の側が H-RANDOM になる）
- SYNC（SYNCHRONIZE RANDOM）・SYMM（SYMMETRY RANDOM）は DB で選べる。考え方では DBR だが、左右が同じか対称だと見た目の難しさがかなり下がるので、仮に DBM系に入れる（ユーザーも迷っているところ。変えるかもしれない）
- AUTO SCRATCH は左右別々には付けられない

## クリアランプ

- AUTO SCRATCH は、DB ではアシスト扱いにしない（HARD CLEAR なども、そのまま認める）。ゲームは A-SCR のクリアを ASSIST CLEAR と出す（2026-11-04 の RAN/RAN・A-SCR・HARD）ので、クライアントがゲージ（コンボブレイク 0 なら FULLCOMBO）からランプを付け直す
- ミスカウントは、最後までプレーしたときの BAD + POOR（ゲームは DB のミスカウントを出さない。ユーザー指定 2026-11-15）
- AUTO SCRATCH 以外のアシスト（5KEYS・LEGACY NOTE・KEY ASSIST・ANY KEY）が付いていたら、部門は変えずにクリアを ASSIST CLEAR として扱う（FAILED はそのまま）

## メモリ上の値（実機で確認したもの）

- BATTLE: プレー設定 +0x28（1 = DB）
- H-RANDOM: プレー設定 +0x2C（1 = オン）。左右別ではなく全体のオン・オフで、オンにすると S-RANDOM の側が H-RANDOM になる（ユーザー談）。乱の種類（+0x00 / +0x14）は S-RANDOM（3）のまま。DP の両 H-RAN でも 2P 側の領域（+0x74）は 0 だった
- 左右の乱: 1P の `style`（+0x00）と `style2`（+0x14）と思われる。2P 側の領域（+0x48〜）の値は DB では画面のオプションと合わないことがあった
- SYNC: 左右とも乱の種類 5（`SYNCHRONIZE RANDOM`）で、API・記録にも正しく出た。SYMM: 左右とも 6（`SYMMETRY RANDOM`）で、同じく正しく出た（どちらも 2026-11-15、Back Into The Light SPA）
