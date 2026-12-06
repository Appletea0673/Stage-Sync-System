# 06. Stage Sync System v2.0.1 Unity エラー検出・再発防止 調査報告書

- **作成日**: 2026-12-06
- **対象バージョン**: v2.0.1
- **対象環境**: Unity 2022.3.22f1 / VRChat SDK3 / UdonSharp 1.x

---

## 1. 現在 Unity で発生しているエラーの検出結果

`C:\Users\takku\AppData\Local\Unity\Editor\Editor.log`（最新更新 `2026-12-06 01:42:23`）および Unity 同梱 Roslyn コンパイラ（`csc.dll`）の直接実行の双方で、現在発生している以下のエラーを検出した。

- **発生箇所**: `Assets/Appletea's Item/Stage Sync System/v2.0.1/Editor/SSSAutomatedTestRunner.cs`（L153, L157）
- **エラー内容**:
  ```text
  Assets\Appletea's Item\Stage Sync System\v2.0.1\Editor\SSSAutomatedTestRunner.cs(153,18): error CS0103: The name 'coreSource' does not exist in the current context
  Assets\Appletea's Item\Stage Sync System\v2.0.1\Editor\SSSAutomatedTestRunner.cs(157,17): error CS0103: The name 'editorSource' does not exist in the current context
  ```
- **連鎖影響**: `Assembly-CSharp-Editor.dll` のコンパイル失敗により、Play モード突入時に `[UdonSharp] C# scripts have compile errors, cannot run scene upgrade.` が発生し、Unity 上での検証がブロックされている。
- **補足**: Runtime 側（`Assembly-CSharp.dll`：`SSSCore.cs`、`SSSRuntimeVerificationSuite.cs` 等）自体は **エラー 0 件** でコンパイルを通過している。

---

## 2. これまでに発生したエラーの分類と検出可否

| 区分 | 直近の実例 | コード変更直後に検出可能だったか |
| :--- | :--- | :--- |
| **① 純粋な C# コンパイルエラー** | `CS0111`（`OnStageLoadedStandby` 重複定義）、`CS1061`（`RefreshTriggerStatusVisual` 未定義）、`CS0103`（`coreSource` / `editorSource` 未定義） | **100% 検出可能だった（実コンパイル未実施が原因）** |
| **② 編集ミスによるロジック破壊** | `MuteVideoPlayerForLoading();` への広範囲置換で YamaPlayer ガードが 7 箇所へ混入 | **編集直後の `git diff` 監査で検出可能だった** |
| **③ UdonSharp 固有エラー / アセット不整合** | `SSSRuntimeVerificationSuite.asset`（ProgramAsset）欠如による U# コンパイルエラー | **静的チェック（`.cs` ⇔ `.asset` 対応確認）で大部分は検出可能** |
| **④ Unity Editor / ビルドパイプライン / 実行時エラー** | ビルド時 `OnProcessScene` 内の `AddUdonSharpComponent` 起因 `MissingReferenceException`、`UdonVMException` | **Unity 実行または `Editor.log` 監視が必要（設計ルールでの予防が中心）** |

---

## 3. コード書き換え時のテストで Unity エラーを検出できていなかった 5 つの構造的原因

1. **実際の C# コンパイラを実行せず、「波括弧 `{`/`}` の数合わせ」と正規表現チェックのみで済ませていた（最大の原因）**
   - これまでの静的検証は PowerShell による `{`/`}` 個数チェックと `Update()` / `System.Linq` の文字列検索のみであり、未定義変数（`CS0103`）、重複メソッド（`CS0111`）、存在しないメンバ参照（`CS1061`）、型不一致、`#if` 条件分岐内の構文エラーを**一切検出できなかった**。
   - 調査の結果、Unity が実際に使用している以下のコンパイラ一式がローカルに存在し、**Unity Editor を開いたままでも `Library/Bee` を汚さずに約 2 秒で完全同一条件の C# コンパイル検証が可能**であることを実証した。
     - コンパイラ: `C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Data\NetCoreRuntime\dotnet.exe` + `DotNetSdkRoslyn\csc.dll`
     - 応答ファイル: `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp` および `Assembly-CSharp-Editor.rsp`（`/out`・`/refout`・`/pdb` のみ `$env:TEMP` へリダイレクト）
   - 実際、この手順を実行しただけで今回の `CS0103` 2 件を即座に再現・検出できた。
2. **ファイルの一部だけを読んで変数名やスコープを推測して編集した**
   - 今回の `CS0103` は、`SSSAutomatedTestRunner.cs` の前半（L1–140）を読まずに後半（L140–230）のみ確認して追記したため、`foreach` 内のローカル変数 `src` しか存在しないのに外側に `coreSource` / `editorSource` があると思い込んで記述したことが直接原因である。
3. **編集後の `git diff` 精査を省略していた**
   - 7 箇所同時置換ミスも、編集直後に `git diff` で変更箇所全行を目視確認していれば即座に防げた。
4. **Unity Editor 起動中は `Temp/UnityLockfile` により CLI から Unity / UdonSharp コンパイラを起動できない**
   - Unity Editor 起動中は `Temp/UnityLockfile` が存在するため `Unity.exe -batchmode` によるバッチ実行（`UdonSharpCompilerV1.CompileSync` や Unity Test Runner の CLI 実行）は排他ロックで実行できない。また `UdonSharpCompilerV1` は `UnityEditor.AssetDatabase` に強く依存しているため、UdonSharp 変換層・ビルドフック層は Unity 外部からは直接実行できない。
5. **エージェント側からは Unity Console のエラー発生を自動受信できない**
   - エージェントが能動的に `csc.dll` で事前検証するか、リコンパイル後の `Editor.log` を確認しない限り、ユーザーが Unity に切り替えるまでエラーに気づけない構造になっていた。

---

## 4. 実証済みの解決策：3層検証ゲート

今後のすべてのアップデートで以下を**完了前の必須ゲート**として組み込む。

1. **第1層：Unity 同一 Roslyn コンパイラによるオフライン実コンパイル検証（毎編集・所要約 2〜3 秒）**
   - `Assembly-CSharp.rsp` を使って `Assembly-CSharp` を `$env:TEMP` にコンパイル（Runtime の全エラーを検出）。
   - 生成された最新 `Assembly-CSharp.ref.dll` を差し替えた一時 `.rsp` で `Assembly-CSharp-Editor` をコンパイル（Runtime の API 変更と Editor 側の不整合・`CS0103`/`CS0111`/`CS1061` をすべて検出）。
   - `#if SSS_YAMAPLAYER` × `#if SSS_IWASYNC` の 4 パターン定義マトリクスでもコンパイル通過を確認する。
2. **第2層：UdonSharp / Unity 固有の静的ガードチェック ＋ `git diff` 全行監査**
   - すべての `UdonSharpBehaviour` 継承 `.cs` に対応する `.asset`（`UdonSharpProgramAsset`）が存在することを確認。
   - UdonSharp 非対応構文（`using System.Linq` 等）や `SSSCore` の `Update()` 混入、`StageSyncSystem_Editor` のビルド時 `BuildPipeline.isBuildingPlayer` ガードを自動検査。
   - 編集対象ファイルのスコープ全体を読んでから編集し、編集後に `git diff` を全行確認する。
3. **第3層：Unity 固有層（UdonSharp 変換・PlayMode・World Build）の検証境界明示**
   - 第1・第2層で **C# コンパイルエラーと静的ルール違反を 0 件に保証したうえで** ユーザーへ引き渡し、Unity 側リコンパイル後にエラーが出た場合は `Editor.log` 末尾から即座に原因追跡する。

---

## 5. 具体的なアクションプラン

1. `SSSAutomatedTestRunner.cs`（L151–157）の `CS0103` エラーを修正する。
2. `tools/verify_unity_compile.ps1` を実装・動作確認し、Unity 同梱 `csc.dll`＋4定義マトリクス＋UdonSharp 静的ガードを一括実行できるようにする。
3. 以降の全アップデートにおいて、上記 3 層検証ゲートの通過を完了条件として義務化する。
