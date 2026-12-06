# 10. Stage Sync System v3.0 リファクタリング計画書 v2（文書・システム・コード）

> **目的**: 機能追加と不具合修正の反復で蓄積した文書・システム構成（Prefab / Scene / Asset）・C# コードの冗長性を、**外部挙動を変えずに**計画的かつ安全に解消する。
> **改訂経緯**: v1 を Muse がレビューし、Neon（Gemini Web版）と議論して再構成した（2026-12-07）。主な変更は Phase 0（基準固定と安全網）の新設、文書正本化を最後へ移動、挙動変更を伴う項目の分離、完了条件の刷新。

---

## 0. 基準環境とベースライン（着手前に確定すること）

- **基準コミット**（2026-12-07 push確認済み）:
  - 対象ブランチ: `v2.0.1`
  - 基準コミット: `69051d8`（2026-12-07 00:48 JST "UI Bug Fix"）
  - v1 の棚卸し数値はこのコミットと一致することを確認済み（SSSCore 3,635行、StageSyncSystem_Editor 2,647行、SSSUIController 2,315行、PerformerUI 1,636行、docs 17ファイル＝計画書含む、`[UdonSynced]` Core 13個 / UI 16個）。行数は計測方法で±1程度ずれる。
- **環境**: Unity 2022.3.22f1 / VRChat Worlds SDK 3.10.5 / UdonSharp 1.x（基準固定時に再確認）。
- **ベースライン計測**（Phase 0 で記録）:
  - Udonプログラムサイズ（各 UdonBehaviour）
  - `[UdonSynced]` 変数リスト（型・推定バイト数）と `RequestSerialization()` 呼び出し箇所・頻度の見積もり
  - Prefab / Scene / 配布パッケージのサイズ
  - フレームスパイク実測（Runtime Verification Suite の既存計測を利用）

## 1. スコープ境界

### In-Scope（本計画でやる）
- 外部挙動を変えない構造整理（デッドコード・重複・Editor分割・Prefab/Scene健全化）
- 観測基盤（構造化ログ）とテスト整備（特性化テスト）
- 文書の整理と正本化

### Out-of-Scope（別計画「ネットワーク信頼性改修計画」で扱う）
以下は外部挙動（ネットワークプロトコル）を変える仕様変更・バグ修正であり、構造整理と混ぜると「リファクタで壊したのか仕様変更のバグか」が判別不能になるため分離する。
- 同期変数と NetworkCallable イベントの二重状態管理の SSOT 化
- `OnOwnershipTransferred` 実装（ロード待機中の Owner 離脱対応）
- 送信者認証（`NetworkCalling.CallingPlayer`）とレートリミット適正化（現行は全て上限100/秒）
- ビーコン二重同期の SSOT 化（UI と Core で Owner が別オブジェクトのため、SetOwner / RPC転送の設計を伴う）
- 遅延推定アルゴリズムの刷新（鮮度管理・離脱者掃除を含む）

## 2. 不変条件（Invariants）

`AGENTS.md` の技術的不変条件を厳守する。あわせて、監査で不足が指摘されたネットワーク不変条件を Phase 0 で `AGENTS.md` に追記する。

1. **SSSCore ゼロ・オーバーヘッド**: `Update()` / `LateUpdate()` / `FixedUpdate()` を持たない。
2. **UdonSharp 1.x 準拠**: `System.Linq`・`try`/`catch` 禁止、全 UdonSharpBehaviour に対応 `.asset` を保持、`partial class` 分割は原則回避、シリアライズ済みフィールド名を維持（変更時は互換手段を明記）。
3. **Editor 非破壊**: UI階層の自動生成・RectTransform/スタイル強制上書き禁止、ビルド時の `AddUdonSharpComponent` / `Instantiate` / `DestroyImmediate` 禁止。
4. **検証ゲート**: C# 編集後は `tools\verify_unity_compile.ps1` 終了コード0、自動テスト `0 Failed`。
5. **（Phase 0 で追記）ネットワーク不変条件**:
   - 状態遷移表（Idle → Loading → LoadedStandby → Playing → Idle、異常系の遷移先）
   - `[UdonSynced]` フィールドへの代入は Owner のみ（現行の例外箇所は一覧化し、別計画で解消するまで新規追加禁止）
   - 途中参加者・Owner離脱・同時押しの扱い
   - 仕様主張は公式ドキュメント（creators.vrchat.com）を一次資料とし、古いブログ等を根拠にしない。`AGENTS.md` 冒頭に Target SDK と Last Verified Commit を明記する。

## 3. 現状の定量的棚卸し

v1 の棚卸しを基準固定後に再計測して更新する（文書・コード上位4ファイルの集中・横断的重複・大容量アセット等の観点は v1 を維持）。
再計測時の注意:
- `[UdonSynced]` は個数だけでなく型・サイズ・送信頻度で評価する。
- 行数は現状把握の指標であり、削減目標にはしない（§7 参照）。

## 4. OSS アップグレード互換ポリシー（決定済み: v3.0）

2026-12-07 開発者判断: **v3.0 として破壊的変更を許容する。Prefab は配置し直し前提。**
- 許容する変更: Prefab階層・コンポーネント構成の変更、別 UdonBehaviour への分割、同期モード変更（例: `DirectionSwitch` Manual → None）、シリアライズ済みフィールド名の変更。
- 条件: 移行手順（旧Prefab撤去→新Prefab配置→再設定項目）と破壊的変更点をリリースノートに明記する。設定値の引き継ぎが手作業になる項目は一覧化する。
- それでも守るもの: 外部挙動（同期・演出結果）の等価性は §7 の完了条件で担保する。破壊的変更の許容は「配置・設定の互換」であって「挙動の互換」ではない。
- ネットワーク仕様変更（§1 Out-of-Scope）は v3.0 でも本計画に混ぜず、別計画で扱う。v3.0 の配置し直し前提は、別計画でのコンポーネント再編を容易にする。

## 5. フェーズ別計画（実施順）

### Phase 0: 基準固定と安全網（最優先）
1. 未push変更のコミット・push、基準コミット明記、棚卸し再計測、ベースライン計測（§0）。
2. 機能凍結の宣言（リファクタ期間中は新機能追加禁止。緊急バグ修正は別ブランチで切り分け）。
3. **構造化ログ導入**（ロジックは変えない）: イベント駆動の1行ログ `[SSS][T=<serverMs>][Me=<id>][Own=<ownerId>][Sess=<id>][Ev=<name>] key=val`。対象は状態遷移・RPC送受信・OnDeserialization・所有権変化・入退室・ロード成否・判定結果。Update内ログは出さない。ランタイム bool フラグで切替（`#if` による条件付きコンパイルは、define管理・検証マトリクス倍増・配布時の設定漏れのため採用しない。デバッグテレメトリ分離も同じ理由でフラグ方式または別コンポーネント化とする）。
4. **特性化テスト最小セット**:
   - シリアライズ互換スナップショット（EditMode）: 全Prefab/Sceneの UdonBehaviour についてフィールド名・型・参照 non-null を固定し、参照切れで即失敗させる。
   - 純粋ロジック単体テスト（EditMode）: 遅延計算・シーク誤差等、VRChat API非依存の計算関数を**実関数で**呼ぶ（テスト側複製ロジックの検証は廃止方向）。
   - 複数クライアント・スモークシナリオ: ①2人正常ロード→一斉発火、②ロード待機中のOwner離脱、③再生中のLate Join。ClientSim Net（LogicCuteGuy、2026-11-24作成の新しいプロジェクト）は別プロジェクトで小規模検証してから採用判断する。使えない場合は実機チェックリストで代替する。
5. `AGENTS.md` へネットワーク不変条件（§2-5）を追記。
6. 古い文書の `docs/archive/` 移動のみ先行可（内容の正本化は Phase 4）。

### Phase 1: 低リスク清掃＋Editor分割（Runtime挙動に触れない）
1. デッドコード削除（未使用 private メソッド等。再計測で再確認してから）。
2. カラーリテラル等の定数統一（小数ドリフト解消）。Runtime共通化は UdonSharp の static 制約とプログラム間通信コストを踏まえ、定数集約までに留める。
3. `StageSyncSystem_Editor.cs` の責務分割（Inspector本体 / 演出リスト同期 / UI結線 / ビルドパイプライン）と `SSSOptionalUISetup_Editor.cs` との共通化。Editor は標準C#のため partial class 利用可否も含め方式を決める。
4. 分割に伴い、自動テストのファイル名依存ソース文字列チェックを型・リフレクションベースへ移行し、`verify_unity_compile.ps1` の対象を追従させる。

### Phase 2: Prefab / Scene / アセット健全化（コード変更と別コミット）
1. `Main_YamaPlayer.unity` の不要 PrefabInstance オーバーライド Revert。
2. Prefab の LayoutElement 明示、レイヤー統一。
3. `Timing Test.playable`（約15.4MB）の肥大化原因調査と軽量化／配布分離の判断。
4. Debug Monitor / Runtime Test の開発専用境界の明確化。
- YAML差分がコードレビューを汚染しないよう、Phase 1/3 とは完全に別コミット・別PRとする。

### Phase 3: Runtime構造改善（挙動に触る改修。観測とテストが効く状態で）
1. `SSSUIController` / `SSSPerformerUIController` の重複整理（集約先と通信コストを評価してから）。
2. Runtime/Editor 間ユーティリティ（`CompareTransformHierarchy`、`IsProtectedSystemObject`）の契約テスト追加。共有できない構造であることを明記する。
3. `SSSCore` の内部粒度整理（動画プレイヤー別分岐の整理、コメント規約統一）。遅延計算の別コンポーネント分離は、Prefab参照互換と同期コスト、§4 の互換ポリシーを評価した上で判断する。
4. コライダー判定重複の整理検討。
- ビーコンSSOT化・同期モード変更は本Phaseに入れず、別計画へ（§1）。

### Phase 4: 文書正本化（最後）
1. `README.md` 最新化（パス・リンク・仕様記述）。
2. `docs/DOCUMENTATION.md` を正本として確定（構成・UI仕様・tools 追記）。
3. `docs/README.md` 索引作成、命名規則統一（リネームはリンク切れに注意し、索引で役割を明確化することを優先）。

## 6. 撤退・ロールバック基準
- シリアライズ互換テストが1件でも失敗したら、その変更は即 Revert して原因を切り分ける。
- Udonプログラムサイズ・ビルド時間がベースライン比で悪化（目安 +15%）したら、分割方針を見直す。
- 実機スモークで新規の状態不整合が出たら、Phase を進めず Phase 0 のログで真因を確定するまで凍結する。
- 1タスク1関心事。「症状（ログ行）→仮説→最小修正→検証方法」を宣言してから触る。シーン/Prefab変更とコード変更を同一コミットに混ぜない。

## 7. 完了条件（Definition of Done）
行数削減は目標にしない。以下をすべて満たすこと。
1. `tools\verify_unity_compile.ps1` 終了コード0（全項目PASS）。
2. シリアライズ互換テスト＋純粋ロジック単体テスト＋既存自動テストが `0 Failed`。
3. 複数クライアント・スモーク3シナリオ（§5 Phase 0-4）通過。ClientSim Net 不採用の場合は実機チェックリストで代替し、その旨を記録する。
4. 実機テストマトリクス（1人／2人／3人 × 正常系・Force発火・Owner離脱・Late Join・Stop）で構造化ログに異常なし。
5. 両シーン（YamaPlayer / iwaSync）で Play 動作確認と VRChat SDK ビルド成功。
6. `git diff` で意図しない Prefab/Scene 破壊が無いこと、§4 の互換ポリシーに反する変更が無いこと。
7. ベースラインとの比較（プログラムサイズ、同期変数、パッケージサイズ）を記録すること。

## 8. 別計画への申し送り（ネットワーク信頼性改修計画）
本計画完了後、Phase 0 の構造化ログで得た実機データをもとに以下を扱う。
- 二重状態管理の SSOT 化（状態遷移は Owner が同期変数で発行し、OnDeserialization は差分適用のみ）
- `OnOwnershipTransferred` 実装
- 送信者認証とレートリミット適正化
- ビーコン SSOT 化（Owner設計含む）
- 遅延推定の鮮度管理・離脱者掃除と、固定オフセットとのA/B比較
