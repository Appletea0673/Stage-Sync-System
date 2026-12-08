using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// バグ検証・負荷計測用ランタイム自動テストスイート。
    /// SSSCore を片方向参照し、テストシーンに配置したときのみ動作する（本番では削除可能）。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SSSRuntimeVerificationSuite : UdonSharpBehaviour
    {
        [SerializeField] private SSSCore _sssCore;
        [SerializeField] private Text _overlayText;

        private int _prevPhase = 0; // 0=Idle, 1=Loading, 2=LoadedStandby, 3=Playing
        private float _phaseEnterTime = 0f;

        private float _loadingMaxMs = 0f;
        private int _loadingSpikes33 = 0;
        private float _standbyMaxMs = 0f;
        private int _standbySpikes33 = 0;
        private float _playStartMaxMs = 0f;
        private int _playStartSpikes33 = 0;
        private float _playingSteadyMaxMs = 0f;
        private int _playingSteadySpikes33 = 0;

        private bool _hadPlayerJoinOrLeaveDuringStage = false;
        private float _loadingFrameSumMs = 0f;
        private int _loadingFrameCount = 0;
        private float _playingSteadyFrameSumMs = 0f;
        private int _playingSteadyFrameCount = 0;
        private float _loadingStartTime = 0f;
        private float _loadingDurationSec = 0f;

        public SSSCore Core
        {
            get => _sssCore;
            set => _sssCore = value;
        }

        public Text OverlayText
        {
            get => _overlayText;
            set => _overlayText = value;
        }

        void Start()
        {
            Debug.Log($"[SSS-RT] Initialized | Core={_sssCore != null}");
            if (_sssCore == null)
            {
                Debug.LogWarning("[SSS-RT] WARNING: _sssCore is null! Please bind SSSCore in Inspector or run 'Setup Phase 1 Test Rig (All)'.");
                if (_overlayText != null) _overlayText.text = "[SSS-RT] ERROR: _sssCore is null!";
                return;
            }

            Debug.Log("[SSS-RT] Ready (Waiting for stage load...)");
            if (_overlayText != null)
            {
                _overlayText.text = "[SSS-RT] Ready (Waiting for stage load...)";
            }
        }

        void Update()
        {
            if (_sssCore == null) return;

            int phase = 0;
            if (_sssCore.IsWaitingForReady) phase = 1;
            else if (_sssCore.IsLoadedStandby) phase = 2;
            else if (_sssCore.IsStagePlaying) phase = 3;

            float dtMs = Time.unscaledDeltaTime * 1000f;

            if (phase != _prevPhase)
            {
                OnPhaseChanged(_prevPhase, phase);
                _prevPhase = phase;
                _phaseEnterTime = Time.time;
            }

            if (phase == 1)
            {
                _loadingFrameSumMs += dtMs;
                _loadingFrameCount++;
                if (dtMs > _loadingMaxMs) _loadingMaxMs = dtMs;
                if (dtMs > 33.3f) _loadingSpikes33++;
            }
            else if (phase == 2)
            {
                if (dtMs > _standbyMaxMs) _standbyMaxMs = dtMs;
                if (dtMs > 33.3f) _standbySpikes33++;
            }
            else if (phase == 3)
            {
                float elapsed = Time.time - _phaseEnterTime;
                if (elapsed <= 0.5f)
                {
                    if (dtMs > _playStartMaxMs) _playStartMaxMs = dtMs;
                    if (dtMs > 33.3f) _playStartSpikes33++;
                }
                else
                {
                    _playingSteadyFrameSumMs += dtMs;
                    _playingSteadyFrameCount++;
                    if (dtMs > _playingSteadyMaxMs) _playingSteadyMaxMs = dtMs;
                    if (dtMs > 33.3f) _playingSteadySpikes33++;
                }
            }
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (_sssCore != null && _sssCore.IsStagePlaying && Utilities.IsValid(player) && !player.isLocal)
            {
                _hadPlayerJoinOrLeaveDuringStage = true;
            }
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            if (_sssCore != null && _sssCore.IsStagePlaying && Utilities.IsValid(player) && !player.isLocal)
            {
                _hadPlayerJoinOrLeaveDuringStage = true;
            }
        }

        private void OnPhaseChanged(int oldPhase, int newPhase)
        {
            if (newPhase == 1)
            {
                _loadingMaxMs = 0f; _loadingSpikes33 = 0;
                _standbyMaxMs = 0f; _standbySpikes33 = 0;
                _playStartMaxMs = 0f; _playStartSpikes33 = 0;
                _playingSteadyMaxMs = 0f; _playingSteadySpikes33 = 0;
                _hadPlayerJoinOrLeaveDuringStage = false;
                _loadingFrameSumMs = 0f; _loadingFrameCount = 0;
                _playingSteadyFrameSumMs = 0f; _playingSteadyFrameCount = 0;
                _loadingStartTime = Time.time; _loadingDurationSec = 0f;
                if (_overlayText != null) _overlayText.text = "[SSS-RT] Phase: Loading...";
            }
            else if (newPhase == 2)
            {
                if (oldPhase == 1) _loadingDurationSec = Time.time - _loadingStartTime;
                if (_overlayText != null) _overlayText.text = "[SSS-RT] Phase: LoadedStandby (Ready to Play)";
            }
            else if (newPhase == 3)
            {
                if (oldPhase == 1) _loadingDurationSec = Time.time - _loadingStartTime;
                if (_overlayText != null) _overlayText.text = "[SSS-RT] Phase: Playing...";
            }
            else if (newPhase == 0 && oldPhase != 0)
            {
                DumpSummaryReport();
            }
        }

        public void DumpSummaryReport()
        {
            if (_sssCore == null) return;

            bool zeroPingPass = _sssCore.PlaybackLatencyRpcCount == 0;
            bool postRecalcPass = !_hadPlayerJoinOrLeaveDuringStage || (_sssCore.PostStageLatencyRecalcCount > 0);
            int playerCount = VRCPlayerApi.GetPlayerCount();
            int perfCount = _sssCore.PerformerPlayerIds != null ? _sssCore.PerformerPlayerIds.Count : 0;
            float loadingAvgMs = _loadingFrameCount > 0 ? (_loadingFrameSumMs / _loadingFrameCount) : 0f;
            float steadyAvgMs = _playingSteadyFrameCount > 0 ? (_playingSteadyFrameSumMs / _playingSteadyFrameCount) : 0f;
            float steadyAvgFps = steadyAvgMs > 0.01f ? (1000f / steadyAvgMs) : 0f;

            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            string summary =
                $"[SSS-RT-SUMMARY] Local=P{localId} | Players={playerCount} (Perf={perfCount})\n" +
                $"  [ASSERT] ZeroPlaybackPing: {(zeroPingPass ? "PASS" : "FAIL")} (rpcCount={_sssCore.PlaybackLatencyRpcCount})\n" +
                $"  [ASSERT] PostStageRecalc: {(postRecalcPass ? "PASS" : "FAIL")} (joinedOrLeft={_hadPlayerJoinOrLeaveDuringStage}, recalcCount={_sssCore.PostStageLatencyRecalcCount})\n" +
                $"  [HITCH] LoadSec={_loadingDurationSec:F2}s | LoadingAvg={loadingAvgMs:F1}ms | LoadingMax={_loadingMaxMs:F1}ms(>33ms:{_loadingSpikes33}) | StandbyMax={_standbyMaxMs:F1}ms(>33ms:{_standbySpikes33}) | PlayStart0.5sMax={_playStartMaxMs:F1}ms(>33ms:{_playStartSpikes33}) | SteadyFps={steadyAvgFps:F1} | SteadyMax={_playingSteadyMaxMs:F1}ms(>33ms:{_playingSteadySpikes33})\n" +
                $"  [TRACE] LastAbortReason='{_sssCore.LastAbortReason}' | LastVideoError='{_sssCore.LastVideoErrorSummary}'";

            Debug.Log(summary);
            Debug.Log(
                $"[SSS-Delay] T={Networking.GetServerTimeInMilliseconds()} Me={localId} Role={(_sssCore.IsPerformer ? "Perf" : "Aud")} Ev=VerifySummary " +
                $"ZeroPingPass={zeroPingPass} PostRecalcPass={postRecalcPass} " +
                $"Players={playerCount} Performers={perfCount} " +
                $"LoadSec={_loadingDurationSec:F2} LoadingAvg={loadingAvgMs:F1} LoadingMax={_loadingMaxMs:F1} PlayStartMax={_playStartMaxMs:F1} SteadyFps={steadyAvgFps:F1} SteadyMax={_playingSteadyMaxMs:F1}"
            );
            if (_overlayText != null)
            {
                _overlayText.text = summary;
            }
        }
    }
}
