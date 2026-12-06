# 08. Stage Sync System v2.0.1 手動テストチェックリスト（V7：Manual Sort 表示修正＆UI 変更耐性・再構築エラー解消）

本チェックリストは、前回（No.7 / `07_VIDEO_FALLBACK_AND_URL_OVERRIDE_TEST_CHECKLIST.md`）までに合格済みの項目を除外し、**自動テスト `IwaSync Fix` 判定修正、Manual Sort 演出リスト表示修正、および UI 名前/階層変更時の参照維持・Canvas 再構築エラー解消** のみをまとめた確認用リストです。

---

## 1. EditMode 自動テスト

- [x] **T8-01 EditMode 自動テスト全件パス (`SSSAutomatedTestRunner`)**:
  * Unity メニュー `Tools > Stage Sync System > Run Automated Verification Tests` を実行し、`IwaSync Fix: Iwasync_core.Pause() called immediately after PlayURL` および新規追加の回帰テスト（`UI Resilience`, `Manual Sort Fix`, `UI Rebuild Fix`）を含む全項目が **`0 Failed`** でパスすること。

---

## 2. Manual Sort 表示・操作確認（Unity Editor / VRChat）

- [x] **T8-02 Manual Sort 演出リスト表示・並び替え確認**:
  * Edit モードで `Tools > Stage Sync System > Rebind UI References (No Layout Changes)` を実行（または `StageSyncSystem` を選択）した上で Play モード / VRChat へ入り、Direction Sort を `Manual` に切り替えた際、`ManualSortDrawer` 内に**全演出のアイテムが表示され、上下ボタン・ドラッグで並び替えできる**こと。

---

## 3. UI 変更耐性 & 再構築エラー解消確認

- [x] **T8-03 UI 名前変更・階層移動時の参照維持確認**:
  * 任意の UI 要素（例：`UrlOverrideToggleButton`、`UrlOverrideBar`、`ManualSortDrawer`、`PlaybackControls` 等）の名前変更や親階層移動を行った後、`Rebind UI References (No Layout Changes)` や Play モード・ビルドを実行しても **Inspector 上の参照が外れず、ボタン・トグルが正常動作する**こと。
- [x] **T8-04 Canvas 再構築ループエラー解消確認**:
  * Play モード中に Playlist Menu / Settings Menu のタブ切替、Manual Sort の ON/OFF、`URL` バーの開閉を行った際、Unity Console に **`Trying to remove ... from rebuild list while we are already inside a rebuild loop`** エラーが出力されないこと。

---

## 気になった点（任意）

- URLバーの入力は正常に反映され、再生できたが、UIを閉じるボタンが無く、PlayとStopボタンが押せなくなる点
	- URL入力バーにURLを入れてもURLが表示されない点
	- URL Overrideのボタンを押した後のUIがダサい点

---

## テスト実施記録

| 実施日 | テスター | Unity バージョン | RP | 合格数 / 全数 | 備考 |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `2026-__-__` | | `2022.3.22f1` | | `___ / 4` | |
