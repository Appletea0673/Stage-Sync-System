using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Data;
using VRC.SDK3.Network;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// 遅延時間補正検証用デバッグモニター（録画 HUD + Cyan/Yellow フラッシュボックス + StageStart/End 構造化ログ）。
    /// SSSCore に対して片方向参照のみで動作し、検証完了後は本スクリプトとシーン上の GameObject を削除するだけで完全に除去可能。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SSSDelayDebugMonitor : UdonSharpBehaviour
    {
        [SerializeField] private SSSCore _sssCore;
        [SerializeField] private Text _debugText;
        [SerializeField] private Image _syncFlashImage;
        [SerializeField] private Image _videoFlashImage;
        [SerializeField] private Button _popCorrToggleButton;
        [SerializeField] private Text _popCorrToggleButtonText;
        [SerializeField] private Image _popCorrToggleButtonImage;
        [SerializeField] private float _uiUpdateInterval = 0.05f;
        [SerializeField] private float _simSampleInterval = 0.25f;

        private float _lastUiUpdateTime = 0f;
        private float _lastSimSampleTime = -999f;
        private bool _wasStageActive = false;

        private float _latestSimDelayMs = -1f;
        private float _latestFinalDelayMs = -1f;
        private int _latestRttMs = -1;
        private float _fpsSmoothed = 60f;

        public SSSCore Core
        {
            get => _sssCore;
            set => _sssCore = value;
        }

        public Text DebugText
        {
            get => _debugText;
            set => _debugText = value;
        }

        public Image SyncFlashImage
        {
            get => _syncFlashImage;
            set => _syncFlashImage = value;
        }

        public Image VideoFlashImage
        {
            get => _videoFlashImage;
            set => _videoFlashImage = value;
        }

        void Update()
        {
            if (_sssCore == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
            {
                _fpsSmoothed = Mathf.Lerp(_fpsSmoothed, 1f / dt, 0.1f);
            }

            bool isStageActive = _sssCore.IsStagePlaying && !_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby;
            UpdateFlashBoxes(isStageActive);

            if (isStageActive && !_wasStageActive)
            {
                _wasStageActive = true;
                SampleApiProbes();
                EmitStructuredDelayLog("StageStart");
            }
            else if (!isStageActive && _wasStageActive)
            {
                _wasStageActive = false;
                SampleApiProbes();
                EmitStructuredDelayLog("StageEnd");
            }

            // 上演中は一切のログ出力・サンプリングを行わない（負荷ゼロ原則）
            if (!isStageActive && Time.time - _lastSimSampleTime >= _simSampleInterval)
            {
                _lastSimSampleTime = Time.time;
                SampleApiProbes();
            }

            if (Time.time - _lastUiUpdateTime >= _uiUpdateInterval)
            {
                _lastUiUpdateTime = Time.time;
                RefreshOverlayText(isStageActive);
            }
        }

        private void SampleApiProbes()
        {
            _latestRttMs = Stats.RoundTripTime;

            VRCPlayerApi targetPlayer = FindProbeTargetPlayer();
            if (Utilities.IsValid(targetPlayer))
            {
                float simTime = Networking.SimulationTime(targetPlayer);
                _latestSimDelayMs = (Time.realtimeSinceStartup - simTime) * 1000f;
                _latestFinalDelayMs = Stats.FinalDelay(targetPlayer) * 1000f;
            }
            else
            {
                _latestSimDelayMs = -1f;
                _latestFinalDelayMs = -1f;
            }
        }

        private VRCPlayerApi FindProbeTargetPlayer()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            int localId = Utilities.IsValid(localPlayer) ? localPlayer.playerId : -1;

            DataList perfList = _sssCore.PerformerPlayerIds;
            if (perfList != null)
            {
                for (int i = 0; i < perfList.Count; i++)
                {
                    int pid = perfList[i].Int;
                    if (pid == localId) continue;
                    VRCPlayerApi p = VRCPlayerApi.GetPlayerById(pid);
                    if (Utilities.IsValid(p)) return p;
                }
            }

            int count = VRCPlayerApi.GetPlayerCount();
            if (count <= 1) return null;
            VRCPlayerApi[] players = new VRCPlayerApi[count];
            VRCPlayerApi.GetPlayers(players);
            for (int i = 0; i < players.Length; i++)
            {
                if (Utilities.IsValid(players[i]) && players[i].playerId != localId)
                {
                    return players[i];
                }
            }
            return null;
        }

        private string GetCurrentModeLabel()
        {
            return _sssCore.IsCurrentlyUsingFallbackDelay() ? "Fallback" : "Operational";
        }

        private void UpdateFlashBoxes(bool isStageActive)
        {
            if (_syncFlashImage != null)
            {
                float tt = _sssCore.DebugTargetStageVideoTime;
                bool targetFlash = isStageActive && Mathf.Repeat(tt, 1.0f) < 0.035f;
                _syncFlashImage.color = targetFlash ? new Color(0f, 1f, 1f, 1f) : new Color(0.22f, 0.24f, 0.28f, 0.85f);
            }
            if (_videoFlashImage != null)
            {
                float vt = _sssCore.DebugCurrentVideoTime;
                bool videoFlash = isStageActive && Mathf.Repeat(vt, 1.0f) < 0.035f;
                _videoFlashImage.color = videoFlash ? new Color(1f, 0.92f, 0.1f, 1f) : new Color(0.22f, 0.24f, 0.28f, 0.85f);
            }
        }

        private float ComputeCircularDiffSeconds(float a, float b, float duration, bool isLooping)
        {
            float diff = a - b;
            if (isLooping && duration > 0.5f && !float.IsInfinity(duration))
            {
                float half = duration * 0.5f;
                while (diff > half) diff -= duration;
                while (diff < -half) diff += duration;
            }
            return diff;
        }

        private float ComputeSeekErrMs(bool isStageActive)
        {
            if (!isStageActive) return 0f;
            return ComputeCircularDiffSeconds(
                _sssCore.DebugCurrentVideoTime,
                _sssCore.DebugTargetStageVideoTime,
                _sssCore.DebugVideoDuration,
                _sssCore.DebugIsVideoLooping
            ) * 1000f;
        }

        private void EmitStructuredDelayLog(string evName)
        {
            int serverMs = Networking.GetServerTimeInMilliseconds();
            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            string roleStr = _sssCore.IsPerformer ? "Perf" : "Aud";
            float estDMs = _sssCore.NetworkDelay * 1000f;
            float offsetMs = _sssCore.DebugAppliedOffsetSeconds * 1000f;
            bool isStageActive = _sssCore.IsStagePlaying && !_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby;
            float targetMs = _sssCore.DebugTargetStageVideoTime * 1000f;
            float videoMs = _sssCore.DebugCurrentVideoTime * 1000f;
            float seekErrMs = ComputeSeekErrMs(isStageActive);

            Debug.Log(
                $"[SSS-Delay] T={serverMs} Me={localId} Role={roleStr} Ev={evName} " +
                $"SimDelay={_latestSimDelayMs:F1} FinalDelay={_latestFinalDelayMs:F1} Rtt={_latestRttMs} " +
                $"Est_d={estDMs:F1} Offset={offsetMs:F1} " +
                $"TargetT={targetMs:F0} VideoT={videoMs:F0} SeekErr={seekErrMs:F1} " +
                $"PopCorr={_sssCore.AppliedPopulationCorrectionMs:F1} PopEst={_sssCore.EstimatedPopulationCorrectionMs:F1} " +
                $"GroupDelayMed={_sssCore.PopulationGroupDelayMedianMs:F1} GroupDelayIqr={_sssCore.PopulationGroupDelayIqrMs:F1} " +
                $"Mode={GetCurrentModeLabel()} FPS={_fpsSmoothed:F1}"
            );
        }

        private void RefreshOverlayText(bool isStageActive)
        {
            if (_debugText == null) return;

            int serverMs = Networking.GetServerTimeInMilliseconds();
            float targetMs = _sssCore.DebugTargetStageVideoTime * 1000f;
            float videoMs = _sssCore.DebugCurrentVideoTime * 1000f;
            float seekErrMs = ComputeSeekErrMs(isStageActive);
            float appliedOffsetMs = _sssCore.DebugAppliedOffsetSeconds * 1000f;
            string roleStr = _sssCore.IsPerformer ? "<color=#00FFFF>Perf</color>" : "<color=#AAFFAA>Aud</color>";
            string modeStr = GetCurrentModeLabel();
            string seekErrColor = Mathf.Abs(seekErrMs) <= 20f ? "#00FF88" : (Mathf.Abs(seekErrMs) <= 50f ? "#FFAA00" : "#FF5555");

            string text = $"<b>[SSS Delay HUD]</b> Role:{roleStr} | Mode:<b>{modeStr}</b> | FPS:<b>{_fpsSmoothed:F1}</b> (Flash: Cyan=TargetT / Yellow=VideoT)\n";
            text += $"ServerT: <b>{serverMs} ms</b> | TargetT: <b>{targetMs:F0} ms</b> | VideoT: <b>{videoMs:F0} ms</b> | SeekErr: <color={seekErrColor}><b>{seekErrMs:+0.0;-0.0;0.0} ms</b></color>\n";
            text += $"Offset: <b>{appliedOffsetMs:+0.0;-0.0;0.0} ms</b> | RTT: <b>{_latestRttMs} ms</b> | SimDelay: <b>{_latestSimDelayMs:F1} ms</b> | FinalDelay: <b>{_latestFinalDelayMs:F1} ms</b>\n";
            text += $"Est_d(RTT/2): <b>{_sssCore.NetworkDelay * 1000f:F1} ms</b> | GuardFB:<b>{_sssCore.IsRttGuardFallbackActive}</b> | ForceFB:<b>{_sssCore.ForceFixedFallbackDelay}</b>\n";
            text += $"PopCorr: <b>{(_sssCore.EnablePopulationCorrection ? "ON" : "OFF")}</b> | Applied/Est: <b>{_sssCore.AppliedPopulationCorrectionMs:F1}/{_sssCore.EstimatedPopulationCorrectionMs:F1} ms</b> | GroupDelay: <b>{_sssCore.PopulationGroupDelayMedianMs:F1} ms</b> (IQR:{_sssCore.PopulationGroupDelayIqrMs:F1}) | Upd/Recv: <b>{_sssCore.PopulationUpdateIntervalMs:F0}/{_sssCore.PopulationReceiveIntervalMs:F0} ms</b>";

            _debugText.text = text;
            RefreshPopCorrToggleButton();
        }

        public void OnTogglePopulationCorrectionClicked()
        {
            if (_sssCore == null || _sssCore.IsLoadingOrPlaying) return;
            _sssCore.TogglePopulationCorrection();
            RefreshPopCorrToggleButton();
        }

        private void RefreshPopCorrToggleButton()
        {
            if (_sssCore == null) return;
            bool enabled = _sssCore.EnablePopulationCorrection;
            bool locked = _sssCore.IsLoadingOrPlaying;
            if (_popCorrToggleButton != null)
            {
                _popCorrToggleButton.interactable = !locked;
            }
            if (_popCorrToggleButtonImage != null)
            {
                _popCorrToggleButtonImage.color = enabled
                    ? new Color(0.15f, 0.52f, 0.28f, 0.95f)
                    : new Color(0.24f, 0.27f, 0.34f, 0.95f);
            }
            if (_popCorrToggleButtonText != null)
            {
                _popCorrToggleButtonText.text = enabled
                    ? "人数補正: ON (クリックでOFF)"
                    : "人数補正: OFF (クリックでON)";
            }
        }
    }
}
