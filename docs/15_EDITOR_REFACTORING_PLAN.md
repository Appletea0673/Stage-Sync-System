# 15. Stage Sync System Editor リファクタリング設計・計画書

> **目的**: 付属 Editor 機能の煩雑さを解消する。コンテキストの近いものをまとめ、不要なファイル生成 Editor を削除し、Editor 全体を「利用者向けセットアップ」と「開発者向けテスト・測定」に分離する。
> **作成**: 2026-12-07。基準は main `7e33a46` 時点の Editor コード（7ファイル・4,131行）。遅延最適化の実装で Editor が増えている場合は、着手前に棚卸しを更新すること。
> **前提**: v3.0 破壊的変更許容（Prefab 配置し直し前提）。ただし利用者向けメニュー名・Inspector 挙動の変更は移行手順に明記する。

---

## 1. 現状の棚卸し

| ファイル | 行数 | 役割 | 分類 |
| :--- | ---: | :--- | :--- |
| `StageSyncSystem_Editor.cs` | 2,647 | DirectionController Inspector、演出リスト同期、UI結線（メイン／ビーコン／Performer Portable／Manual Sort）、DirectionSW生成、ビルドプロセス、自動セットアップ、Rebindメニュー | 利用者＋開発者混在 |
| `SSSOptionalUISetup_Editor.cs` | 425 | URL Override UI の生成・デザインアップグレード（Opt-In メニュー2件） | 一回性マイグレーション |
| `SSSAutomatedTestRunner.cs` | 398 | 自動検証テスト、遅延シミュレーション、レポートウィンドウ | 開発者（テスト） |
| `SSSDelayDebugMonitor_Editor.cs` | 262 | 遅延デバッグモニタの自動配置・生成・削除 | 開発者（測定） |
| `SSSRuntimeVerificationSuite_Editor.cs` | 207 | ランタイム検証スイートの配置・生成 | 開発者（テスト） |
| `SSSVideoPlayerDefineManager.cs` | 132 | YamaPlayer／iwaSync 検出と Scripting Define 同期 | 利用者（基盤） |
| `SSSVrcSdkUploadRecovery_Editor.cs` | 60 | SDK パネル状態のリセット（Upload Canceled 対策） | 維持・復旧 |

メニューは `Tools/Stage Sync System/` 配下に9件が平置きされている（Rebind、URL Override追加、URL Overrideデザイン更新、自動検証、遅延シミュレーション、検証スイート配置、デバッグモニタ配置／削除、依存チェック、SDKパネルリセット）。

### 1.1 問題点

1. **コンテキスト混在**: `StageSyncSystem_Editor.cs` 1ファイルに Inspector 描画、UI結線、階層生成、ビルド時処理、自動セットアップ、メニューが同居し、3クラス（Editor 本体、BuildProcess、AutoSetup）が混在している。AIエージェントも人間も、読むべき範囲を切り分けられない。
2. **テスト機能の散在**: 自動検証・遅延シミュレーション（`SSSAutomatedTestRunner`）、ランタイム検証（Runtime Test）、遅延測定（Debug Monitor）が別々の場所・別々の配置手順・別々のレポート形式で存在する。
3. **重複実装**:
   - UdonSharp プログラムアセットの生成・修復（`EnsureProgramAssetReady` 相当）が3ファイルに重複している。
   - UI階層の生成コード（Canvas／Text／Button の組み立て）が Debug Monitor、Runtime Verification、Optional UI、DirectionSW 生成に散在している。
   - SerializedObject への代入・参照解決・イベント結線のヘルパーが `StageSyncSystem_Editor.cs` 内に閉じており、他 Editor から再利用できない。
4. **ファイル生成 Editor の存在意義**: プログラムアセットは `.asset` として同梱済みなのに、Editor が実行時に生成・修復する経路が残っている。UI階層生成も、Prefab 化すれば生成コード自体が不要になるものがある。
5. **`InitializeOnLoad` の副作用**: Define 同期、SDK復旧、検証スイート／デバッグモニタの自動配置、Performer Portable UI 自動セットアップなど、ロード時に走る処理が5系統ある。何がいつシーンやプロジェクト設定を変更するのか追跡しにくい。
6. **一回性マイグレーションの残留**: URL Override バーのデザインアップグレードのような、一度実行すれば役目を終える Editor がメニューに残り続ける。

---

## 2. 設計方針

### 2.1 分類軸

Editor 機能を以下の4分類に分け、フォルダ・メニュー・配布範囲を分離する。

| 分類 | 対象 | 配布 |
| :--- | :--- | :--- |
| **Setup**（利用者向け） | Inspector、UI結線、Define管理、Rebind | 配布する |
| **Build**（ビルド時） | ビルドプロセス、アップロード前チェック | 配布する |
| **Test / Measurement**（開発者向け） | 自動検証、シミュレーション、ランタイム検証、遅延測定 | 開発用として分離。配布パッケージから除外可能にする |
| **Maintenance**（維持・復旧） | SDKパネルリセット等 | 配布するがメニューは奥に置く |

### 2.2 原則

1. **生成より同梱**: ファイルや階層を Editor コードで生成する代わりに、Prefab／アセットとして同梱し、Editor は配置と結線だけを行う。生成コードは削除候補の第一順位。
2. **一回性は消す**: マイグレーション Editor は対象バージョンの移行が終わったら削除する。残す場合は「いつ消すか」をコード内コメントと本計画に明記する。
3. **ロード時副作用の最小化**: `InitializeOnLoad` は Define 同期のような冪等で軽い処理に限り、シーン変更を伴う自動配置は明示メニュー実行に寄せる。
4. **共通基盤の抽出**: プログラムアセット確認、SerializedObject 代入、UIイベント結線、階層探索を共有ユーティリティに集約し、全 Editor がそれを使う。
5. **メニューは分類で階層化**: `Tools/Stage Sync System/Setup/...`、`.../Test/...` のように分け、利用者が触るものと開発者専用を混ぜない。

---

## 3. 目標構成

```
Editor/
  Setup/
    DirectionControllerEditor.cs      … Inspector描画のみ
    DirectionListSync.cs              … 演出リスト同期・並び替え
    UiWiring.cs                       … メインUI／ビーコンUI結線
    PerformerPortableUiWiring.cs      … Performer Portable UI結線
    ManualSortWiring.cs               … Manual Sort結線
    VideoPlayerDefineManager.cs       … Define同期（現行維持）
    RebindMenu.cs                     … Rebindメニュー
  Build/
    StageSyncBuildProcess.cs          … IProcessSceneWithReport
  Shared/
    ProgramAssetUtility.cs            … プログラムアセット確認（3重複を一本化）
    SerializedAssignUtility.cs        … 代入・参照解決
    UiEventWiringUtility.cs           … Button/Toggle/Slider結線
    HierarchyFindUtility.cs           … 階層探索
  Maintenance/
    VrcSdkUploadRecovery.cs           … 現行維持、メニュー位置のみ変更
Test/
  Editor/
    AutomatedVerificationTests.cs     … 現行テストランナーの検証部
    DelaySimulation.cs                … 遅延シミュレーション（v2仕様で作り直し）
    ReportWindow.cs                   … 共通レポートウィンドウ
    RuntimeVerificationSetup.cs       … 検証スイート配置
    DelayMeasurementSetup.cs          … 遅延測定配置（Debug Monitor後継）
  Runtime/                            … 検証スイート・測定モニタ本体
```

- asmdef の導入は任意。導入する場合は Setup／Build／Shared と Test を別アセンブリにし、Test 側が配布物から外せる形にする。導入しない場合もフォルダ分離だけで配布除外は可能。
- クラス名・ファイル名の変更時は `.meta` の GUID を維持し、参照切れを防ぐ。移動は Unity Editor 上で行うか、`.meta` ごと移動する。

---

## 4. 削除・統合の判定

### 4.1 削除候補

| 対象 | 理由 | 代替 |
| :--- | :--- | :--- |
| `SSSOptionalUISetup_Editor` のデザインアップグレード | 一回性マイグレーション。v3.0 で Prefab 配置し直し前提なら不要 | URL Override UI を Prefab に含める |
| `SSSOptionalUISetup_Editor` の UI生成 | 階層生成コード425行の大部分 | Prefab 同梱＋結線のみ |
| プログラムアセット生成・修復（3箇所） | `.asset` 同梱済み。生成経路は事故時の保険だが、重複と副作用の元 | 同梱アセットの存在チェックと、欠落時の明示的エラーメッセージ。修復は手動メニュー1件に集約 |
| Debug Monitor／Runtime Verification の Canvas 生成 | 階層生成コードの重複 | 測定・検証用 Prefab を同梱し、配置のみ行う |
| DirectionSW のテンプレート生成（`CreateDefaultSortItemTemplate` 等） | 生成コード | テンプレート Prefab 同梱 |

削除判定の基準: 「同梱アセット／Prefab で置き換えられるか」「一回性か」「直近のリリースで実際に使われたか」の3点。判断に迷うものは削除せず Test 分類へ移し、次回リリースで使用実績を見て決める。

### 4.2 統合候補

- テスト系3系統（自動検証、ランタイム検証、遅延測定）を `Test/` 配下に集約し、配置手順・レポート形式・ログ接頭辞を統一する。遅延最適化計画（11番）の測定システムはこの統合先に実装する。
- `InitializeOnLoad` 自動配置（検証スイート、デバッグモニタ、Performer Portable UI）は、明示メニュー＋「自動配置する」設定トグルに置き換える。

### 4.3 維持するもの

- Define 管理（利用者環境の差異吸収に必須）。
- SDK パネルリセット（小さい・独立・困ったときに効く。メニュー位置だけ奥へ）。
- Rebind（レイアウトを壊さず結線だけ直す利用者向け機能として価値がある）。

---

## 5. 実施計画

### Phase 0: 棚卸しの更新と安全網
- 遅延最適化実装後の Editor 一覧で §1 を更新し、基準コミットを固定する。
- 現行メニュー9件の動作確認リストを作る（実行前後のシーン差分が分かる形）。
- `verify_unity_compile.ps1` と自動テストが通る状態を基準にする。

### Phase 1: 共通基盤の抽出（挙動不変）
- `Shared/` ユーティリティ4種を切り出し、既存 Editor から呼ぶ形に置換する。
- プログラムアセット確認の3重複を一本化する。
- この段階ではメニュー名・挙動を一切変えない。

### Phase 2: テスト系の集約
- 自動検証・シミュレーション・ランタイム検証・遅延測定を `Test/` 配下へ移動し、レポートウィンドウとログ形式を統一する。
- メニューを `Tools/Stage Sync System/Test/...` 配下へ移す。
- 遅延シミュレーションは11番計画の v2 仕様で作り直す（この段階か、遅延最適化側の都合で後ろ倒し可）。

### Phase 3: 生成 Editor の削除と Prefab 化
- URL Override UI、測定／検証 Canvas、DirectionSW テンプレートを Prefab 化し、生成コードを削除する。
- プログラムアセット生成を存在チェック＋手動修復メニューに置き換える。
- 一回性マイグレーション Editor を削除する。

### Phase 4: Setup の分割とメニュー再編
- `StageSyncSystem_Editor.cs` を Inspector／演出リスト同期／UI結線／Build の4系統に分割する。
- `InitializeOnLoad` の副作用を監査し、シーン変更を伴うものを明示実行化する。
- メニューを Setup／Test／Maintenance で階層化し、利用者向けドキュメントの手順を追従させる。

### Phase 5: 配布境界の確定
- Test 分類を配布パッケージから除外できる形（フォルダ分離 or asmdef）にし、除外した状態で利用者向け機能が完結することを確認する。
- 削除した Editor・変更したメニューをリリースノートの移行手順に明記する。

---

## 6. 完了条件

1. Editor コードが Setup／Build／Shared／Test／Maintenance の分類で配置され、1ファイルが単一コンテキストに収まる（目安: 最大ファイル 800行以下）。
2. ファイル／階層生成 Editor が削除され、同梱 Prefab／アセット＋結線に置き換わっている。残す生成処理には理由が明記されている。
3. テスト系が `Test/` 配下に集約され、配置手順とレポート形式が統一されている。
4. `InitializeOnLoad` の副作用一覧が文書化され、シーン変更を伴う自動処理が明示実行化されている（または設定で無効化できる）。
5. `verify_unity_compile.ps1` 終了コード0、自動テスト 0 Failed、両シーンで Inspector 表示・Rebind・ビルドが従来通り動く。
6. メニュー変更と削除項目が移行手順に明記されている。

---

## 7. リスクと注意点

- **`.meta` GUID**: ファイル移動・リネームで GUID が変わると Prefab／Scene の参照が切れる。移動は `.meta` ごと行い、移動後に両シーンを開いて参照切れがないことを確認する。
- **ビルドプロセスの分離**: `IProcessSceneWithReport` は実行順序に依存する処理を含みうる。分割時に `callbackOrder` と処理順を変えない。
- **Define 管理との相互作用**: Editor 分割で `#if SSS_YAMAPLAYER` 等の分岐が増減しないよう、条件コンパイルの範囲を維持する。
- **利用者の手癖**: メニュー位置の変更は利用者の手順書・動画と食い違う。v3.0 の移行手順で新旧対応表を出す。
- **遅延最適化との競合**: 測定システム（11番計画）の実装が Editor に触れるため、Phase 2 の集約先を先に決めてから測定側を実装すると二度手間が減る。


---

## 8. 実施結果（v3.0 完了記録）

- 計画 Phase 0〜5 を完了。全 Editor ファイルは 520 行以下（最大 `DirectionControllerEditor.cs` 520 行）に収まり、`v3.0/Editor/` と `Test/` の配布境界分離（`verify_unity_compile.ps1` Layer 2h）および 14 項目全パスを確認済み。
- メニュー新旧対応表・`InitializeOnLoad` 監査・配布除外手順は [16_EDITOR_REFACTORING_MIGRATION_AND_TEST_CHECKLIST.md](16_EDITOR_REFACTORING_MIGRATION_AND_TEST_CHECKLIST.md) を参照。
