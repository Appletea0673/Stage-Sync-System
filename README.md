# Stage-Sync-System
![Stage Sync System Logo](Assets/Appletea's%20Item/Stage%20Sync%20System/v3.0/Texture/Stage%20Sync%20System%20Logo%20v1.5.png)

> [!NOTE]
> システム全体の詳細な内部設計・遅延計算アルゴリズムの仕様については **[docs/DOCUMENTATION.md](docs/DOCUMENTATION.md)** を、v3.0 の同期精度改善データまとめについては **[docs/30_V3_0_PROMOTION_ACCURACY_SUMMARY.md](docs/30_V3_0_PROMOTION_ACCURACY_SUMMARY.md)** を参照してください。

## 概要
イベント等でパフォーマンスをする人向けのVRChatワールドギミックです。
演出（Unity Timeline）と動画再生を各プレイヤー間で同期し、演者と観客間の通信遅延・IK補間遅延を吸収するオフセットを自動計算・適用できるシステムとなっています。

## 主要機能
- **Zero-Ping RTT 動的遅延計算 & 観客順次開始（v3.0 刷新）**
  - 従来の3点ビーコン Ping 三角測量を廃止し、VRChat 標準 API の **`Stats.RoundTripTime / 2`**（1.0秒間隔・`N=5` 中央値）＋ 実測に基づく **`BaseSystemDelay = 180 ms`** により、**遅延計測 RPC 負荷ゼロ** で最適オフセットを即時算出（80人規模でも計測通信負荷ゼロ）
  - **演者ノータイム開始 ＋ 観客順次開始（`StaggeredWait`）**: 演者は待機なしで最速開始し、観客側は相対遅延差に応じて待機スタートすることで、高遅延環境（`eu` 等）での動画先行バグ（`+105.1 ms`）を完全解消
  - **途中参加（Late Join）即時同期**: `OnVideoStart` / `OnVideoPlay` 経路を含む `Mode=SeekJoin` 合流と非対称ワンショット検証シークにより、入室直後（`0.00〜0.07秒`）から `-RTT/2` を適用して正確に同期
  - **異常値ガード & 自動フォールバック**: RTT 異常値（3回連続）検知時は自動で固定フォールバック（`+200 ms / 0 ms`）へ退避。UI トグルから手動 Fallback モードへの切替も可能
- **裏方ホストオフロード（1枠・PlayerList 直接選択）**
  - 演者が Portable UI や Main UI から演出を起動しても、指定した裏方プレイヤー1名へ `SSSCore` の Ownership 処理（ロード集計・オフセット集計・VideoPlayer 制御）を委譲可能
  - 設定画面の `PlayerList` から直接クリックで担当を設定／再クリックで解除（選択中ハイライト表示、入退室・タブ切替時に自動更新）
- **全プレイヤー動画事前ロード待機同期 & エラーハンドリング**
  - 動画が全員（または許容閾値以上）に読み込まれ、0秒地点で準備が完了したことを確認してから一斉に再生開始
  - 演者の読み込み失敗、または全体の失敗率50%（デフォルト設定）以上で再生をキャンセルし、曲が聴けない状態での開始事故を防止
  - 読み込みエラーを無視して上演を開始できるオーバーライド機能（Force Launch：次回1回のみ / 常時対応）および **Minimal URL Override / Video Fallback UI**（一時 URL 上書き・UnityVideoPlayer フォールバック）を搭載
- **UI & 操作保護**
  - 演出ソート機能（Hierarchy順、名前順、GameObject名順、Manual順）＋ **Runtime 演出手動ソート機能（VR 対応 D&D / ▲▼ボタン）**
  - 遅延計算モード切替（Default / Fallback）、ステータス表示（`Loaded Player`、`Performer Status`、`Delay Status`、Ready/Warning ランプ）、上演中設定ロック機能
- **演者用操作端末 (Performer Portable UI & 自動帰還トリガー)**
  - スタッフ不在時でも演者が壇上で演出予約・即時発火・強制スタート・緊急停止を行える親子分離型端末（近接検知・Position Lock・状態色連動・自動帰還・スマートキュー搭載）
- **2種類の動画プレイヤーに対応**
  - **YamaPlayer** および **iwaSync3** の双方にネイティブ対応。自動検知ブリッジコンポーネントによりイベントを疎結合に中継し、ForcePlay 時の安全制御も完備
- **演出管理・Timeline 自動追従 & エリア判定**
  - シーン上の演出オブジェクトに `DirectionObject` を付けるだけで自動認識、上演中は動画再生時間に Timeline を自動追従
  - `PlayForPerformer` トグル（演者端末での演出非表示）、`UIOperatorChecker`（操作エリア外からの誤操作遮断）、`Performer Object Toggle`（演者/観客別オブジェクト切替）を搭載
- **非破壊 Editor 拡張 & 自動ビルド検証**
  - 既存の UI 階層・RectTransform・スタイルを上書きしない非破壊バインド専用 Inspector、ビルド時自動検証（`StageSyncBuildProcess`）、および `Tools > Stage Sync System > Setup > Rebind UI References (No Layout Changes)` を提供

## 内容物
```text
Assets/Appletea's Item/Stage Sync System/v3.0/
├─ Demo Direction/                      # 動作確認・タイミング検証用サンプル演出
│  └─ Timing Test/                      # 音ズレ・遅延検証用テストシーンアセット
├─ Editor/
│  ├─ Build/
│  │  └─ StageSyncBuildProcess.cs       # ビルド前検証・配線パイプライン
│  ├─ Maintenance/
│  │  ├─ AssetHealthMaintenance.cs      # Prefab/Scene 健全性チェック
│  │  └─ VrcSdkUploadRecovery.cs        # SDK アップロード復旧補助
│  ├─ Setup/
│  │  ├─ DirectionControllerEditor.cs   # インスペクター拡張
│  │  ├─ DirectionListSync.cs           # DirectionObject 自動認識・同期
│  │  ├─ ManualSortWiring.cs            # 手動ソート UI 配線
│  │  ├─ PerformerPortableUiWiring.cs   # 演者用携帯 UI 配線
│  │  ├─ RebindMenu.cs                  # UI 再結線メニュー
│  │  ├─ UiWiring.cs                    # メイン UI・Host Offload UI 配線
│  │  └─ VideoPlayerDefineManager.cs    # 動画プレイヤー Define シンボル自動構成
│  └─ Shared/                           # 探索・SerializedProperty・Udon イベント配線共通ユーティリティ
├─ Material/                            # UI・ステージコライダー・端末用マテリアル
├─ Model/                               # 演者端末・UI用3Dモデル (FBX)
├─ Script/
│  ├─ DirectionController.cs            # ルートコンポーネント (エディタ連携・互換性)
│  ├─ DirectionObject.cs                # 演出オブジェクト定義コンポーネント
│  ├─ DirectionSwitch.cs                # 物理スイッチ用トリガーコンポーネント
│  ├─ PerformerChecker.cs               # 演者コライダー判定コンポーネント
│  ├─ SSSCore.cs                        # システムコアロジック (同期・RTT遅延計算・動画制御)
│  ├─ SSSIwaSyncBridge.cs               # iwaSync3 イベント受信ブリッジ
│  ├─ SSSManualSortItem.cs              # Runtime手動ソート各行アイテム制御
│  ├─ SSSPerformerProximityChecker.cs   # 演者端末の近接検知・表示制御
│  ├─ SSSPerformerTrigger.cs            # 演者端末の自動帰還トリガー子機制御
│  ├─ SSSPerformerUIController.cs       # 演者用操作端末の親機UI制御
│  ├─ SSSRuntimeManualSorter.cs         # Runtime手動ソート(D&D)制御
│  ├─ SSSUIController.cs                # インワールドUI管理・Host Offload・ソート・進行不能回避
│  ├─ SSSYamaBridge.cs                  # YamaPlayer イベント受信ブリッジ
│  └─ UIOperatorChecker.cs              # UI操作可能エリア判定・外部Raycast遮断
├─ Texture/                             # システムロゴ・UIアイコン・スプライト画像群
├─ Sample Directions.prefab             # サンプル演出オブジェクト一式プレハブ
└─ Stage Sync System.prefab             # システム全体を包括したオールインワンプレハブ
```

## 使い方
### 導入方法
![How to Setting Stage Sync System](Images/How%20to%20Setting%20Stage%20Sync%20System%20.png)

1. **Prefabの配置**
   Scene上に `Stage Sync System.prefab` を配置
2. **エリアとUIの配置**
   - `UI` を操作しやすい位置へ移動
   - `Performer Space` を演者がパフォーマンスを行うステージ範囲に合わせて拡大・設置（設置後はMesh Rendererを無効化または削除）
3. **動画プレイヤーの連携確認**
   Scene上に YamaPlayer または iwaSync3 を配置してアクティブ化
   `Stage Sync System` のルートを選択してインスペクター上で「Linked」と表示されていることを確認
4. **演出・動画の登録**
   後述の「演出・動画の登録ガイド」に従い、Scene上に演出オブジェクトを作成・配置
5. **演出の読み込み・UI結線**
   `Stage Sync System` のルートを選択すると、エディタが演出を自動認識して UI へ反映します。Prefab を編集した後に参照を再結線したい場合は `Tools > Stage Sync System > Setup > Rebind UI References (No Layout Changes)` を実行してください。
6. **パラメータの調整（任意）**
   `Stage Sync System` のルートを選択し、インスペクターの「パラメータ設定 (Manual Parameters)」から `PerformerHumanOffsetMs`（通常調整用）、タイムアウト秒数、上演中断エラー率閾値（%）などを調整可能（`BaseSystemDelay = 180 ms` は Advanced 設定）。

### 演出・動画の登録ガイド
![How to Setting Direction](Images/How%20to%20Setting%20Direction.png)

1. **空のGameObjectを作成**
   Hierarchy上で右クリックし、「Create Empty」で空のGameObjectを作成（曲名など分かりやすい名前にリネーム）
2. **DirectionObjectをアタッチ**
   作成したGameObjectに `DirectionObject` スクリプトをアタッチ（`PlayableDirector` コンポーネントが自動的に追加）
3. **パラメータの設定**
   - **Direction Name**: UI上に表示される演出・曲名を入力
   - **Video URL**: 再生したい動画（音源）のURLを入力
   - **PlayableDirectorの設定（任意）**: 演出用アニメーションやパーティクルを連動させる場合は、自動追加された `PlayableDirector` の `Playable` スロットに Timeline Asset をセット（未設定・Noneのままでも動画のみの曲として正常に再生可能）
   - **Play For Performer**: 演者端末で演出を再生するかどうかを選択（OFF推奨：演者の視界確保・描画負荷軽減）
4. **UIへの反映**
   設定完了後、`Stage Sync System` のルートオブジェクトを選択すると、エディタがシーン内の `DirectionObject` を自動スキャンしてUIボタンを自動結線

## 負荷設計（Zero-Ping ＆ 裏方ホストオフロード）
- **Zero-Ping 計測**: `v3.0` では旧来の3名ビーコンによる Ping/Relay RPC を完全に廃止し、各クライアントがローカルで `Stats.RoundTripTime / 2` を参照するため、**80人規模のワールドでも遅延計測の通信負荷はゼロ** です。
- **裏方ホストオフロード（1枠）**: 演者が Portable UI 等から演出を起動した際に `SSSCore` の Ownership 負荷（ロード集計・VideoPlayer 制御）が演者へ集中しないよう、`Settings Menu > Delay Calculation` の `PlayerList` から裏方担当を 1 名指定して処理を委譲できます。

## 同期精度の改善実績と運用上の注意点
- **実測精度の改善**: 60fps 動画フレーム解析において、従来方式（`260ms + 3点Ping三角測量`）の Combined MAE **`99.7 ms`** に対し、`v3.0` RTT 方式は **`32.3 ms`**（最大 **67.6% 削減**、VRChat の同期ティック物理下限 `≈ 25〜35 ms` に到達）、ズレの中央値（P50）も **`-100.0 ms → +2.3 ms`** へ改善しました（詳細は [docs/30_V3_0_PROMOTION_ACCURACY_SUMMARY.md](docs/30_V3_0_PROMOTION_ACCURACY_SUMMARY.md) を参照）。
- **通信環境の推奨**: `Stats.RoundTripTime` は安定していますが、演者側の回線が極端に不安定な場合は有線 LAN 接続またはメイン UI の **Fallback モード** での運用を推奨します。

## 設計原則（v3.0）
- **Zero-Overhead Event-Driven**: `SSSCore` は `Update()` / `LateUpdate()` / `FixedUpdate()` を一切持たず、`SendCustomEventDelayedSeconds` とネットワークイベントのみで動作します。
- **Non-Destructive Editor**: Editor スクリプトは既存の UI 階層・RectTransform・スタイルを上書き・自動破壊しません。

## 利用規約
- MIT License

## 更新履歴
- **v3.0 (`v3.0` ブランチ)**
  - **Zero-Ping RTT 遅延計算**: `Stats.RoundTripTime / 2`（1.0s / `N=5` 中央値）＋ `BaseSystemDelay = 180 ms` へ刷新し、旧3点Ping三角測量・MethodA を完全廃止（Combined MAE `99.7 ms → 32.3 ms`、計測 RPC ゼロ化）
  - **演者ノータイム開始 ＋ 観客順次開始（`StaggeredWait`）**: 高遅延環境での `+105.1 ms` 動画先行バグを完全解消
  - **途中参加（Late Join）同期改善**: `OnVideoStart` / `OnVideoPlay` 経路での `Mode=SeekJoin` 合流修正、および入室直後からの `-RTT/2` 即時適用
  - **裏方ホストオフロード（1枠・PlayerList 直接選択）**: `SlotCard` を廃し、`PlayerList` 直接クリックで担当設定・解除できる UI と Ownership 委譲を実装
  - **Minimal URL Override / Video Fallback UI**: 再生前の一時 URL 上書きおよび UnityVideoPlayer フォールバックに対応
  - **Editor 分割・構造化ログ・自動検証**: Editor を `Setup` / `Build` / `Shared` / `Maintenance` へ分割、`SSSCore.EnableStructuredLog` および `tools\verify_unity_compile.ps1`（14項目検証）を整備
- **v2.0.1 / v2.0 (2026/11/06 リリース)**
  - **動的遅延計算アルゴリズム**: 双方向三角測量法・2人用折半方式を実装
  - **読み込み状態監視・エラーハンドリング強化**: 全員ロード確認・エラー率閾値キャンセル・Force Launch 搭載
  - **演者用操作端末 (Performer Portable UI & 自動帰還トリガー)**: 近接検知・Owner委譲・スマートキュー搭載
  - **Runtime演出手動ソート機能 / YamaPlayer・iwaSync3 両対応 / UI全面刷新 / UIOperatorChecker / Performer Object Toggle**
- **v1.0 (2024/09/02 リリース)**
  - 初版リリース（iwaSync3 連携・固定オフセット・Event-driven 基本同期）
