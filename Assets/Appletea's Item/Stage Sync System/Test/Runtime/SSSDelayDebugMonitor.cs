using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Data;
using VRC.SDK3.Network;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// 遅延時間補正検証用デバッグモニター（APIプローブ、SimulationTimeサンプリング、構造化ログ、録画HUD、自動ケース切替）
    /// SSSCoreに対して片方向参照のみで動作し、検証完了後は本スクリプトとシーン上のGameObjectを削除するだけで完全に除去可能。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class SSSDelayDebugMonitor : UdonSharpBehaviour
    {
        [SerializeField] private SSSCore _sssCore;
        [SerializeField] private SSSMechanicalSyncTrigger _mechanicalTrigger;
        [SerializeField] private Text _debugText;
        [SerializeField] private Image _syncFlashImage;
        [SerializeField] private Image _videoFlashImage;
        [SerializeField] private Text _autoRotateButtonText;
        [SerializeField] private Button _nextCaseButton;
        [SerializeField] private Button _resetCaseButton;
        [SerializeField] private float _uiUpdateInterval = 0.05f;
        [SerializeField] private float _probeLogInterval = 2.0f;
        [SerializeField] private float _simSampleInterval = 0.15f;
        [SerializeField] private float _shadowMethodBFixedLeadMs = 400f;

        [UdonSynced] private int _syncedTestCaseIndex = 0; // 0=Exp1_TargetT_Min3, 1=Exp4A_VideoT_Min3, 2=Exp4B_VideoT_MethodA
        [UdonSynced] private bool _syncedAutoRotateEnabled = true;
        [UdonSynced] private int _syncedRunNumber = 1;

        private const int SimBufferCapacity = 9;
        private int[] _simSampleValuesMs = new int[SimBufferCapacity];
        private int[] _simSampleTimesMs = new int[SimBufferCapacity];
        private int _simSampleCount = 0;
        private int _simSampleWriteIdx = 0;

        private float _lastUiUpdateTime = 0f;
        private float _lastProbeLogTime = -999f;
        private float _lastSimSampleTime = -999f;
        private bool _wasStageActive = false;
        private float _stageStartTime = 0f;
        private bool _wasCalibrationInSession = false;

        private int _lastPolledSampleSeq = 0;
        private float _lastLoggedEstDMs = -9999f;
        private float _lastLoggedShadowEstDMs = -9999f;
        private float _lastLoggedOffsetMs = -99999f;

        private float _latestSimDelayMs = -1f;
        private float _latestFinalDelayMs = -1f;
        private int _latestRttMs = -1;
        private float _latestRttVar = -1f;

        private float _estLMs = -1f;
        private float _estLIqrMs = 0f;
        private int _estLSampleCount = 0;
        private int _estLAgeMs = 0;

        private float _shadowOffsetBMs = 0f;
        private float _shadowOffsetCMs = 0f;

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

        public int GetExpectedEstimatorModeForCasePure(int caseIndex)
        {
            return caseIndex == 2 ? 1 : 0;
        }

        public int GetExpectedTimeSourceForCasePure(int caseIndex)
        {
            return caseIndex == 0 ? 0 : 1;
        }

        public int GetNextCaseIndexPure(int currentCaseIndex)
        {
            return (currentCaseIndex + 1) % 3;
        }

        public string GetCaseNamePure(int caseIndex)
        {
            if (caseIndex == 0) return "Exp1_TargetT_Min3";
            if (caseIndex == 1) return "Exp4A_VideoT_Min3";
            if (caseIndex == 2) return "Exp4B_VideoT_MethodA";
            return "Unknown";
        }

        void Start()
        {
            ApplyCurrentTestCase();
            UpdateControlButtonsVisual(false);
        }

        public override void OnDeserialization()
        {
            ApplyCurrentTestCase();
            bool isStageActive = _sssCore != null && _sssCore.IsStagePlaying && !_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby;
            UpdateControlButtonsVisual(isStageActive);
        }

        private void ApplyCurrentTestCase()
        {
            int estMode = GetExpectedEstimatorModeForCasePure(_syncedTestCaseIndex);
            int timeSrc = GetExpectedTimeSourceForCasePure(_syncedTestCaseIndex);
            if (_sssCore != null)
            {
                _sssCore.SetDelayEstimatorMode(estMode);
            }
            if (_mechanicalTrigger != null)
            {
                _mechanicalTrigger.SetTimeSourceMode(timeSrc);
            }
        }

        private void UpdateControlButtonsVisual(bool isStageActive)
        {
            if (_autoRotateButtonText != null)
            {
                _autoRotateButtonText.text = _syncedAutoRotateEnabled ? "Auto: ON" : "Auto: OFF";
            }
            bool idle = !isStageActive && (_sssCore == null || (!_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby));
            if (_nextCaseButton != null) _nextCaseButton.interactable = idle;
            if (_resetCaseButton != null) _resetCaseButton.interactable = idle;
        }

        public void OnToggleAutoRotateClicked()
        {
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            _syncedAutoRotateEnabled = !_syncedAutoRotateEnabled;
            RequestSerialization();
            bool isStageActive = _sssCore != null && _sssCore.IsStagePlaying && !_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby;
            UpdateControlButtonsVisual(isStageActive);
        }

        public void OnNextTestCaseClicked()
        {
            if (_sssCore != null && (_sssCore.IsStagePlaying || _sssCore.IsWaitingForReady || _sssCore.IsLoadedStandby)) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            _syncedTestCaseIndex = GetNextCaseIndexPure(_syncedTestCaseIndex);
            _syncedRunNumber++;
            ApplyCurrentTestCase();
            RequestSerialization();
            UpdateControlButtonsVisual(false);
        }

        public void OnResetTestCaseClicked()
        {
            if (_sssCore != null && (_sssCore.IsStagePlaying || _sssCore.IsWaitingForReady || _sssCore.IsLoadedStandby)) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            _syncedTestCaseIndex = 0;
            _syncedRunNumber = 1;
            ApplyCurrentTestCase();
            RequestSerialization();
            UpdateControlButtonsVisual(false);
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
                _stageStartTime = Time.time;
                _wasCalibrationInSession = _mechanicalTrigger == null || _mechanicalTrigger.IsCalibrationDirectionPlaying();
                UpdateControlButtonsVisual(true);
                SampleApiProbes();
                EmitStructuredDelayLog("StageStart", "-", 0, 0, 0f);
            }
            else if (!isStageActive && _wasStageActive)
            {
                _wasStageActive = false;
                SampleApiProbes();
                EmitStructuredDelayLog("StageEnd", "-", 0, 0, 0f);

                if (_syncedAutoRotateEnabled && Networking.IsOwner(gameObject) && (Time.time - _stageStartTime >= 2.0f) && _wasCalibrationInSession)
                {
                    _syncedTestCaseIndex = GetNextCaseIndexPure(_syncedTestCaseIndex);
                    _syncedRunNumber++;
                    ApplyCurrentTestCase();
                    RequestSerialization();
                }
                UpdateControlButtonsVisual(false);
            }

            // 上演中は一切のログ出力・サンプリングを行わない（負荷ゼロ原則）
            if (!isStageActive)
            {
                if (Time.time - _lastSimSampleTime >= _simSampleInterval)
                {
                    _lastSimSampleTime = Time.time;
                    SampleApiProbes();
                    UpdateShadowMethodBC();
                }

                PollRawSamplesFromCore();

                float estDMs = _sssCore.NetworkDelay * 1000f;
                float shadowEstDMs = _sssCore.ShadowMethodADelaySeconds * 1000f;
                if (Mathf.Abs(estDMs - _lastLoggedEstDMs) >= 0.5f || Mathf.Abs(shadowEstDMs - _lastLoggedShadowEstDMs) >= 0.5f)
                {
                    _lastLoggedEstDMs = estDMs;
                    _lastLoggedShadowEstDMs = shadowEstDMs;
                    EmitStructuredDelayLog("Estimate", "-", 0, 0, 0f);
                }

                float appliedOffsetMs = _sssCore.DebugAppliedOffsetSeconds * 1000f;
                if (Mathf.Abs(appliedOffsetMs - _lastLoggedOffsetMs) >= 0.5f)
                {
                    _lastLoggedOffsetMs = appliedOffsetMs;
                    EmitStructuredDelayLog("Apply", "-", 0, 0, 0f);
                }

                if (Time.time - _lastProbeLogTime >= _probeLogInterval)
                {
                    _lastProbeLogTime = Time.time;
                    EmitStructuredDelayLog("Probe", "-", 0, 0, 0f);
                }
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
            _latestRttVar = Stats.RoundTripVariance;

            VRCPlayerApi targetPlayer = FindProbeTargetPlayer();
            if (Utilities.IsValid(targetPlayer))
            {
                float simTime = Networking.SimulationTime(targetPlayer);
                _latestSimDelayMs = (Time.realtimeSinceStartup - simTime) * 1000f;
                _latestFinalDelayMs = Stats.FinalDelay(targetPlayer) * 1000f;

                int nowServerMs = Networking.GetServerTimeInMilliseconds();
                _simSampleValuesMs[_simSampleWriteIdx] = Mathf.RoundToInt(_latestSimDelayMs);
                _simSampleTimesMs[_simSampleWriteIdx] = nowServerMs;
                _simSampleWriteIdx = (_simSampleWriteIdx + 1) % SimBufferCapacity;
                if (_simSampleCount < SimBufferCapacity) _simSampleCount++;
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

        private void UpdateShadowMethodBC()
        {
            if (_simSampleCount <= 0)
            {
                _estLMs = -1f;
                _estLIqrMs = 0f;
                _estLSampleCount = 0;
                _estLAgeMs = 0;
                _shadowOffsetBMs = 0f;
                _shadowOffsetCMs = 0f;
                return;
            }

            int nowServerMs = Networking.GetServerTimeInMilliseconds();
            int[] freshVals = new int[_simSampleCount];
            int freshCount = 0;
            int maxAge = 0;
            for (int i = 0; i < _simSampleCount; i++)
            {
                int age = _sssCore.ComputeServerDeltaMs(nowServerMs, _simSampleTimesMs[i]);
                if (age >= -5000 && age <= 60000)
                {
                    freshVals[freshCount++] = _simSampleValuesMs[i];
                    if (age > maxAge) maxAge = age;
                }
            }

            if (freshCount <= 0)
            {
                _estLMs = -1f;
                _estLSampleCount = 0;
                return;
            }

            _estLMs = _sssCore.ComputeMedianFromBuffer(freshVals, freshCount);
            _estLIqrMs = _sssCore.ComputeIQRFromBuffer(freshVals, freshCount);
            _estLSampleCount = freshCount;
            _estLAgeMs = maxAge;

            if (_sssCore.IsPerformer)
            {
                _shadowOffsetBMs = _shadowMethodBFixedLeadMs;
                _shadowOffsetCMs = _sssCore.BaseSystemDelayMs + (_sssCore.ShadowMethodADelaySeconds * 1000f);
            }
            else
            {
                _shadowOffsetBMs = _shadowMethodBFixedLeadMs - _estLMs;

                float perfLeadMs = _sssCore.BaseSystemDelayMs;
                DataList perfList = _sssCore.PerformerPlayerIds;
                if (perfList != null && perfList.Count > 0)
                {
                    int[] leads = new int[perfList.Count];
                    int leadCount = 0;
                    for (int i = 0; i < perfList.Count; i++)
                    {
                        float dPerf = _sssCore.EstimatePlayerServerDelayMs(perfList[i].Int);
                        if (dPerf >= 0f)
                        {
                            leads[leadCount++] = Mathf.RoundToInt(_sssCore.BaseSystemDelayMs + dPerf);
                        }
                    }
                    if (leadCount > 0)
                    {
                        perfLeadMs = _sssCore.ComputeMedianFromBuffer(leads, leadCount);
                    }
                }
                _shadowOffsetCMs = perfLeadMs - _estLMs;
            }
        }

        private void PollRawSamplesFromCore()
        {
            int currentSeq = _sssCore.RecentSampleSeq;
            int cap = _sssCore.RecentSampleRingCapacity;
            if (currentSeq <= _lastPolledSampleSeq || cap <= 0) return;

            int startSeq = Mathf.Max(_lastPolledSampleSeq, currentSeq - cap);
            for (int seq = startSeq; seq < currentSeq; seq++)
            {
                int slot = seq % cap;
                int sId = _sssCore.GetRecentSampleSender(slot);
                int rId = _sssCore.GetRecentSampleReceiver(slot);
                int raw = _sssCore.GetRecentSampleRawMs(slot);
                int filt = _sssCore.GetRecentSampleFilteredMedMs(slot);
                float skew = _sssCore.GetRecentSampleSkewMs(slot);
                EmitStructuredDelayLog("Sample", $"{sId}->{rId}", raw, filt, skew);
            }
            _lastPolledSampleSeq = currentSeq;
        }

        private string GetCurrentModeLabel()
        {
            if (_sssCore.IsCurrentlyUsingFallbackDelay()) return "Fallback";
            if (_sssCore.DelayEstimatorMode == 1) return _sssCore.ShadowMethodAConfident ? "MethodA" : "Fallback";
            return "Operational";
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

        private void EmitStructuredDelayLog(string evName, string pairStr, int rawMs, int filtMs, float skewMs)
        {
            int serverMs = Networking.GetServerTimeInMilliseconds();
            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            string roleStr = _sssCore.IsPerformer ? "Perf" : "Aud";
            float estDMs = _sssCore.NetworkDelay * 1000f;
            float estDAMs = _sssCore.ShadowMethodADelaySeconds * 1000f;
            float offsetMs = _sssCore.DebugAppliedOffsetSeconds * 1000f;
            float shadowOffAMs = _sssCore.DebugShadowMethodAOffsetSeconds * 1000f;
            string modeStr = GetCurrentModeLabel();
            bool isStageActive = _sssCore.IsStagePlaying && !_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby;
            float targetMs = _sssCore.DebugTargetStageVideoTime * 1000f;
            float videoMs = _sssCore.DebugCurrentVideoTime * 1000f;
            float seekErrMs = ComputeSeekErrMs(isStageActive);
            int timeSrc = GetExpectedTimeSourceForCasePure(_syncedTestCaseIndex);
            int estMode = GetExpectedEstimatorModeForCasePure(_syncedTestCaseIndex);

            Debug.Log(
                $"[SSS-Delay] T={serverMs} Me={localId} Role={roleStr} Ev={evName} " +
                $"Case={_syncedTestCaseIndex} CaseName={GetCaseNamePure(_syncedTestCaseIndex)} TimeSrc={(timeSrc == 0 ? "TargetT" : "VideoT")} EstMode={(estMode == 1 ? "MethodA" : "LegacyMin3")} Run={_syncedRunNumber} AutoRot={(_syncedAutoRotateEnabled ? "ON" : "OFF")} " +
                $"Pair={pairStr} Raw={rawMs} Filtered={filtMs} Skew={skewMs:F1} " +
                $"SimDelay={_latestSimDelayMs:F1} FinalDelay={_latestFinalDelayMs:F1} Rtt={_latestRttMs} RttVar={_latestRttVar:F2} " +
                $"Est_d={estDMs:F1} Est_dA={estDAMs:F1} Est_L={_estLMs:F1} IQR={_sssCore.ShadowMethodAIqrMs:F1} " +
                $"Samples={_sssCore.ShadowMethodAMinEdgeSamples} Age={_sssCore.ShadowMethodAAgeMs} " +
                $"Offset={offsetMs:F1} ShadowOffsetA={shadowOffAMs:F1} ShadowOffsetB={_shadowOffsetBMs:F1} ShadowOffsetC={_shadowOffsetCMs:F1} " +
                $"TargetT={targetMs:F0} VideoT={videoMs:F0} SeekErr={seekErrMs:F1} " +
                $"BeaconIdx={_sssCore.LocalBeaconIndex} Slots={_sssCore.BeaconPlayerId0}/{_sssCore.BeaconPlayerId1}/{_sssCore.BeaconPlayerId2} " +
                $"PingSent={_sssCore.LocalBeaconPingSentCount} RelaySent={_sssCore.LocalBeaconRelaySentCount} " +
                $"Mode={modeStr} FPS={_fpsSmoothed:F1}"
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
            float shadowAMs = _sssCore.DebugShadowMethodAOffsetSeconds * 1000f;
            string roleStr = _sssCore.IsPerformer ? "<color=#00FFFF>Perf</color>" : "<color=#AAFFAA>Aud</color>";
            string modeStr = GetCurrentModeLabel();
            string confStr = _sssCore.ShadowMethodAConfident ? "<color=#00FF88>OK</color>" : "<color=#FFAA00>LOW</color>";
            string seekErrColor = Mathf.Abs(seekErrMs) <= 20f ? "#00FF88" : (Mathf.Abs(seekErrMs) <= 50f ? "#FFAA00" : "#FF5555");
            string caseName = GetCaseNamePure(_syncedTestCaseIndex);

            string text = $"<b>[SSS Delay HUD]</b> <color=#FFD700>Case [{_syncedTestCaseIndex + 1}/3] {caseName}</color> | Run:<b>#{_syncedRunNumber}</b> | AutoRot:<b>{(_syncedAutoRotateEnabled ? "ON" : "OFF")}</b>\n";
            text += $"Role:{roleStr} Mode:<b>{modeStr}</b> FPS:<b>{_fpsSmoothed:F1}</b> (Flash: Cyan=TargetT / Yellow=VideoT)\n";
            text += $"ServerT: <b>{serverMs} ms</b> | TargetT: <b>{targetMs:F0} ms</b> | VideoT: <b>{videoMs:F0} ms</b> | SeekErr: <color={seekErrColor}><b>{seekErrMs:+0.0;-0.0;0.0} ms</b></color>\n";
            text += $"Offset: <b>{appliedOffsetMs:+0.0;-0.0;0.0} ms</b> | SimDelay: <b>{_latestSimDelayMs:F1} ms</b> (Med9:{_estLMs:F1} IQR:{_estLIqrMs:F1} N:{_estLSampleCount}) | FinalDelay: <b>{_latestFinalDelayMs:F1} ms</b>\n";
            text += $"RTT: <b>{_latestRttMs} ms</b> | RttVar: <b>{_latestRttVar:F2}</b> | Outliers:{_sssCore.DirectedOutlierCount} SkewAnom:{_sssCore.ClockSkewAnomalyCount} RejRPC:{_sssCore.RejectedLatencyRpcCount}\n";
            text += $"Est_d(Min3): <b>{_sssCore.NetworkDelay * 1000f:F1} ms</b> | Est_dA(Med9): <b>{_sssCore.ShadowMethodADelaySeconds * 1000f:F1} ms</b> (IQR:{_sssCore.ShadowMethodAIqrMs:F1} N:{_sssCore.ShadowMethodAMinEdgeSamples} Age:{_sssCore.ShadowMethodAAgeMs}ms Conf:{confStr})\n";
            text += $"ShadowOffsets -> A:<b>{shadowAMs:+0.0;-0.0;0.0}</b> | B(F={_shadowMethodBFixedLeadMs:F0}):<b>{_shadowOffsetBMs:+0.0;-0.0;0.0}</b> | C:<b>{_shadowOffsetCMs:+0.0;-0.0;0.0}</b> ms";

            _debugText.text = text;
        }
    }
}
