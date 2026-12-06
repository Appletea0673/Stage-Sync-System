# 10. Stage Sync System v2.0.1 リファクタリング計画書（文書・システム・コード）

> **目的**: 機能追加（Load/Play 分離、3-Beacon 遅延計算、Performer Portable UI、Runtime Manual Sort、UnityVideoPlayer フォールバック、URL Override UI 等）と不具合修正の反復によって蓄積した、**文書・システム構成（Prefab / Scene / Asset）・C# コード**の冗長性を計画的かつ安全に解消する。

---

## 1. リファクタリングの基本方針と不変条件（Invariants）

本計画のすべてのフェーズにおいて、`AGENTS.md` で定められた以下の技術的不変条件を厳守する。

1. **`SSSCore.cs` のゼロ・オーバーヘッド維持**:
   - `Update()`、`LateUpdate()`、`FixedUpdate()` を一切持たない（イベント駆動 + 自己停止型ポーリングのみ）。
2. **UdonSharp 1.x 準拠**:
   - `using System.Linq;` および `try`/`catch` を使用しない。
   - すべての `UdonSharpBehaviour` `.cs` ファイルに対応する `.asset`（`UdonSharpProgramAsset`）を保持する。
   - `UdonSharpBehaviour` での `partial class` 分割は原則避け、シリアライズ済みフィールド名（Prefab / Scene 参照）を維持する（変更時は `[FormerlySerializedAs]` 等で互換性を担保）。
3. **Editor 拡張の非破壊ポリシー**:
   - `StageSyncSystem_Editor.cs` 系は UI 階層の自動生成や `RectTransform`・スタイルの強制上書きを行わない。
   - `BuildPipeline.isBuildingPlayer == true` のビルド時に `AddUdonSharpComponent`、`Instantiate`、`DestroyImmediate` を実行しない。
4. **検証ゲート（Verify-Before-Report）**:
   - C# 編集後は必ず `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` を実行し、終了コード `0`（全項目 PASS）を確認する。
   - Unity エディタ上で `Tools > Stage Sync System > Run Automated Verification Tests`（`SSSAutomatedTestRunner`）が `0 Failed` であることを確認する。

---

## 2. 現状の定量的棚卸し（インベントリ）

### 2.1 文書（`docs/` 16 ファイル + `README.md` + `AGENTS.md`）

| 対象 | 行数 | 現状の課題・冗長性 |
| :--- | ---: | :--- |
| `README.md` | 150 | 旧 `v2.0/` パス表記、`DOCUMENTATION.md` へのリンク切れ（正しくは `docs/DOCUMENTATION.md`）、旧仕様記述（毎フレーム Timeline 監視、再生開始直後 Ping、Editor UI 自動生成）が残存。 |
| `docs/00_MANUAL_TEST_CHECKLIST_TEMPLATE.md` | 43 | 別プロジェクト名（`V.I.S.I.O.N. Orchestrator v1.0` / `VisionOrchestrator.Editor.Tests`）のテンプレート文言が残存。 |
| `docs/DOCUMENTATION.md` | 121 | 最新アーキテクチャの正本だが、§1.2 に `SSSOptionalUISetup_Editor.cs` / `SSSVrcSdkUploadRecovery_Editor.cs` が未記載。§4 に URL Override / UnityVideoPlayer Fallback UI の詳細が不足。 |
| `docs/No.1`〜`No.4`（4 ファイル） | 計 348 | `No.1_v2.0.1 Manual Test Checklist.md` など旧命名規則（スペース含み）で、`05`〜`09` の `NN_UPPER_SNAKE_CASE.md` 規則と不統一。 |
| `docs/ai.md` (102L) vs `06_UNITY_ERROR_DETECTION_AND_PREVENTION_REPORT.md` (75L) | 計 177 | Unity エラー見過ごし対策の調査内容が重複。 |
| `docs/pypydance_sync_system_report.md` (124L) vs `v2.0.1 Sync Architecture Improvements (PyPyDance Analysis).md` (117L) | 計 241 | PyPyDance 分析と改善案が 2 ファイルに分散し、無番号ファイルとして混在。 |

### 2.2 コード（全 23 C# ファイル / 計 12,175 行）

上位 4 ファイルだけで **10,235 行（全体の 84.1%）** を占めるモノリス構造となっている。

| 区分 | ファイル | 行数 | 主な冗長・肥大化要因 |
| :--- | :--- | ---: | :--- |
| **Runtime** | `v2.0.1/Script/SSSCore.cs` | 3,636 | `#region Debug Telemetry Accessors (Removable after testing)`（L517–791 / **275 行**）が本番コードに常駐。`SyncTimelineToVideoNow()` が未使用。13 個の `[UdonSynced]` 変数。 |
| **Editor** | `v2.0.1/Editor/StageSyncSystem_Editor.cs` | 2,648 | 3 クラス（`StageSyncSystem_Editor`, `StageSyncSystemBuildProcess`, `SSSPerformerPortableUI_AutoSetup`）が 1 ファイルに混在。`AssignObjectArray()` が未使用。 |
| **Runtime** | `v2.0.1/Script/SSSUIController.cs` | 2,315 | 16 個の `[UdonSynced]` 変数（`_syncedBeaconId0..2` は `SSSCore._beaconPlayerId0..2` と二重同期）。`_urlOverrideStatusBadgeBg` がバッジ色操作廃止により未使用。 |
| **Runtime** | `v2.0.1/Script/SSSPerformerUIController.cs` | 1,636 | `SSSUIController.cs` と類似のメソッド（`UpdateSlideSwitchVisual`, `FindSender`, `GetDirectionCount`, `OnForceLaunchToggleChanged`）を重複実装。 |
| **Runtime** | `v2.0.1/Script/SSSRuntimeManualSorter.cs` | 689 | 比較的独立しているが、カラー定数やレイアウト補助が他 UI スクリプトと分散。 |
| **Editor** | `v2.0.1/Editor/SSSOptionalUISetup_Editor.cs` | 425 | `StageSyncSystem_Editor.cs` と一部の UI 結線・フォント/スプライト取得処理が重複。 |
| **Editor** | `v2.0.1/Editor/SSSAutomatedTestRunner.cs` | 398 | 回帰テスト追加に伴い肥大化傾向（今後のテスト整理対象）。 |
| **Debug/Test** | `Debug Monitor/` (2 ファイル) + `Runtime Test/` (2 ファイル) | 計 982 | `v2.0.1/` 外に併設され、`SSSCore.cs` のテスト用テレメトリに依存。 |
| **Small/Bridge** | その他 12 ファイル (`DirectionSwitch.cs`, `PerformerChecker.cs`, `SSSYamaBridge.cs`, `SSSIwaSyncBridge.cs` 等) | 計 1,046 | `DirectionSwitch.cs`（21L）は `[UdonSynced]` 変数 0 件にもかかわらず `BehaviourSyncMode.Manual` 指定。 |

**横断的重複**:
- `new Color(...)` リテラルの直書きが各所に散在（紫 `4x`、緑 `4x`、赤 `3x`、オレンジ `0.902f` と `0.9019608f` の微差ドリフト等）。
- `CompareTransformHierarchy`（`SSSUIController.cs` / `StageSyncSystem_Editor.cs`）および `IsProtectedSystemObject`（`SSSCore.cs` / `StageSyncSystem_Editor.cs`）が Runtime / Editor 間で二重定義。
- `IsLocalPlayerInsideCollider` が `SSSPerformerProximityChecker.cs` と `UIOperatorChecker.cs` で重複。

### 2.3 システム・アセット・シーン

| 対象 | サイズ / 規模 | 現状の課題 |
| :--- | ---: | :--- |
| `v2.0.1/Demo Direction/Timing Test/TimeLine and Animation/Timing Test.playable` | 15,373.4 KB (約 15.4 MB) | パッケージ容量の 80% 以上を占める巨大アセット。 |
| `v2.0.1/Stage Sync System.prefab` | 1,379.4 KB (42,118 行) | `Delay Calculation` 配下で `Layer 0` / `Layer 13` が混在。`BeaconAssignmentSection > Slot / PlayerList` の多段 `VerticalLayoutGroup` に `LayoutElement` が未設定。 |
| `Assets/Scenes/Main_YamaPlayer.unity` | PrefabInstance 差分 226 KB | LayoutGroup 駆動 RectTransform に対する古い `m_SizeDelta = (0, 0)` オーバーライドが残存し、UI 潰れの温床になっている。 |

---

## 3. フェーズ別リファクタリング計画

### Phase 1: 文書リファクタリング（優先度: 高 / リスク: 極低）

1. **テンプレートの修正**:
   - `docs/00_MANUAL_TEST_CHECKLIST_TEMPLATE.md` の `V.I.S.I.O.N. Orchestrator v1.0` 残骸を `Stage Sync System v2.0.1` / `SSSAutomatedTestRunner` 基準へ修正する。
2. **`README.md` の v2.0.1 最新化**:
   - `v2.0/` パスを `v2.0.1/` へ更新し、`DOCUMENTATION.md` リンクを `docs/DOCUMENTATION.md` へ修正する。
   - Zero-Overhead 仕様（`Update()` 不在、再生中 Ping 停止）、非破壊 Editor 仕様、最新ファイル構成を反映する。
3. **`docs/DOCUMENTATION.md` の正本（Single Source of Truth）化**:
   - §1.2 に `SSSOptionalUISetup_Editor.cs`、`SSSVrcSdkUploadRecovery_Editor.cs`、`tools/` を追記する。
   - §4 に URL Override UI・UnityVideoPlayer Fallback UI・Beacon Assignment UI の仕様を追記する。
4. **`docs/` の整理**:
   - 完了済みチェックリスト（`No.1`〜`No.4`、`05`〜`09`）および過去調査メモ（`ai.md`, `pypydance_sync_system_report.md`, `v2.0.1 ...`）を `docs/archive/` へ整理するか、`docs/README.md` に一覧索引を作成して役割を明確化する。

---

### Phase 2: デッドコード・重複定数・不要同期の削減（優先度: 高 / リスク: 低）

1. **デッドコード削除**:
   - `SSSCore.cs` の未使用 private メソッド `SyncTimelineToVideoNow()` を削除。
   - `StageSyncSystem_Editor.cs` の未使用 private メソッド `AssignObjectArray()` を削除。
2. **未使用フィールド・同期モードの適正化**:
   - `SSSUIController.cs` の `_urlOverrideStatusBadgeBg`（バッジ色操作廃止に伴う未使用フィールド）を整理（削除する場合は `StageSyncSystem_Editor.cs` / `SSSOptionalUISetup_Editor.cs` の結線コードも同時に整理）。
   - `DirectionSwitch.cs` の `[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]` を `BehaviourSyncMode.None` へ変更。
3. **重複カラー定数の統一**:
   - UI テーマカラー（紫・緑・赤・オレンジ・無効グレー等）を `SSSUIController` / `SSSOptionalUISetup_Editor` 内の定数・プロパティへ集約し、小数誤差ドリフト（`0.902f` vs `0.9019608f`）を解消する。
4. **重複 `[UdonSynced]` 状態の整理**:
   - `SSSCore._beaconPlayerId0..2` と `SSSUIController._syncedBeaconId0..2` の二重同期構造を見直し、Single Source of Truth 化によって同期帯域とオーナー競合リスクを削減する。
5. **デバッグ用テレメトリの条件付きコンパイル化**:
   - `SSSCore.cs` L517–791 の `#region Debug Telemetry Accessors (Removable after testing)`（275 行）を `#if SSS_DEBUG_TELEMETRY` で囲み、通常ビルド時の Udon バイナリ肥大・メモリ消費を削減する。

---

### Phase 3: Editor 拡張コードの責務分割（優先度: 高 / リスク: 低〜中）

Editor スクリプトは標準 C# であり UdonSharp 1.x の制約を受けないため、機能単位の分割を安全に実施できる。

1. **`StageSyncSystem_Editor.cs`（2,648 行）の 4 ファイル分割**:
   - `StageSyncSystem_Editor.cs`: Inspector GUI 本体（`OnInspectorGUI`, `ReorderableList`, 連携ステータス描画）
   - `SSSEditor_DirectionSync.cs`: 演出リスト同期、各種ソート比較器、`DirectionSW` バインド
   - `SSSEditor_UIBinding.cs`: `SetupUIController`, `SetupPerformerPortableUI`, `SetupRuntimeManualSorter`, `SetupBeaconAssignmentUI`, `SetupOptionalUrlOverrideUI`、および共通ヘルパー（`ResolveRef`, `Configure*ForUdon`, `FindDescendantByName`）
   - `SSSEditor_BuildPipeline.cs`: `StageSyncSystemBuildProcess`（`IProcessSceneWithReport`）および `SSSPerformerPortableUI_AutoSetup`（`RebindUIReferencesMenu`）
2. **`SSSOptionalUISetup_Editor.cs` との共通化**:
   - 重複している UI 結線・リソース取得処理を `SSSEditor_UIBinding.cs` の内部ヘルパーへ統合する。
3. **検証スクリプトの追従**:
   - `tools/verify_unity_compile.ps1` の Layer 2f/2g 静的チェックが分割後の `SSSEditor_*.cs` も対象に含めるよう更新する。

---

### Phase 4: Runtime コードの重複排除と責務整理（優先度: 中 / リスク: 中〜高）

UdonSharp 1.x の制約（`partial class` 非推奨、Udon プログラム間通信コスト、シーン/Prefab シリアライズ互換）を踏まえ、段階的に実施する。

1. **`SSSUIController.cs` と `SSSPerformerUIController.cs` の重複整理**:
   - `UpdateSlideSwitchVisual`, `FindSender`, `GetDirectionCount`, `OnForceLaunchToggleChanged` 等の共通ロジック・ステータス色参照について、重複を最小化（または `SSSUIController` 側への集約）する。
2. **Runtime / Editor 間の仕様ドリフト防止**:
   - `CompareTransformHierarchy` および `IsProtectedSystemObject` について、両者の一致を保証する静的契約テストを `SSSAutomatedTestRunner.cs` に追加する。
3. **`SSSCore.cs`（3,636 行）の段階的整理**:
   - **Step 4a（推奨・低リスク）**: Phase 2 のデバッグテレメトリ分離（-275 行）に加え、動画プレイヤー別分岐（YamaPlayer / iwaSync3 / UnityVideoPlayer）の内部メソッド粒度を整理し、コメント規約を統一する。
   - **Step 4b（将来検討・高リスク）**: 遅延計算ロジック（L2234–2820、約 586 行）の `SSSLatencyController` 分離は、Prefab 参照互換とネットワーク同期コスト（単一オブジェクト同期の利点）を比較評価した上で判断する。
4. **コライダー判定の共通化検討**:
   - `SSSPerformerProximityChecker.cs` と `UIOperatorChecker.cs` の `IsLocalPlayerInsideCollider` 重複の整理を検討する。

---

### Phase 5: システム・Prefab・Scene・アセットの健全化（優先度: 中 / リスク: 中）

1. **`Main_YamaPlayer.unity` の PrefabInstance オーバーライド整理**:
   - `Stage Sync System` PrefabInstance に蓄積した 226 KB のオーバーライドから、LayoutGroup 駆動 RectTransform の不要な `m_SizeDelta = (0, 0)` オーバーライドを Revert し、UI 潰れの再発を防ぐ。
2. **`Stage Sync System.prefab` の UI 構造健全化**:
   - `Delay Calculation > BeaconAssignmentSection > Slot / PlayerList` に `LayoutElement`（`minHeight` / `preferredHeight`）を明示設定し、多段 `VerticalLayoutGroup` での高さ 0 潰れを構造的に根絶する。
   - `Delay Calculation` 配下の混在レイヤー（`Layer 0` / `Layer 13`）を統一する。
3. **大容量アセット・開発専用ツールの境界整理**:
   - `Timing Test.playable`（15.4 MB）の肥大化原因（不要キーフレーム等）を調査し、軽量化または配布パッケージからの分離を検討する。
   - `Debug Monitor/` および `Runtime Test/` を開発専用ツールとして配布構成から切り離せる境界を明確化する。

---

## 4. 推奨実施スケジュール（ロードマップ）

| Phase | 対象 | 期待効果 | リスク | 検証ゲート |
| :---: | :--- | :--- | :---: | :--- |
| **Phase 1** | 文書 (`docs/`, `README.md`) | 正本の明確化・陳腐化解消 | 極低 | 目視レビュー・リンク確認 |
| **Phase 2** | デッドコード・定数・`[UdonSynced]`・デバッグ分離 | 保守性向上・Udon 負荷/容量削減 | 低 | `verify_unity_compile.ps1` + 自動テスト |
| **Phase 3** | `StageSyncSystem_Editor.cs` 分割 | Editor 保守性・可読性の大幅向上 | 低〜中 | `verify_unity_compile.ps1` + Rebind 確認 |
| **Phase 5** | Prefab / Scene / Asset 健全化 | UI 潰れ根絶・パッケージ軽量化 | 中 | Play モード確認 + VRChat SDK ビルド |
| **Phase 4** | Runtime 重複排除・`SSSCore` 整理 | 長期保守性向上 | 中〜高 | 全自動テスト + 手動テストチェックリスト |

---

## 5. 完了条件（Definition of Done）

1. `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` が終了コード `0`（全項目 PASS）で完了すること。
2. Unity メニュー `Tools > Stage Sync System > Run Automated Verification Tests` が **`0 Failed`** で完了すること。
3. `Main_YamaPlayer.unity` および `Main_IwaSync.unity` の双方で Play モード動作確認および VRChat SDK ビルドがエラーなく完了すること。
4. `git diff` により、意図しない Prefab / Scene の破壊的変更が含まれていないことを確認すること。
