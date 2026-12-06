# 09. Stage Sync System v2.0.1 手動テストチェックリスト（V8：URL Override UI 改善＆バッジ色固定化）

本チェックリストは、前回（No.8 / `08_MANUAL_SORT_AND_RESILIENT_UI_BINDING_TEST_CHECKLIST.md`）までに合格済みの項目を除外し、**URL Override パネルの Close ボタン追加、入力欄へのカスタム URL 表示、UI レイアウト改善、および `DEFAULT` / `CUSTOM` バッジ色のスクリプト上書き廃止** のみをまとめた確認用リストです。

---

## 1. EditMode 自動テスト

- [ ] **T9-01 EditMode 自動テスト全件パス (`SSSAutomatedTestRunner`)**:
  * Unity メニュー `Tools > Stage Sync System > Run Automated Verification Tests` を実行し、新規追加の回帰テスト（`URL Override UI: SSSUIController.OnUrlOverrideCloseClicked exists`、`URL Override UI: SSSUIController displays active custom URL in InputField`）を含む全項目が **`0 Failed`** でパスすること。

---

## 2. URL Override UI 改善・操作確認（Unity Editor / VRChat）

- [ ] **T9-02 URL Override パネル開閉と Play / Stop 操作確認**:
  * Play モードまたは VRChat クライアントで URL Override トグルボタンを押してパネルを開き、パネル内の Close ボタン（`_urlOverrideCloseButton`）で閉じた際、**パネルが正常に閉じ、Play / Stop ボタンの操作が妨げられない**こと。
- [ ] **T9-03 URL 入力反映・表示・Reset 確認**:
  * URL 入力欄に有効な URL を入力して確定し、再度パネルを開き直した際、**入力したカスタム URL が入力欄に表示され、`Reset` ボタンで `DEFAULT`（空欄）へ戻る**こと。
- [ ] **T9-04 `DEFAULT` / `CUSTOM` バッジの UI 設定色維持確認**:
  * Inspector 上で `_urlOverrideStatusBadgeText` と `_urlOverrideStatusBadgeBg` に任意の `Color` を設定した状態で `DEFAULT` と `CUSTOM` を切り替えた際、**スクリプトによって色が上書きされず、UI で設定した文字色・背景色がそのまま維持される**こと。

---

## 気になった点（任意）

- 

---

## テスト実施記録

| 実施日 | テスター | Unity バージョン | RP | 合格数 / 全数 | 備考 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | | `___ / 4` | |
