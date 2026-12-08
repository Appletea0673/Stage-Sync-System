# 12. Stage Sync System v3.0 複数クライアント・スモーク＆実機マトリクス チェックリスト

> **対象**: `SSSCore.cs`（構造化ログ `_enableStructuredLog` 有効時）/ `SSSUIController.cs` / `SSSPerformerUIController.cs`
> **前提**:
> - `tools\verify_unity_compile.ps1` が PASS（`13 Passed, 0 Failed`）。
> - Unity メニュー `Tools > Stage Sync System > Run Automated Verification Tests` が `0 Failed`。
> - ClientSim Net（`LogicCuteGuy` / 2026-11-24）は別プロジェクトでの小規模検証後に採用判断するため、本フェーズでは本実機チェックリストで代替する（`10_REFACTORING_PLAN_v2.md` §5 Phase 0-4 準拠）。

---

## 1. 複数クライアント・スモークシナリオ（必須 3 シナリオ）

- [ ] **SMK-01 2人正常ロード → 一斉発火**:
  * Owner と非 Owner の 2 人でワールドへ入り、任意の演出を選択してロード完了後、`PLAY`（または演者トリガー）で発火した際、**双方が同一セッションで再生開始し、構造化ログ `[SSS][...][Ev=NetStartPlayback]` が記録される**こと。
- [ ] **SMK-02 ロード待機中の Owner 離脱**:
  * 2 人以上でロード待機中（`WaitingForReady`）に Owner がインスタンスから離脱した際の挙動と `[SSS][...][Ev=PlayerLeft]` ログを記録すること（`OnOwnershipTransferred` 本格対応は別計画「ネットワーク信頼性改修計画」で実施）。
- [ ] **SMK-03 再生中の Late Join（途中参加）**:
  * ステージ再生中（`StagePlaying`）に新規プレイヤーが入室した際、**既存プレイヤーの再生が巻き戻らず、Late Joiner が `[SSS][...][Ev=OnDeserialization]` 経由で同期する**こと。

---

## 2. 実機テストマトリクス（1人 / 2人 / 3人 × 5 ケース）

| 人数 | 正常系 | Force 発火 | Owner 離脱 | Late Join | Stop | 構造化ログ異常なし |
| :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **1人** | [ ] | [ ] | - | - | [ ] | [ ] |
| **2人** | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |
| **3人** | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |

---

## テスト実施記録

| 実施日 | テスター | Unity バージョン | SDK | 備考 |
| :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | `3.10.5` | |
