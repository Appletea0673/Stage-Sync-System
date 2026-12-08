using UdonSharp;
using UnityEngine;
using VRC.SDK3.Network;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Phase 0 最小計測 ＋ No.22 RTT 方式 独立シャドウモード（読み取り専用）。
    /// SSSCore の状態・オフセットには一切書き込まず、構造化ログ [SSS-RttShadow] のみを出力する。
    /// 上演中（IsStagePlaying）はログ出力を完全停止し、ゼロ負荷原則を維持する。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SSSRttShadowMonitor : UdonSharpBehaviour
    {
        [SerializeField] private SSSCore _sssCore;

        [Header("Shadow RTT Estimator Settings (No.22)")]
        [SerializeField] private int _shadowBaseSystemDelayMs = 180;
        [SerializeField] private int _shadowPerformerHumanOffsetMs = 0;
        [SerializeField] private int _shadowFallbackPerformerMs = 200;
        [SerializeField] private int _maxValidRttMs = 5000;
        [SerializeField] private int _maxRttJumpMs = 500;
        [SerializeField] private int _consecutiveFailThreshold = 3;
        [SerializeField] private float _minSampleIntervalSeconds = 0.25f;

        [Header("Phase 0 Warmup Logging")]
        [SerializeField] private float _warmupLogDurationSeconds = 15.0f;
        [SerializeField] private float _warmupLogIntervalSeconds = 0.5f;

        private const int RttRingCapacity = 5;
        private int[] _rttRing = new int[RttRingCapacity];
        private int _rttRingWriteIdx = 0;
        private int _rttRingCount = 0;
        private int _prevValidRttMs = -1;
        private int _consecutiveFailCount = 0;
        private int _totalGuardAnomalies = 0;
        private bool _shadowFallbackActive = false;

        private float _joinRealtime = 0f;
        private float _lastWarmupLogRt = -10f;
        private float _lastSamplePushRt = -10f;
        private float _shadowConvergeSec = -1f;

        private int _lastObservedRawRtt = -1;
        private float _lastRttChangeRt = -1f;
        private int _rttChangeLogCount = 0;
        private const int ChangeIntervalCap = 32;
        private int[] _changeIntervalsMs = new int[ChangeIntervalCap];
        private int _changeIntervalWriteIdx = 0;
        private int _changeIntervalCount = 0;

        private bool _wasStageActive = false;
        private int _lastResumeSeqSeen = 0;
        private bool _waitingForVideoMove = false;
        private float _resumeStartRt = 0f;
        private float _resumeStartVideoT = 0f;
        private float _lastResumeLagMs = -1f;

        void Start()
        {
            _joinRealtime = Time.realtimeSinceStartup;
            _lastRttChangeRt = _joinRealtime;
            _lastResumeSeqSeen = _sssCore != null ? _sssCore.LocalResumeSeq : 0;
        }

        public int EvaluateRttSamplePure(int rawRttMs, int prevValidRttMs, int maxValidRttMs, int maxJumpMs)
        {
            if (rawRttMs <= 0 || rawRttMs > maxValidRttMs) return 1;
            if (prevValidRttMs > 0 && Mathf.Abs(rawRttMs - prevValidRttMs) > maxJumpMs) return 2;
            return 0;
        }

        public float ComputeShadowRttOffsetMsPure(bool isPerformer, float rttMedMs, bool isFallback, int baseSystemDelayMs, int humanOffsetMs, int fallbackPerformerMs)
        {
            if (isFallback)
            {
                return isPerformer ? (float)fallbackPerformerMs : 0f;
            }
            if (isPerformer)
            {
                return (float)(baseSystemDelayMs + humanOffsetMs) + rttMedMs * 0.5f;
            }
            return -(rttMedMs * 0.5f);
        }

        public float ComputeMedianIntBufferPure(int[] buffer, int count)
        {
            if (buffer == null || count <= 0) return -1f;
            int[] sorted = new int[count];
            for (int i = 0; i < count; i++) sorted[i] = buffer[i];
            for (int i = 1; i < count; i++)
            {
                int key = sorted[i];
                int j = i - 1;
                while (j >= 0 && sorted[j] > key)
                {
                    sorted[j + 1] = sorted[j];
                    j--;
                }
                sorted[j + 1] = key;
            }
            int mid = count / 2;
            if ((count % 2) == 1) return (float)sorted[mid];
            return (sorted[mid - 1] + sorted[mid]) * 0.5f;
        }

        void Update()
        {
            if (_sssCore == null) return;

            float nowRt = Time.realtimeSinceStartup;
            bool isStageActive = _sssCore.IsStagePlaying && !_sssCore.IsWaitingForReady && !_sssCore.IsLoadedStandby;

            // Phase 0: Resume Lag 計測（上演中も軽量に時刻差のみ記録、ログは StageEnd のみ）
            int resumeSeq = _sssCore.LocalResumeSeq;
            if (resumeSeq != _lastResumeSeqSeen)
            {
                _lastResumeSeqSeen = resumeSeq;
                _waitingForVideoMove = true;
                _resumeStartRt = _sssCore.LocalResumeRealtime;
                _resumeStartVideoT = _sssCore.DebugCurrentVideoTime;
                _lastResumeLagMs = -1f;
            }
            if (_waitingForVideoMove)
            {
                float curVt = _sssCore.DebugCurrentVideoTime;
                if (curVt > _resumeStartVideoT + 0.001f)
                {
                    _lastResumeLagMs = (nowRt - _resumeStartRt) * 1000f;
                    _waitingForVideoMove = false;
                }
                else if (nowRt - _resumeStartRt > 2.0f)
                {
                    _lastResumeLagMs = -1f;
                    _waitingForVideoMove = false;
                }
            }

            if (isStageActive && !_wasStageActive)
            {
                _wasStageActive = true;
                EmitStageBoundaryLog("StageStart");
                return;
            }
            if (!isStageActive && _wasStageActive)
            {
                _wasStageActive = false;
                EmitStageBoundaryLog("StageEnd");
            }

            // 上演中はログ出力・サンプリングとも完全停止（ゼロ負荷原則）
            if (isStageActive) return;

            int rawRtt = Stats.RoundTripTime;
            float rttVar = Stats.RoundTripVariance;

            bool rttChanged = (rawRtt != _lastObservedRawRtt);
            if (rttChanged)
            {
                if (_lastObservedRawRtt >= 0)
                {
                    int dtMs = Mathf.RoundToInt((nowRt - _lastRttChangeRt) * 1000f);
                    _changeIntervalsMs[_changeIntervalWriteIdx] = dtMs;
                    _changeIntervalWriteIdx = (_changeIntervalWriteIdx + 1) % ChangeIntervalCap;
                    if (_changeIntervalCount < ChangeIntervalCap) _changeIntervalCount++;

                    if (_rttChangeLogCount < 60)
                    {
                        _rttChangeLogCount++;
                        Debug.Log($"[SSS-RttShadow] Ev=RttChange ElapsedSec={nowRt - _joinRealtime:F2} PrevRtt={_lastObservedRawRtt} NewRtt={rawRtt} DeltaMs={dtMs} RttVar={rttVar:F2}");
                    }
                }
                _lastObservedRawRtt = rawRtt;
                _lastRttChangeRt = nowRt;
            }

            if (rttChanged || (nowRt - _lastSamplePushRt >= _minSampleIntervalSeconds))
            {
                _lastSamplePushRt = nowRt;
                int eval = EvaluateRttSamplePure(rawRtt, _prevValidRttMs, _maxValidRttMs, _maxRttJumpMs);
                if (eval == 0)
                {
                    _prevValidRttMs = rawRtt;
                    _consecutiveFailCount = 0;
                    _shadowFallbackActive = false;
                    _rttRing[_rttRingWriteIdx] = rawRtt;
                    _rttRingWriteIdx = (_rttRingWriteIdx + 1) % RttRingCapacity;
                    if (_rttRingCount < RttRingCapacity) _rttRingCount++;
                    if (_shadowConvergeSec < 0f && _rttRingCount >= 3)
                    {
                        _shadowConvergeSec = nowRt - _joinRealtime;
                    }
                }
                else
                {
                    _consecutiveFailCount++;
                    _totalGuardAnomalies++;
                    if (!_shadowFallbackActive && _consecutiveFailCount >= _consecutiveFailThreshold)
                    {
                        _shadowFallbackActive = true;
                        Debug.Log($"[SSS-RttShadow] Ev=GuardTriggered Reason={(eval == 1 ? "Range" : "Jump")} RawRtt={rawRtt} PrevRtt={_prevValidRttMs} FailCount={_consecutiveFailCount}");
                    }
                }
            }

            float elapsed = nowRt - _joinRealtime;
            if (elapsed <= _warmupLogDurationSeconds && (nowRt - _lastWarmupLogRt >= _warmupLogIntervalSeconds))
            {
                _lastWarmupLogRt = nowRt;
                float medRtt = ComputeMedianIntBufferPure(_rttRing, _rttRingCount);
                float rttHalf = medRtt > 0f ? medRtt * 0.5f : 0f;
                float legacyDelayMs = _sssCore.NetworkDelay * 1000f;
                Debug.Log($"[SSS-RttShadow] Ev=Warmup ElapsedSec={elapsed:F2} RawRtt={rawRtt} RttVar={rttVar:F2} ShadowMedRttMs={medRtt:F1} ShadowRttHalfMs={rttHalf:F1} LegacyDelayMs={legacyDelayMs:F1} DeltaLegacyMinusRttHalfMs={legacyDelayMs - rttHalf:F1} ValidSamples={_rttRingCount} GuardFallback={_shadowFallbackActive} GuardFailCount={_consecutiveFailCount}");
            }
        }

        private void EmitStageBoundaryLog(string evName)
        {
            float medRtt = ComputeMedianIntBufferPure(_rttRing, _rttRingCount);
            float rttHalf = medRtt > 0f ? medRtt * 0.5f : 0f;
            bool isFallback = _shadowFallbackActive || _rttRingCount <= 0;
            float shadowOffsetMs = ComputeShadowRttOffsetMsPure(_sssCore.IsPerformer, medRtt, isFallback, _shadowBaseSystemDelayMs, _shadowPerformerHumanOffsetMs, _shadowFallbackPerformerMs);
            float legacyDelayMs = _sssCore.NetworkDelay * 1000f;
            float legacyOffsetMs = _sssCore.DebugAppliedOffsetSeconds * 1000f;
            float chgMedMs = ComputeMedianIntBufferPure(_changeIntervalsMs, _changeIntervalCount);

            Debug.Log(
                $"[SSS-RttShadow] Ev={evName} Role={(_sssCore.IsPerformer ? "Perf" : "Aud")} " +
                $"ShadowMedRttMs={medRtt:F1} ShadowRttHalfMs={rttHalf:F1} ShadowOffsetMs={shadowOffsetMs:F1} ShadowFallback={isFallback} " +
                $"LegacyDelayMs={legacyDelayMs:F1} LegacyOffsetMs={legacyOffsetMs:F1} DeltaLegacyMinusRttHalfMs={legacyDelayMs - rttHalf:F1} " +
                $"ResumeLagMs={_lastResumeLagMs:F1} VerifySeekDiffMs={_sssCore.LastVerifySeekDiffMs:F1} VerifySeekDidSeek={_sssCore.LastVerifySeekDidSeek} " +
                $"oRepMs={_sssCore.StageRepPerformerOffsetMs} WaitMs={_sssCore.LastStaggeredWaitMs} SeekJoin={_sssCore.LastStartWasSeekJoin} " +
                $"RttChangeMedMs={chgMedMs:F1} RttChangeCount={_changeIntervalCount} ConvergeSec={_shadowConvergeSec:F2} GuardAnom={_totalGuardAnomalies}"
            );
        }
    }
}
