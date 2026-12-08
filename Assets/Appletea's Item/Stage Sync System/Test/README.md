# Test & Measurement Suite（開発者・QA 検証専用）

このフォルダ配下（`Test/Editor/` および `Test/Runtime/`）は、自動検証テスト・Phase 1 テストリグ（遅延測定 HUD / RTT 影モード / 機械的トリガー / ランタイム検証スイート）・SDK API ダンプを統合した開発者専用ツールです。

- **配布境界**: `v3.0/Editor/` からは一切参照されていません。エンドユーザー向け `.unitypackage` エクスポート時は `Test/` フォルダごと除外して配布できます。
- **メニュー** (`Tools > Stage Sync System > Test > ...`):
  - `Run Automated Verification Tests`
  - `Setup Phase 1 Test Rig (All)`
  - `Remove All Test Monitors`
  - `Dump SDK API Surface (No.21)`
