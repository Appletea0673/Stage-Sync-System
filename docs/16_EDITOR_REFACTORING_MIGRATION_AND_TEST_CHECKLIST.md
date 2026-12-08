# 16. Stage Sync System v3.0 Editor リファクタリング移行手順 & 手動テストチェックリスト

本チェックリストは、[15_EDITOR_REFACTORING_PLAN.md](15_EDITOR_REFACTORING_PLAN.md) に基づく Editor 再編（Setup / Build / Shared / Maintenance / Test 分離）の移行手順と動作確認用リストです。

---

## 1. メニュー新旧対応表（v3.0 移行ガイド）

| 旧メニュー (`Tools/Stage Sync System/...`) | 新メニュー (`Tools/Stage Sync System/...`) | 備考 |
| :--- | :--- | :--- |
| `Rebind UI References (No Layout Changes)` | `Setup/Rebind UI References (No Layout Changes)` | 機能不変 |
| `Check Video Player Dependencies` | `Setup/Check Video Player Dependencies` | 機能不変 |
| `Run Automated Verification Tests` | `Test/Run Automated Verification Tests` | 共通 `SSSReportWindow` を使用 |
| `Run Delay Optimization Simulation` | `Test/Run Delay Optimization Simulation` | Simulator v2 仕様 |
| `Create Runtime Verification Suite in Scene` | `Test/Setup Runtime Verification Suite` | 明示実行化（`InitializeOnLoad` 廃止） |
| *(新規)* | `Test/Remove Runtime Verification Suite` | シーンから削除 |
| `Setup Delay Debug Monitor (Test 1 & 3)` | `Test/Setup Delay Measurement HUD` | 明示実行化（`InitializeOnLoad` 廃止） |
| `Remove Delay Debug Monitor (Test 1 & 3)` | `Test/Remove Delay Measurement HUD` | シーンから削除 |
| `Reset VRChat SDK Panel State (Fix Upload Canceled)` | `Maintenance/Reset VRChat SDK Panel State (Fix Upload Canceled)` | 機能不変 |
| *(新規)* | `Maintenance/Repair Missing UdonSharp Program Assets` | 手動修復メニューへ一本化 |
| `Add Minimal URL Override & Fallback UI (Opt-In)` | *(削除)* | v3.0 Prefab に同梱済み |
| `Upgrade URL Override Bar Design (Opt-In)` | *(削除)* | 一回性マイグレーション完了のため削除 |

## 2. `[InitializeOnLoad]` 副作用監査

| クラス | 処理内容 | シーン変更 | 無効化方法 |
| :--- | :--- | :--- | :--- |
| `VideoPlayerDefineManager` | `SSS_YAMAPLAYER` / `SSS_IWASYNC` Define 同期 | なし | — |
| `VrcSdkUploadRecovery` | VRChat SDK NRE 検知時のスクリプト再読み込み | なし | — |
| `ManualSortDrawerEditorSync` | EditMode で Manual トグル変更時のみ Drawer 表示同期 | ユーザー操作時のみ | `EditorPrefs` `SSS_DisableManualSortDrawerSync = true` |

## 3. 配布境界（`Test/` フォルダ除外）

- `Assets/Appletea's Item/Stage Sync System/v3.0/Editor/` から `Test/` への参照はゼロです（`verify_unity_compile.ps1` Layer 2h で自動検証）。
- エンドユーザー向け `.unitypackage` エクスポート時は、`Assets/Appletea's Item/Stage Sync System/Test/` を除外してください。

---

## 4. 自動コンパイル・単体テスト

- [ ] **T5-01 Roslyn コンパイル・静的チェック全パス (`tools\verify_unity_compile.ps1`)**:
  * `powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1` を実行し、全 14 項目が `[PASS]`（終了コード 0）になること。
- [ ] **T5-02 Unity Editor 自動テスト全パス (`Tools > Stage Sync System > Test > Run Automated Verification Tests`)**:
  * 新規・移行済み全テストがパスし、`SSSReportWindow` に `0 Failed` で表示されること。

## 5. Unity Editor 手動確認

- [ ] **T5-03 Inspector 表示・Rebind・ビルド確認**:
  * `DirectionController` の Inspector が正常に表示され、演出一覧ソート・`Setup/Rebind UI References`・ワールドビルドがエラーなく完了すること。
- [ ] **T5-04 Test HUD / Verification Suite 配置・削除確認**:
  * `Test/Setup Delay Measurement HUD` および `Test/Setup Runtime Verification Suite` で配置でき、`Remove` メニューで削除できること。
- [ ] **T5-05 既存シーンでの `.meta` GUID 維持確認**:
  * 既存シーンを開き、`SSSDelayDebugMonitor` / `SSSRuntimeVerificationSuite` のコンポーネント参照切れ（Missing Script）が発生していないこと。
