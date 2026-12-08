# Stage Sync System — Project Rules for AI Agents

- **Target SDK**: VRChat Worlds SDK `3.10.5` / Unity `2022.3.22f1` / UdonSharp `1.x`
- **Last Verified Commit**: `69051d8` (`v3.0` base `7e33a46`)

## 1. Mandatory Editing & Verification Workflow
- **Read-Before-Edit**: Before editing any C# file, read the entire enclosing method and class scope (fields, local variables, `using` directives). Never infer variable names from partial reads.
- **Diff-Before-Finish**: Always use unique multi-line `Target` blocks in `edit_file`, and inspect `git diff` across all modified files before reporting completion.
- **Verify-Before-Report**: After ANY C# edit (Runtime or Editor), you MUST run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File tools\verify_unity_compile.ps1
  ```
  Do not report completion unless it exits with code `0` (all Runtime, Editor, 4-define matrix, and UdonSharp static checks PASS).
- **Unity Log Feedback**: When investigating Unity Editor / UdonSharp / Build issues after Unity reloads, run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File tools\parse_unity_editor_log.ps1
  ```

## 2. Stage Sync System Technical Invariants
- `SSSCore.cs` MUST have **zero** `Update()`, `LateUpdate()`, or `FixedUpdate()` methods.
- All `UdonSharpBehaviour` scripts MUST remain UdonSharp 1.x compliant (no `using System.Linq;`, no `try`/`catch`, and every `UdonSharpBehaviour` `.cs` file MUST have a matching `.asset` `UdonSharpProgramAsset`).
- `StageSyncSystem_Editor.cs` MUST remain non-destructive (never auto-generate UI hierarchies or overwrite RectTransforms/styles, and never call `AddUdonSharpComponent` or `Instantiate`/`DestroyImmediate` on UdonSharpBehaviours when `BuildPipeline.isBuildingPlayer` is `true`).

### 2.1 Network & Sync Invariants
- **一次資料原則**: VRChat / Udon 仕様の根拠は公式ドキュメント（`creators.vrchat.com`）を一次資料とし、古い個人ブログ等を根拠にしない。
- **状態遷移表**:
  - `Idle` →（`StartHandling`）→ `WaitingForReady` →（閾値・全員準備完了）→ `LoadedStandby` →（`BeginSynchronizedStagePlayback`）→ `StagePlaying` →（`OnVideoEnd` / `Stop`）→ `Idle`
  - 異常系: `ReadyTimeout` / `ErrorAbortThreshold` 超過 / `Cancel` / `Abort` → `Idle`
- **`[UdonSynced]` Owner-Only 書き込み原則と現行例外**:
  - 原則として `[UdonSynced]` フィールドへの代入は `Networking.IsOwner(gameObject)` のみが行う。別計画（ネットワーク信頼性改修計画）で解消するまで、以下の既存例外箇所を除き**新規の非 Owner 代入を禁止**する：
    - `SSSCore.cs`: `PlayingObjectIndex` setter、`OnVideoStop`（`_isStagePlaying`）、`OnVideoEnd`（`_isWaitingForReady` / `_isLoadedStandby` / `_isStagePlaying`）、`NetEnterLoadedStandby`、`NetAbortStagePlayback`、`NetStartStagePlayback`
    - `SSSUIController.cs`: `InitializeSortArrays`（`_syncedManualOrderPacked`）、`OnDeserialization`（`IsSettingsLocked` 時のロールバック代入）
- **途中参加・Owner 離脱・同時押し**:
  - 途中参加（Late Join）: `OnDeserialization` で既存再生中プレイヤー（`_localStartedSessionId == _playbackSessionId`）を保護し、未開始プレイヤーのみ `_stageStartServerTime` 基準で同期する。
  - Owner 離脱: 現行は `OnOwnershipTransferred` 未実装（別計画で対応）。
  - 同時押し: `_playbackSessionId` により古いセッションの RPC を破棄する。

## 3. Documentation & Naming Conventions
- Whenever the user requests a report, ALWAYS write it as a Markdown file in `docs/`.
- Follow the `NN_UPPER_SNAKE_CASE.md` naming convention for new documents in `docs/` (matching `00_MANUAL_TEST_CHECKLIST_TEMPLATE.md` and `05_YAMAPLAYER_BUG_FIX.md`), incrementing the 2-digit prefix sequentially.
- All manual test checklists MUST follow `docs/00_MANUAL_TEST_CHECKLIST_TEMPLATE.md`.
- Every test plan and manual test checklist MUST include a **Test Conditions Matrix** explicitly specifying region, player count/roles, recording requirement, and VRChat restart / log-splitting policy.
