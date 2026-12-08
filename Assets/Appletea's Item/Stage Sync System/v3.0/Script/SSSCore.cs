using System;
using UnityEngine;
using UnityEngine.Playables;
using VRC.SDKBase;
using VRC.SDK3.Data;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Network;
using VRC.SDK3.Video.Components.Base;
using VRC.SDK3.UdonNetworkCalling;
using VRC.Udon.Common.Interfaces;
#if SSS_YAMAPLAYER
using Yamadev.YamaStream;
#endif
#if SSS_IWASYNC
using HoshinoLabs.IwaSync3.Udon;
#endif
using UdonSharp;

namespace AppleteaSystems.StageSyncSystem
{
    public enum VideoPlayerType
    {
        YamaPlayer,
        IwaSync
    }

    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class SSSCore : UdonSharpBehaviour
    {
        [Header("Video Player Core")]
#if SSS_YAMAPLAYER
        [SerializeField]
        [Tooltip("YamaPlayer")]
        Controller YamaPlayer_controller;
#endif

#if SSS_IWASYNC
        [SerializeField]
        [Tooltip("IwaSync3")]
        VideoCore Iwasync_core;
#endif

        [SerializeField, HideInInspector]
        SSSYamaBridge _yamaBridge;

        [SerializeField, HideInInspector]
        SSSIwaSyncBridge _iwaSyncBridge;

        [SerializeField, HideInInspector]
        SSSUIController _uiController;

        [SerializeField, HideInInspector]
        SSSPerformerUIController _performerUIController;

        [Header("General Settings")]
        [SerializeField]
        DirectionObject[] _directions;

        [SerializeField]
        VideoPlayerType _videoPlayerType = VideoPlayerType.YamaPlayer;

        [Header("Performer Object Toggle")]
        [SerializeField]
        [Tooltip("演者エリア内でのみ有効化するオブジェクト群（演者時 ON / 観客時 OFF）")]
        GameObject[] _performerEnableObjects;

        [SerializeField]
        [Tooltip("演者エリア内でのみ無効化するオブジェクト群（演者時 OFF / 観客時 ON）")]
        GameObject[] _performerDisableObjects;

        [Header("Manual Parameters")]
        [SerializeField]
        [Tooltip("Milliseconds (VRChat avatar IK interpolation & pipeline base delay added to dynamic latency calculation, 0-500ms)")]
        int BaseSystemDelay = 180;

        [SerializeField]
        [Tooltip("Milliseconds (Performer human reaction offset, -150 to +150ms recommended, hard limit +/-200ms)")]
        int _performerHumanOffsetMs = 0;

        [SerializeField]
        [Tooltip("Milliseconds (Fallback performer lead when dynamic latency calculation is unavailable or forced to fallback)")]
        int AudienceDelays = 200;

        [SerializeField]
        [Tooltip("Timeline sync drift threshold in seconds")]
        float SyncAccuracy = 0.04f;

        [SerializeField]
        [Tooltip("Maximum seconds to wait for all players to finish loading the video")]
        float ReadyTimeout = 25.0f;

        [SerializeField, Range(0f, 100f)]
        [Tooltip("Percentage of players failing to load required to abort stage playback (0-100%)")]
        float ErrorAbortThreshold = 50.0f;

        // Synced Variables
        [UdonSynced, FieldChangeCallback(nameof(PlayingObjectIndex))]
        int _playingObjectIndex = -1;

        [UdonSynced]
        bool _isWaitingForReady = false;

        [UdonSynced]
        bool _isLoadedStandby = false;

        [UdonSynced]
        bool _isStagePlaying = false;

        [UdonSynced]
        int _playbackSessionId = 0;

        [UdonSynced]
        int _stageStartServerTime = 0;

        [UdonSynced]
        bool _stageStartedInFallback = false;

        [UdonSynced]
        int _stageRepPerformerOffsetMs = 0;

        [UdonSynced]
        int _beaconPlayerId0 = -1;

        [UdonSynced]
        int _beaconPlayerId1 = -1;

        [UdonSynced]
        int _beaconPlayerId2 = -1;

        // Local Variables
        bool _isPerformer = false;
        bool _isInsidePerformerArea = false;
        const uint _MODE_VIDEO = 0x00000010;
        const uint _MODE_STREAM = 0x00000020;
        const float _VRC_VIDEO_LOAD_COOLDOWN = 5.25f;
        const float _VIDEO_SEEK_THRESHOLD = 0.005f;
        const float _AVPRO_SEEK_LAG_COMPENSATION = 0.034f;
        float _volumeTemp = 0.5f;
        bool _isMutedBySSS = false;
        int _activeDirectionIndex = -1;
        int _localLoadingSessionId = -1;
        int _localReadySessionId = -1;
        int _localErrorSessionId = -1;
        int _localStartedSessionId = -1;
        float _loadingStartTime = 0f;
        float _lastVideoPlayUrlTime = -10f;
        int _pendingLoadSessionId = -1;
        int _nonOwnerYamaFallbackSessionId = -1;
        int _nonOwnerIwaFallbackSessionId = -1;
        bool _isWaitingForCooldownLoad = false;
        bool _isInternalVideoStop = false;
        bool _pendingForceLaunchWhenOwnerReady = false;
        int _pendingForceLaunchSessionId = -1;
        bool _isLoadingPollScheduled = false;
        float _lastLatencyRecalcTime = -10f;
        bool _isLatencyRecalcScheduled = false;
        string _lastAbortReason = "";
        string _lastVideoErrorSummary = "";
        int _playbackLatencyRpcCount = 0;
        int _postStageLatencyRecalcCount = 0;
        bool _forcedPerformerBeaconActivatedInSession = false;
        bool _forcedPerformerBeaconRestoredAfterSession = false;

        // Ready & Error Tracking (Owner / All)
        DataList _expectedPlayerIds = new DataList();
        DataList _readyPlayerIds = new DataList();
        DataList _failedPlayerIds = new DataList();
        DataList _performerPlayerIds = new DataList();

        // Latency Calculation (Bidirectional clock-skew-canceled triangulation & 2-player pair method via NetworkCallable)
        DataDictionary _pairDelays = new DataDictionary();
        DataDictionary _directedPairDelays = new DataDictionary();
        DataDictionary _directedPairPrev1 = new DataDictionary();
        DataDictionary _directedPairPrev2 = new DataDictionary();
        DataList _knownPlayers = new DataList();
        float _networkDelay = 0f;
        bool _hasMeasuredNetworkDelay = false;
        bool _isStageOffsetLocked = false;
        bool _hasPendingLatencyUpdate = false;

        // UI / Force Launch / Fallback Settings
        bool _ignoreThresholdError = false;
        bool _ignorePerformerError = false;

        [Header("Video Error Recovery (UnityVideoPlayer Fallback)")]
        [SerializeField] bool _enableUnityVideoPlayerFallback = true;
        [SerializeField] bool _forceUnityVideoPlayer = false;
        [UdonSynced] bool _useUnityVideoPlayerForSession = false;

        [Header("Runtime URL Override (Synced)")]
        [UdonSynced] int[] _overrideUrlIndices = new int[0];
        [UdonSynced] VRCUrl[] _overrideUrlValues = new VRCUrl[0];

        int _avProErrorCountInSession = 0;
        bool _hasFallenBackInSession = false;
        bool _useFallbackDelay = false;

        [Header("RTT Delay Estimator (Phase 2 / No.22)")]
        [SerializeField] bool _useRttDelayEstimator = true;
        [SerializeField] bool _forceFixedFallbackDelay = false;
        [SerializeField] float _rttSampleIntervalSeconds = 1.0f;
        [SerializeField] int _rttMaxValidMs = 5000;
        [SerializeField] int _rttMaxJumpMs = 500;
        [SerializeField] int _rttGuardFailThreshold = 3;

        const int RttRingCapacity = 5;
        int[] _rttRing = new int[RttRingCapacity];
        int _rttRingCount = 0;
        int _rttRingWriteIdx = 0;
        int _rttPrevValidMs = -1;
        int _rttConsecutiveFailCount = 0;
        bool _rttGuardFallbackActive = false;
        bool _isRttPollScheduled = false;
        float _rttMedianMs = -1f;
        int _lastReportedPerformerOffsetMs = -99999;

        [Header("Observability (Structured Logging)")]
        [SerializeField] bool _enableStructuredLog = false;

        [Header("Delay Estimator (Shadow / A-B Testing)")]
        [SerializeField] int _delayEstimatorMode = 0; // 0 = LegacyMin3_ShadowMethodA (Default), 1 = MethodA_MedianConfidence
        [SerializeField] int _methodAMaxSampleAgeMs = 60000;
        [SerializeField] float _methodAMaxIqrMs = 60f;
        [SerializeField] int _methodAMinDirectedSamples = 3;

        [Header("Audience Staggered Start (No.23)")]
        [SerializeField] bool _enableAudienceStaggeredStart = true;
        [SerializeField] int _repPerformerOffsetMode = 0; // 0 = Max (Provisional), 1 = Median
        [SerializeField] int _repPerformerOffsetCapMs = 1000;
        [SerializeField] float _verifySeekDelaySeconds = 1.75f;
        [SerializeField] float _verifySeekAudienceLateThresholdSec = 0.100f;
        [SerializeField] float _verifySeekAudienceEarlyThresholdSec = 0.050f;
        [SerializeField] float _verifySeekPerformerThresholdSec = 0.250f;

        DataDictionary _performerReportedOffsetsMs = new DataDictionary();
        bool _isWaitingForStaggeredStart = false;
        int _staggeredStartSessionId = -1;
        int _verifySeekSessionId = -1;
        int _localStageRepPerformerOffsetMs = 0;
        int _lastStaggeredWaitMs = 0;
        bool _lastStartWasSeekJoin = false;
        float _localResumeRealtime = 0f;
        int _localResumeSeq = 0;
        float _lastVerifySeekDiffMs = 0f;
        bool _lastVerifySeekDidSeek = false;

        const int DirectedHistoryCapacity = 9;
        DataDictionary _directedHistoryValues = new DataDictionary();
        DataDictionary _directedHistoryTimes = new DataDictionary();
        DataDictionary _directedMedianDelays = new DataDictionary();
        DataDictionary _directedMedianTimestamps = new DataDictionary();
        DataDictionary _directedMedianSampleCounts = new DataDictionary();
        DataDictionary _undirectedMedianDelays = new DataDictionary();
        DataDictionary _undirectedMedianTimestamps = new DataDictionary();
        DataDictionary _pairSkewMs = new DataDictionary();
        int _directedOutlierCount = 0;
        int _clockSkewAnomalyCount = 0;
        int _rejectedLatencyRpcCount = 0;
        int _localBeaconPingSentCount = 0;
        int _localBeaconRelaySentCount = 0;

        float _shadowMethodADelaySeconds = 0f;
        bool _shadowMethodAValid = false;
        bool _shadowMethodAConfident = false;
        int _shadowMethodACandidateCount = 0;
        float _shadowMethodAIqrMs = 0f;
        int _shadowMethodAAgeMs = 0;
        int _shadowMethodAMinEdgeSamples = 0;

        const int RecentSampleRingSize = 16;
        int _recentSampleSeq = 0;
        int[] _recentSampleServerTime = new int[RecentSampleRingSize];
        int[] _recentSampleSender = new int[RecentSampleRingSize];
        int[] _recentSampleReceiver = new int[RecentSampleRingSize];
        int[] _recentSampleRawMs = new int[RecentSampleRingSize];
        int[] _recentSampleFilteredMin3Ms = new int[RecentSampleRingSize];
        int[] _recentSampleFilteredMedMs = new int[RecentSampleRingSize];
        float[] _recentSampleSkewMs = new float[RecentSampleRingSize];
        bool[] _recentSampleOutlier = new bool[RecentSampleRingSize];

        #region Accessor

        public DirectionObject[] Directions
        {
            get => _directions;
            set => _directions = value;
        }

#if SSS_YAMAPLAYER
        public Controller YamaPlayerController
        {
            get => YamaPlayer_controller;
            set => YamaPlayer_controller = value;
        }
#endif

#if SSS_IWASYNC
        public VideoCore IwasyncCore
        {
            get => Iwasync_core;
            set => Iwasync_core = value;
        }
#endif

        public SSSYamaBridge YamaBridge
        {
            get => _yamaBridge;
            set => _yamaBridge = value;
        }

        public SSSIwaSyncBridge IwaSyncBridge
        {
            get => _iwaSyncBridge;
            set => _iwaSyncBridge = value;
        }

        public SSSUIController UIController
        {
            get => _uiController;
            set => _uiController = value;
        }

        public SSSPerformerUIController PerformerUIController
        {
            get => _performerUIController;
            set => _performerUIController = value;
        }

        public VideoPlayerType PlayerType
        {
            get => _videoPlayerType;
            set => _videoPlayerType = value;
        }

        public float NetworkDelay => _networkDelay;
        public int PlaybackSessionId => _playbackSessionId;
        public bool IsWaitingForReady => _isWaitingForReady;
        public bool IsLoadedStandby => _isLoadedStandby;
        public bool IsStagePlaying => _isStagePlaying;
        public bool IsLoadingOrPlaying => _isWaitingForReady || _isLoadedStandby || _isStagePlaying;
        public int BeaconPlayerId0 => _beaconPlayerId0;
        public int BeaconPlayerId1 => _beaconPlayerId1;
        public int BeaconPlayerId2 => _beaconPlayerId2;
        public bool IsLocalForcedPerformerBeacon
        {
            get
            {
                if (_beaconPlayerId0 < 0 || !Utilities.IsValid(Networking.LocalPlayer)) return false;
                return Networking.LocalPlayer.playerId == _beaconPlayerId0;
            }
        }
        public int LocalBeaconIndex => GetLocalBeaconIndex();
        public string LastAbortReason => _lastAbortReason;
        public string LastVideoErrorSummary => _lastVideoErrorSummary;
        public int PlaybackLatencyRpcCount => _playbackLatencyRpcCount;
        public int PostStageLatencyRecalcCount => _postStageLatencyRecalcCount;
        public bool ForcedPerformerBeaconActivatedInSession => _forcedPerformerBeaconActivatedInSession;
        public bool ForcedPerformerBeaconRestoredAfterSession => _forcedPerformerBeaconRestoredAfterSession;
        public bool IsInsidePerformerArea => _isInsidePerformerArea;
        public bool HasPendingLatencyUpdate => _hasPendingLatencyUpdate;
        public float ErrorAbortThresholdPercent => ErrorAbortThreshold;
        public bool IgnoreThresholdErrorActive => _ignoreThresholdError;
        public bool IgnorePerformerErrorActive => _ignorePerformerError;
        public bool EnableUnityVideoPlayerFallback
        {
            get => _enableUnityVideoPlayerFallback;
            set => _enableUnityVideoPlayerFallback = value;
        }
        public bool ForceUnityVideoPlayer
        {
            get => _forceUnityVideoPlayer;
            set => _forceUnityVideoPlayer = value;
        }
        public bool IsUsingUnityVideoPlayerFallback => _useUnityVideoPlayerForSession;
        public bool EnableStructuredLog
        {
            get => _enableStructuredLog;
            set => _enableStructuredLog = value;
        }
        public float CurrentVideoTime => GetCurrentVideoTime();
        public float CurrentVideoDuration => DebugVideoDuration;

        public void ApplyVideoFallbackSettingsFromUI(bool enableAutoFallback, bool forceUnityPlayer)
        {
            _enableUnityVideoPlayerFallback = enableAutoFallback;
            _forceUnityVideoPlayer = forceUnityPlayer;
        }

        public VRCUrl GetEffectiveVideoUrl(int objectIndex)
        {
            if (_directions == null || objectIndex < 0 || objectIndex >= _directions.Length) return VRCUrl.Empty;
            if (_overrideUrlIndices != null && _overrideUrlValues != null)
            {
                int count = Mathf.Min(_overrideUrlIndices.Length, _overrideUrlValues.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_overrideUrlIndices[i] == objectIndex && !VRCUrl.IsNullOrEmpty(_overrideUrlValues[i]))
                    {
                        return _overrideUrlValues[i];
                    }
                }
            }
            DirectionObject dir = _directions[objectIndex];
            return dir != null && dir.videoURL != null ? dir.videoURL : VRCUrl.Empty;
        }

        public bool HasOverrideVideoUrl(int objectIndex)
        {
            if (_overrideUrlIndices == null || _overrideUrlValues == null) return false;
            int count = Mathf.Min(_overrideUrlIndices.Length, _overrideUrlValues.Length);
            for (int i = 0; i < count; i++)
            {
                if (_overrideUrlIndices[i] == objectIndex && !VRCUrl.IsNullOrEmpty(_overrideUrlValues[i]))
                {
                    return true;
                }
            }
            return false;
        }

        public void SetOverrideVideoUrl(int objectIndex, VRCUrl customUrl)
        {
            if (_directions == null || objectIndex < 0 || objectIndex >= _directions.Length) return;
            if (VRCUrl.IsNullOrEmpty(customUrl))
            {
                ClearOverrideVideoUrl(objectIndex);
                return;
            }

            if (!Networking.IsOwner(gameObject))
            {
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
            }

            int oldLen = (_overrideUrlIndices != null && _overrideUrlValues != null)
                ? Mathf.Min(_overrideUrlIndices.Length, _overrideUrlValues.Length)
                : 0;

            for (int i = 0; i < oldLen; i++)
            {
                if (_overrideUrlIndices[i] == objectIndex)
                {
                    _overrideUrlValues[i] = customUrl;
                    RequestSerialization();
                    Debug.Log($"[SSS-Lifecycle] UrlOverrideSet | Object={objectIndex}");
                    if (_uiController != null) _uiController.RefreshUrlOverrideUI();
                    return;
                }
            }

            int[] newIndices = new int[oldLen + 1];
            VRCUrl[] newValues = new VRCUrl[oldLen + 1];
            for (int i = 0; i < oldLen; i++)
            {
                newIndices[i] = _overrideUrlIndices[i];
                newValues[i] = _overrideUrlValues[i];
            }
            newIndices[oldLen] = objectIndex;
            newValues[oldLen] = customUrl;
            _overrideUrlIndices = newIndices;
            _overrideUrlValues = newValues;

            RequestSerialization();
            Debug.Log($"[SSS-Lifecycle] UrlOverrideSet | Object={objectIndex}");
            if (_uiController != null) _uiController.RefreshUrlOverrideUI();
        }

        public void ClearOverrideVideoUrl(int objectIndex)
        {
            if (_overrideUrlIndices == null || _overrideUrlValues == null) return;
            int oldLen = Mathf.Min(_overrideUrlIndices.Length, _overrideUrlValues.Length);
            int removeIdx = -1;
            for (int i = 0; i < oldLen; i++)
            {
                if (_overrideUrlIndices[i] == objectIndex)
                {
                    removeIdx = i;
                    break;
                }
            }
            if (removeIdx < 0) return;

            if (!Networking.IsOwner(gameObject))
            {
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
            }

            int[] newIndices = new int[oldLen - 1];
            VRCUrl[] newValues = new VRCUrl[oldLen - 1];
            int dst = 0;
            for (int i = 0; i < oldLen; i++)
            {
                if (i == removeIdx) continue;
                newIndices[dst] = _overrideUrlIndices[i];
                newValues[dst] = _overrideUrlValues[i];
                dst++;
            }
            _overrideUrlIndices = newIndices;
            _overrideUrlValues = newValues;

            RequestSerialization();
            Debug.Log($"[SSS-Lifecycle] UrlOverrideCleared | Object={objectIndex}");
            if (_uiController != null) _uiController.RefreshUrlOverrideUI();
        }

        public void ApplyForceLaunchSettingsFromUI(bool ignoreThreshold, bool ignorePerformer)
        {
            _ignoreThresholdError = ignoreThreshold;
            _ignorePerformerError = ignorePerformer;
        }

        public bool IgnoreThresholdError
        {
            get => _ignoreThresholdError;
            set
            {
                if (IsLoadingOrPlaying || _ignoreThresholdError == value) return;
                _ignoreThresholdError = value;
            }
        }

        public bool IgnorePerformerError
        {
            get => _ignorePerformerError;
            set
            {
                if (IsLoadingOrPlaying || _ignorePerformerError == value) return;
                _ignorePerformerError = value;
            }
        }

        public bool UseFallbackDelay
        {
            get => _useFallbackDelay;
            set
            {
                if (IsLoadingOrPlaying || _useFallbackDelay == value) return;
                _useFallbackDelay = value;
                ApplyOffset();
                if (!_useFallbackDelay && HasActivePerformer())
                {
                    RequestLatencyUpdate();
                }

                if (_uiController != null)
                {
                    _uiController.RefreshDelayStatusUI();
                }
            }
        }

        public bool IsCurrentlyUsingFallbackDelay()
        {
            if (_useFallbackDelay || _forceFixedFallbackDelay) return true;
            if (_useRttDelayEstimator && _rttGuardFallbackActive) return true;
            int playerCount = VRCPlayerApi.GetPlayerCount();
            // インスタンス人数が1人の場合は通信相手が存在せず遅延計算が不可能なためFallback表記（2人以上はOperational）
            if (playerCount < 2) return true;
            // 上演開始時点でFallback開始だった場合、または演者がいるにもかかわらず遅延計測値が未取得の場合もFallback表記
            if (_isStagePlaying && (_stageStartedInFallback || (HasActivePerformer() && !_hasMeasuredNetworkDelay))) return true;
            return false;
        }

        public bool UseRttDelayEstimator => _useRttDelayEstimator;
        public bool IsRttGuardFallbackActive => _rttGuardFallbackActive;
        public float RttMedianMs => _rttMedianMs;

        public bool ForceFixedFallbackDelay
        {
            get => _forceFixedFallbackDelay;
            set
            {
                if (_forceFixedFallbackDelay == value) return;
                _forceFixedFallbackDelay = value;
                if (!_isStagePlaying || !_isStageOffsetLocked)
                {
                    ApplyOffset();
                }
                if (_uiController != null)
                {
                    _uiController.RefreshDelayStatusUI();
                }
            }
        }

        public int PerformerHumanOffsetMs
        {
            get => _performerHumanOffsetMs;
            set
            {
                int clamped = Mathf.Clamp(value, -200, 200);
                if (_performerHumanOffsetMs == clamped) return;
                _performerHumanOffsetMs = clamped;
                if (!_isStagePlaying || !_isStageOffsetLocked)
                {
                    ApplyOffset();
                    if (_isPerformer && !_isStagePlaying)
                    {
                        SyncLocalPerformerState();
                    }
                }
                if (_uiController != null)
                {
                    _uiController.RefreshDelayStatusUI();
                }
            }
        }

        public GameObject[] PerformerEnableObjects
        {
            get => _performerEnableObjects;
            set => _performerEnableObjects = value;
        }

        public GameObject[] PerformerDisableObjects
        {
            get => _performerDisableObjects;
            set => _performerDisableObjects = value;
        }

        public bool IsPerformer
        {
            get => _isPerformer;
            set
            {
                _isInsidePerformerArea = value;

                // 演出の読み込み中・待機中または上演中は、演者がステージ端へ移動してトリガーから一時退出したり、
                // Slot 0強制演者ビーコンに指定されている場合でも、上演終了まで演者状態をロックする
                if (!value && IsLoadingOrPlaying && (_isPerformer || IsLocalForcedPerformerBeacon))
                {
                    return;
                }

                if (_isPerformer == value) return;
                _isPerformer = value;
                ApplyOffset();
                ApplyPerformerObjects();
                SyncLocalPerformerState();
                if (_performerUIController != null)
                {
                    _performerUIController.OnPerformerRoleChanged(_isPerformer);
                }
                if (_isStagePlaying && !_isWaitingForReady && IsVideoPlayerPlaying())
                {
                    SeekLocalVideoToCurrentStageTime();
                    SyncActiveDirection(true);
                    SyncTimelineToTargetStageTime();
                }
            }
        }

        public int PlayingObjectIndex
        {
            get => _playingObjectIndex;
            set => _playingObjectIndex = value;
        }

        #region Debug Telemetry Accessors

        public int StageStartServerTime => _stageStartServerTime;
        public int BaseSystemDelayMs => BaseSystemDelay;
        public int AudienceDelaysMs => AudienceDelays;
        public float SyncAccuracySeconds => SyncAccuracy;
        public bool HasMeasuredNetworkDelay => _hasMeasuredNetworkDelay;
        public DataList KnownPlayers => _knownPlayers;
        public DataList PerformerPlayerIds => _performerPlayerIds;
        public DataDictionary DirectedPairDelays => _directedPairDelays;
        public DataDictionary DirectedPairRawDelays => _directedPairPrev1;
        public DataDictionary UndirectedPairDelays => _pairDelays;
        public float DebugAppliedOffsetSeconds => GetOffsetSeconds();
        public float DebugTargetStageVideoTime => GetTargetStageVideoTime();
        public float DebugCurrentVideoTime => GetCurrentVideoTime();
        public int DelayEstimatorMode => _delayEstimatorMode;
        public float ShadowMethodADelaySeconds => _shadowMethodADelaySeconds;
        public bool ShadowMethodAValid => _shadowMethodAValid;
        public bool ShadowMethodAConfident => _shadowMethodAConfident;
        public int ShadowMethodACandidateCount => _shadowMethodACandidateCount;
        public float ShadowMethodAIqrMs => _shadowMethodAIqrMs;
        public int ShadowMethodAAgeMs => _shadowMethodAAgeMs;
        public int ShadowMethodAMinEdgeSamples => _shadowMethodAMinEdgeSamples;
        public float DebugShadowMethodAOffsetSeconds => GetShadowMethodAOffsetSeconds();
        public int DirectedOutlierCount => _directedOutlierCount;
        public int ClockSkewAnomalyCount => _clockSkewAnomalyCount;
        public int RejectedLatencyRpcCount => _rejectedLatencyRpcCount;
        public int LocalBeaconPingSentCount => _localBeaconPingSentCount;
        public int LocalBeaconRelaySentCount => _localBeaconRelaySentCount;
        public bool EnableAudienceStaggeredStart => _enableAudienceStaggeredStart;
        public int StageRepPerformerOffsetMs => _enableAudienceStaggeredStart ? (_localStageRepPerformerOffsetMs > 0 ? _localStageRepPerformerOffsetMs : _stageRepPerformerOffsetMs) : 0;
        public bool IsWaitingForStaggeredStart => _isWaitingForStaggeredStart;
        public int LastStaggeredWaitMs => _lastStaggeredWaitMs;
        public bool LastStartWasSeekJoin => _lastStartWasSeekJoin;
        public float LocalResumeRealtime => _localResumeRealtime;
        public int LocalResumeSeq => _localResumeSeq;
        public float LastVerifySeekDiffMs => _lastVerifySeekDiffMs;
        public bool LastVerifySeekDidSeek => _lastVerifySeekDidSeek;
        public int RecentSampleSeq => _recentSampleSeq;
        public int RecentSampleRingCapacity => RecentSampleRingSize;
        public int GetRecentSampleServerTime(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleServerTime[slot] : 0;
        public int GetRecentSampleSender(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleSender[slot] : -1;
        public int GetRecentSampleReceiver(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleReceiver[slot] : -1;
        public int GetRecentSampleRawMs(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleRawMs[slot] : 0;
        public int GetRecentSampleFilteredMin3Ms(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleFilteredMin3Ms[slot] : 0;
        public int GetRecentSampleFilteredMedMs(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleFilteredMedMs[slot] : 0;
        public float GetRecentSampleSkewMs(int slot) => (slot >= 0 && slot < RecentSampleRingSize) ? _recentSampleSkewMs[slot] : 0f;
        public bool GetRecentSampleOutlier(int slot) => (slot >= 0 && slot < RecentSampleRingSize) && _recentSampleOutlier[slot];

        public float DebugVideoDuration
        {
            get
            {
#if SSS_YAMAPLAYER
                if (IsUsingYamaPlayer()) return YamaPlayer_controller.Duration;
#endif
#if SSS_IWASYNC
                if (IsUsingIwaSync()) return Iwasync_core.duration;
#endif
                return 0f;
            }
        }

        public bool DebugIsVideoLooping
        {
            get
            {
#if SSS_YAMAPLAYER
                if (IsUsingYamaPlayer()) return YamaPlayer_controller.Loop;
#endif
#if SSS_IWASYNC
                if (IsUsingIwaSync()) return Iwasync_core.loop;
#endif
                return false;
            }
        }

        public float DebugUnshiftedStageVideoTime
        {
            get
            {
                if (!_isStagePlaying || _stageStartServerTime == 0) return 0f;
                float elapsed = Mathf.Max(0f, (Networking.GetServerTimeInMilliseconds() - _stageStartServerTime) / 1000f);
                float duration = DebugVideoDuration;
                if (duration > 0f && !float.IsInfinity(duration))
                {
                    if (DebugIsVideoLooping) return elapsed % duration;
                    return Mathf.Clamp(elapsed, 0f, duration);
                }
                return elapsed;
            }
        }

        public float DebugCurrentTimelineTime
        {
            get
            {
                if (!_isStagePlaying || _directions == null || _playingObjectIndex < 0 || _playingObjectIndex >= _directions.Length) return 0f;
                DirectionObject dir = _directions[_playingObjectIndex];
                if (dir == null || dir.playableDirector == null || !dir.gameObject.activeSelf) return 0f;
                return (float)dir.playableDirector.time;
            }
        }

        #endregion

        #endregion

        void Start()
        {
            InitializeBridges();
            InitializeVolumeTemp();
            ApplyPerformerObjects();

            if (_directions != null)
            {
                foreach (DirectionObject dir in _directions)
                {
                    if (dir == null) continue;
                    DirectionSetting(dir, false);
                    dir.playableDirector.playOnAwake = true;
                }
            }

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
            }

            if (_performerUIController != null)
            {
                _performerUIController.RefreshViewState();
            }

            if (_useRttDelayEstimator)
            {
                SampleRttNow();
                ScheduleRttPollIfNeeded();
            }
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (Utilities.IsValid(player) && !player.isLocal)
            {
                if (_isStagePlaying && !_isWaitingForReady)
                {
                    // 上演中に新規プレイヤーが入室した場合は既存プレイヤーのオフセット更新を保留し、上演終了後に再計算する
                    _hasPendingLatencyUpdate = true;
                }

                if (Networking.IsOwner(gameObject))
                {
                    RequestSerialization();
                    // 上演中に動画プレイヤー側の RequestSerialization を呼ぶと既存全員に強制シーク(DoSync)が走るため非再生時のみ実行
                    if (!_isStagePlaying)
                    {
#if SSS_IWASYNC
                        if (IsUsingIwaSync() && Iwasync_core.isOwner)
                        {
                            Iwasync_core.RequestSerialization();
                        }
#endif
#if SSS_YAMAPLAYER
                        if (IsUsingYamaPlayer() && Networking.IsOwner(YamaPlayer_controller.gameObject))
                        {
                            YamaPlayer_controller.RequestSerialization();
                        }
#endif
                    }
                }

                if (_isPerformer)
                {
                    SyncLocalPerformerState();
                }
            }

            if (Utilities.IsValid(player) && player.isLocal)
            {
                if (_useRttDelayEstimator)
                {
                    SampleRttNow();
                    ScheduleRttPollIfNeeded();
                }
                ApplyOffset();
                SendCustomEventDelayedSeconds(nameof(RequestLatencyUpdate), 1.5f);
            }

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
            }
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            bool hadPerformer = HasActivePerformer();
            if (Utilities.IsValid(player))
            {
                int leftId = player.playerId;
                RemoveFromList(_knownPlayers, leftId);
                RemoveFromList(_performerPlayerIds, leftId);
                RemoveFromList(_expectedPlayerIds, leftId);
                RemoveFromList(_readyPlayerIds, leftId);
                RemoveFromList(_failedPlayerIds, leftId);
                RemovePlayerFromDelayDictionaries(leftId);
                _performerReportedOffsetsMs.Remove(leftId);
            }

            if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked)
            {
                _hasPendingLatencyUpdate = true;
            }
            else
            {
                UpdateNetworkDelay();
                if (hadPerformer != HasActivePerformer())
                {
                    ApplyOffset();
                }
            }

            LogStructuredEvent("PlayerLeft", $"pid={(Utilities.IsValid(player) ? player.playerId : -1)}");

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
                _uiController.RefreshBeaconAssignmentUI();
            }

            if (Networking.IsOwner(gameObject) && _isWaitingForReady)
            {
                EvaluatePlayersLoadState(false);
            }
        }

        public override void OnDeserialization()
        {
            LogStructuredEvent("OnDeserialization", $"wait={_isWaitingForReady} standby={_isLoadedStandby} play={_isStagePlaying} obj={_playingObjectIndex}");
            if (_isWaitingForReady)
            {
                ApplyForcedPerformerBeaconModeIfNeeded();
                MuteVideoPlayerForLoading();
                StopAllDirections();
                if (_uiController != null) _uiController.SetSettingsLocked(true);
            }
            else if (_isLoadedStandby)
            {
                ApplyForcedPerformerBeaconModeIfNeeded();
                MuteVideoPlayerForLoading();
                StopAllDirections();
                if (_uiController != null) _uiController.SetSettingsLocked(true);
            }
            else if (_isStagePlaying)
            {
                ApplyForcedPerformerBeaconModeIfNeeded();
                if (_uiController != null) _uiController.SetSettingsLocked(true);
                RestoreVideoPlayerVolume();
                // 既に現在のセッションを再生中の既存プレイヤーは、途中参加者入室時のシリアライズで再同期しないように保護
                if (_localStartedSessionId != _playbackSessionId)
                {
                    _localStageRepPerformerOffsetMs = _stageRepPerformerOffsetMs;
                    if (_useRttDelayEstimator && !_isStageOffsetLocked)
                    {
                        SampleRttNow();
                        if (_hasMeasuredNetworkDelay)
                        {
                            _isStageOffsetLocked = true;
                        }
                    }
                    ApplyOffset();
                    if (IsVideoPlayerPlaying())
                    {
                        _localStartedSessionId = _playbackSessionId;
                        if (_enableAudienceStaggeredStart && HasActivePerformer() && !_isPerformer && _stageStartServerTime != 0)
                        {
                            int localOffMs = Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
                            int waitMs = ComputeAudienceStaggeredWaitMsPure(Networking.GetServerTimeInMilliseconds(), _stageStartServerTime, _localStageRepPerformerOffsetMs, localOffMs);
                            _lastStaggeredWaitMs = waitMs;
                            if (waitMs > 5)
                            {
                                _isWaitingForStaggeredStart = true;
                                _staggeredStartSessionId = _playbackSessionId;
                                MuteVideoPlayerForLoading();
                                PauseLocalVideoPlayerAtZero();
                                Debug.Log($"[SSS-Start] Session={_playbackSessionId} Role=Aud Mode=StaggeredWait oRepMs={_localStageRepPerformerOffsetMs} oLocalMs={localOffMs} WaitMs={waitMs}");
                                SendCustomEventDelayedSeconds(nameof(OnAudienceStaggeredStart), waitMs / 1000f);
                            }
                            else
                            {
                                _lastStartWasSeekJoin = true;
                                Debug.Log($"[SSS-Start] Session={_playbackSessionId} Role=Aud Mode=SeekJoin oRepMs={_localStageRepPerformerOffsetMs} oLocalMs={localOffMs} WaitMs={waitMs}");
                                ExecuteLocalStagePlaybackStart(true);
                            }
                        }
                        else
                        {
                            SyncActiveDirection(true);
                        }
                    }
                }
            }
            else
            {
                _isWaitingForCooldownLoad = false;
                _pendingLoadSessionId = -1;
                RestoreVideoPlayerVolume();
                StopAllDirections();
                OnStagePlaybackEnded();
            }

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
                _uiController.RefreshPlaybackControlsUI();
                _uiController.RefreshBeaconAssignmentUI();
                _uiController.RefreshUrlOverrideUI();
            }

            if (_performerUIController != null)
            {
                _performerUIController.RefreshViewState();
            }

            if (_useRttDelayEstimator)
            {
                SampleRttNow();
                ScheduleRttPollIfNeeded();
            }
        }

        // 上映時処理0: Update() は一切持たず、ロード待機中(_isWaitingForReady)のみ 0.25s 間隔の自己停止型ポーリングを行う
        public void PollLoadingReadyState()
        {
            _isLoadingPollScheduled = false;
            if (!_isWaitingForReady) return;

            if (!_isWaitingForCooldownLoad && IsVideoPlayerLoadedForStandby() && IsCurrentDirectionTrackLoaded())
            {
                MuteVideoPlayerForLoading();
                if (!IsVideoPlayerPaused())
                {
                    PauseLocalVideoPlayerAtZero();
                }
                if (_localReadySessionId != _playbackSessionId)
                {
                    ReportLocalPlayerReady();
                }
            }

            if (Networking.IsOwner(gameObject) && Time.time - _loadingStartTime >= ReadyTimeout)
            {
                EvaluatePlayersLoadState(true);
            }

            if (_isWaitingForReady && !_isLoadingPollScheduled)
            {
                _isLoadingPollScheduled = true;
                SendCustomEventDelayedSeconds(nameof(PollLoadingReadyState), 0.25f);
            }
        }

        #region External Control & Video Lifecycle

        // 外部呼出し用
        public void StartHandling(int objectIndex)
        {
            LogStructuredEvent("StartHandling", $"obj={objectIndex}");
            if (_directions == null || objectIndex < 0 || objectIndex >= _directions.Length) return;
            if (_directions[objectIndex] == null) return;

            // 起動させた人物がOwnerを取得
            TakeOwnership();

            // 読み込み開始時点でUI側の設定変数を確定させてロック
            if (_uiController != null)
            {
                _ignoreThresholdError = _uiController.IgnoreThresholdError;
                _ignorePerformerError = _uiController.IgnorePerformerError;
                _useFallbackDelay = _uiController.UseFallbackDelay;
                _uiController.SetSettingsLocked(true);
            }

            if (Utilities.IsValid(Networking.LocalPlayer))
            {
                UpdatePerformerIdList(Networking.LocalPlayer.playerId, _isPerformer);
            }

            _playbackSessionId++;
            _useUnityVideoPlayerForSession = _forceUnityVideoPlayer;
            InitializeLoadingSessionLocal(_playbackSessionId, objectIndex);
            if (_forceUnityVideoPlayer)
            {
                _hasFallenBackInSession = true;
            }

            RecordExpectedPlayers();
            if (_uiController != null)
            {
                _uiController.UpdateLoadProgress(
                    0,
                    _expectedPlayerIds.Count,
                    0,
                    ErrorAbortThreshold,
                    _performerPlayerIds.Count > 0,
                    false,
                    false
                );
            }
            RequestSerialization();

            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetOnBeginLoading), _playbackSessionId, objectIndex);

            // VRChatの5秒URLレートリミットおよび先行URL解決との競合を回避して動画ロードを開始
            RequestVideoLoadForSession(_playbackSessionId, objectIndex, true);
        }

        public void OnIwaSyncUrlChanged()
        {
            if (_isWaitingForReady || _isLoadedStandby)
            {
                MuteVideoPlayerForLoading();
            }
        }

        public override void OnVideoReady()
        {
            LogStructuredEvent("OnVideoReady", $"wait={_isWaitingForReady} play={_isStagePlaying}");
            if (_isWaitingForReady || _isLoadedStandby)
            {
                if (_isWaitingForCooldownLoad || !IsCurrentDirectionTrackLoaded()) return;
#if SSS_IWASYNC
                if (IsUsingIwaSync())
                {
                    // IwaSyncではOnVideoReady時点ではisPlayingがfalseであり動画ストリームの再生準備が未完了。
                    // またyt-dlpによる新URL解決中は旧ストリームのPrepareCompletedで発火する場合があるため、
                    // OnVideoStartが発火するまでPauseやReady報告は一切行わない。
                    return;
                }
#endif
#if SSS_YAMAPLAYER
                if (IsUsingYamaPlayer())
                {
                    // YamaPlayerではOnVideoReady時点でPauseするとOnVideoStart発火が抑制される恐れがあり、
                    // Controller.OnVideoStart側で_pausedに従って確実にPauseしてから通知されるためOnVideoStartまで待機する。
                    return;
                }
#endif
                MuteVideoPlayerForLoading();
                PauseLocalVideoPlayerAtZero();
                if (_isWaitingForReady)
                {
                    ReportLocalPlayerReady();
                }
            }
        }

        public override void OnVideoStart()
        {
            if (_isWaitingForReady || _isLoadedStandby || _isWaitingForStaggeredStart)
            {
                if (_isWaitingForReady || _isLoadedStandby)
                {
                    if (_isWaitingForCooldownLoad || !IsCurrentDirectionTrackLoaded())
                    {
                        // 直前に押した別演出の非同期URL解決が遅れて完了した場合は即座に停止して破棄する
                        StopLocalVideoPlayer();
                        return;
                    }
                }
                MuteVideoPlayerForLoading();
                PauseLocalVideoPlayerAtZero();
                if (_isWaitingForReady)
                {
                    ReportLocalPlayerReady();
                }
                else if (_isLoadedStandby && !_enableAudienceStaggeredStart)
                {
                    PreSeekPausedPlayerForStageStart();
                }
                return;
            }

            if (_isStagePlaying)
            {
#if SSS_IWASYNC
                if (IsUsingIwaSync() && Iwasync_core.isOwner && _stageStartServerTime != 0)
                {
                    // VideoCore.OnVideoStart() 内で _clockTime が現在時刻に上書きされ SyncTimePeriodic が予約されるため、
                    // 直ちに上演開始サーバー時刻へ復元し、約9.2秒後の SyncTimePeriodic によるシークバーのロールバックを防止する
                    Iwasync_core.clockTime = _stageStartServerTime;
                    Iwasync_core.RequestSerialization();
                }
#endif
                if (_useRttDelayEstimator && !_isStageOffsetLocked)
                {
                    SampleRttNow();
                    if (_hasMeasuredNetworkDelay)
                    {
                        _isStageOffsetLocked = true;
                    }
                }
                if (_localStartedSessionId != _playbackSessionId)
                {
                    _localStartedSessionId = _playbackSessionId;
                    _localStageRepPerformerOffsetMs = _stageRepPerformerOffsetMs;
                    _lastStartWasSeekJoin = true;
                    ApplyOffset();
                    int localOffMs = Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
                    int waitMs = _stageStartServerTime != 0
                        ? ComputeAudienceStaggeredWaitMsPure(Networking.GetServerTimeInMilliseconds(), _stageStartServerTime, _localStageRepPerformerOffsetMs, localOffMs)
                        : 0;
                    _lastStaggeredWaitMs = waitMs;
                    Debug.Log($"[SSS-Start] Session={_playbackSessionId} Role={(_isPerformer ? "Perf" : "Aud")} Mode=SeekJoin oRepMs={_localStageRepPerformerOffsetMs} oLocalMs={localOffMs} WaitMs={waitMs}");
                    ExecuteLocalStagePlaybackStart(true);
                    SyncTimelineToTargetStageTime();
                }
                else
                {
                    RestoreVideoPlayerVolume();
                    ResumeLocalVideoPlayer();
                    ApplyOffset();
                    SeekLocalVideoToCurrentStageTime();
                    SyncActiveDirection(true);
                    SyncTimelineToTargetStageTime();
                }
            }
        }

        public override void OnVideoPlay()
        {
            if (_isWaitingForReady || _isLoadedStandby || _isWaitingForStaggeredStart)
            {
                PauseLocalVideoPlayerAtZero();
                return;
            }

            if (_isStagePlaying && _playingObjectIndex >= 0 && _playingObjectIndex < _directions.Length)
            {
                DirectionObject currentDir = _directions[_playingObjectIndex];
                if (currentDir != null && currentDir.gameObject.activeSelf)
                {
                    currentDir.playableDirector.time = _stageStartServerTime != 0 ? GetTargetStageVideoTime() : GetCurrentVideoTime();
                    currentDir.playableDirector.Play();
                }
            }
        }

        public override void OnVideoPause()
        {
            if (_isStagePlaying && _playingObjectIndex >= 0 && _playingObjectIndex < _directions.Length)
            {
                DirectionObject currentDir = _directions[_playingObjectIndex];
                if (currentDir != null && currentDir.gameObject.activeSelf)
                {
                    currentDir.playableDirector.Pause();
                }
            }
        }

        public void OnVideoStop()
        {
            if (_isInternalVideoStop) return;

            // ロード待機中の内部トラック切り替え・DeserializationによるStopイベントでは待機状態を解除しない
            if (_isWaitingForReady)
            {
                StopAllDirections();
                return;
            }

            // 上演中に非Owner等のリトライやトラック再同期で一時的にStopが呼ばれた場合、動画プレイヤーが停止状態でなければ維持
#if SSS_YAMAPLAYER
            if (_isStagePlaying && IsUsingYamaPlayer() && !YamaPlayer_controller.Stopped)
            {
                return;
            }
#endif

            float currentVol = GetVideoPlayerVolume();
            if (currentVol > 0.0f && !_isMutedBySSS)
            {
                _volumeTemp = currentVol;
            }

            RestoreVideoPlayerVolume();
            _isStagePlaying = false;
            StopAllDirections();
            OnStagePlaybackEnded();

            if (_performerUIController != null)
            {
                _performerUIController.OnStagePlaybackAborted(_playbackSessionId);
            }
        }

        public override void OnVideoEnd()
        {
            LogStructuredEvent("OnVideoEnd", $"obj={_playingObjectIndex}");
            int completedObjectIndex = _playingObjectIndex;
            _isWaitingForReady = false;
            _isLoadedStandby = false;
            _isStagePlaying = false;
            RestoreVideoPlayerVolume();
            StopAllDirections();
            OnStagePlaybackEnded();

            if (_performerUIController != null)
            {
                _performerUIController.OnStagePlaybackCompleted(completedObjectIndex);
            }

            if (_uiController != null)
            {
                _uiController.RefreshPlaybackControlsUI();
            }

            if (Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }
        }

        public override void OnVideoLoop()
        {
            if (_isStagePlaying && _playingObjectIndex >= 0 && _playingObjectIndex < _directions.Length)
            {
                DirectionObject currentDir = _directions[_playingObjectIndex];
                if (currentDir != null && currentDir.gameObject.activeSelf)
                {
                    currentDir.playableDirector.time = _stageStartServerTime != 0 ? GetTargetStageVideoTime() : GetCurrentVideoTime();
                    currentDir.playableDirector.Play();
                }
            }
        }

        public override void OnVideoError(VideoError videoError)
        {
            LogStructuredEvent("OnVideoError", $"err={videoError}");
            _lastVideoErrorSummary = videoError.ToString();
            Debug.Log($"[SSS-Lifecycle] OnVideoError: {videoError} | Session={_playbackSessionId} | Waiting={_isWaitingForReady}");

            // 読み込みエラー発生時は失敗ステータスと演者フラグを通知する
            if (_isWaitingForReady)
            {
                if (_isWaitingForCooldownLoad || !IsCurrentDirectionTrackLoaded()) return;

#if SSS_IWASYNC
                // iwaSync3 が自動リトライを残しており、ReadyTimeout 内に完了する余裕がある場合は即座にエラー報告しない
                if (IsUsingIwaSync() && Iwasync_core.errorRetry > 0 &&
                    videoError != VideoError.AccessDenied && videoError != VideoError.InvalidURL &&
                    (Time.time - _loadingStartTime + 6.5f < ReadyTimeout))
                {
                    return;
                }
#endif
#if SSS_YAMAPLAYER
                // YamaPlayer が内部リトライを行う余裕がある場合は即座にエラー報告しない (AccessDenied/InvalidURL/RateLimited以外)
                if (IsUsingYamaPlayer() &&
                    videoError != VideoError.AccessDenied &&
                    videoError != VideoError.InvalidURL &&
                    videoError != VideoError.RateLimited &&
                    (Time.time - _loadingStartTime + 6.0f < ReadyTimeout))
                {
                    return;
                }
#endif

                if (_enableUnityVideoPlayerFallback && !_useUnityVideoPlayerForSession && !_hasFallenBackInSession &&
                    (videoError == VideoError.PlayerError || videoError == VideoError.Unknown))
                {
                    _avProErrorCountInSession++;
                    if (_avProErrorCountInSession >= 2)
                    {
                        if (Networking.IsOwner(gameObject))
                        {
                            ExecuteUnityVideoPlayerFallbackAsOwner();
                            return;
                        }
                        if (_isPerformer)
                        {
                            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetRequestUnityVideoPlayerFallback), _playbackSessionId);
                            return;
                        }
#if SSS_YAMAPLAYER
                        if (IsUsingYamaPlayer() && YamaPlayer_controller.VideoPlayerHandle != null &&
                            Utilities.IsValid(YamaPlayer_controller.VideoPlayerHandle.FallbackHandle) &&
                            !YamaPlayer_controller.VideoPlayerHandle.UseFallbackHandle)
                        {
                            YamaPlayer_controller.VideoPlayerHandle.UseFallbackHandle = true;
                            _hasFallenBackInSession = true;
                            YamaPlayer_controller.Reload();
                            return;
                        }
#endif
                    }
                }

                // VRChatの5秒URLレートリミット(RateLimited)発生時は、YamaPlayer内部の重複ErrorRetryを解除して
                // SSSCore側のクールダウン管理下で5.25秒後に確実に単一リトライを実行する
                if (videoError == VideoError.RateLimited && (Time.time - _loadingStartTime + _VRC_VIDEO_LOAD_COOLDOWN < ReadyTimeout))
                {
                    StopLocalVideoPlayer();
                    _lastVideoPlayUrlTime = Time.time;
                    _isWaitingForCooldownLoad = true;
                    _pendingLoadSessionId = _playbackSessionId;
                    SendCustomEventDelayedSeconds(nameof(ProcessPendingVideoLoad), _VRC_VIDEO_LOAD_COOLDOWN);
                    return;
                }

                ReportLocalPlayerError();
            }
        }

        public void OnVideoSetTime(float time)
        {
            if (_isStagePlaying && _playingObjectIndex >= 0 && _playingObjectIndex < _directions.Length)
            {
                DirectionObject currentDir = _directions[_playingObjectIndex];
                if (currentDir != null && currentDir.gameObject.activeSelf)
                {
                    currentDir.playableDirector.time = time;
                }
            }
        }

        #endregion

        #region Synchronized Ready, Error Check & Start (NetworkCallable)

        private bool HasActivePerformer()
        {
            return _isPerformer || _performerPlayerIds.Count > 0;
        }

        private void SyncLocalPerformerState()
        {
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            int localId = Networking.LocalPlayer.playerId;
            UpdatePerformerIdList(localId, _isPerformer);
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetUpdatePerformerState), localId, _isPerformer);
            if (_isPerformer && !_isStagePlaying)
            {
                ReportLocalPerformerOffsetToOwner();
            }
        }

        private void ReportLocalPerformerOffsetToOwner()
        {
            if (_isStagePlaying || !_isPerformer || !Utilities.IsValid(Networking.LocalPlayer)) return;
            int offMs = Mathf.Clamp(Mathf.RoundToInt(GetOffsetSeconds() * 1000f), 0, _repPerformerOffsetCapMs);
            _performerReportedOffsetsMs.SetValue(Networking.LocalPlayer.playerId, offMs);
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReportPerformerOffset), offMs);
        }

        [NetworkCallable(100)]
        public void NetReportPerformerOffset(int offsetMs)
        {
            if (_isStagePlaying) return;
            if (!Utilities.IsValid(NetworkCalling.CallingPlayer)) return;
            int pid = NetworkCalling.CallingPlayer.playerId;
            int clamped = Mathf.Clamp(offsetMs, 0, _repPerformerOffsetCapMs);
            _performerReportedOffsetsMs.SetValue(pid, clamped);
        }

        private int AggregateRepresentativePerformerOffsetMs()
        {
            if (!HasActivePerformer()) return 0;
            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            int cap = (_performerPlayerIds != null ? _performerPlayerIds.Count : 0) + (_isPerformer ? 1 : 0);
            if (cap <= 0) return 0;

            int[] buf = new int[cap];
            int n = 0;
            if (_performerPlayerIds != null)
            {
                for (int i = 0; i < _performerPlayerIds.Count; i++)
                {
                    int pid = _performerPlayerIds[i].Int;
                    if (pid == localId && _isPerformer) continue;
                    int valMs = _performerReportedOffsetsMs.TryGetValue(pid, TokenType.Int, out DataToken tok) ? tok.Int : AudienceDelays;
                    buf[n++] = valMs;
                }
            }
            if (_isPerformer)
            {
                buf[n++] = Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
            }
            return ComputeRepresentativePerformerOffsetMsPure(buf, n, _repPerformerOffsetMode, _repPerformerOffsetCapMs);
        }

        public int ComputeRepresentativePerformerOffsetMsPure(int[] offsetsMs, int count, int mode, int capMs)
        {
            if (offsetsMs == null || count <= 0) return 0;
            int[] clamped = new int[count];
            int maxVal = 0;
            for (int i = 0; i < count; i++)
            {
                int v = Mathf.Clamp(offsetsMs[i], 0, capMs);
                clamped[i] = v;
                if (i == 0 || v > maxVal) maxVal = v;
            }
            if (mode == 1)
            {
                return Mathf.RoundToInt(ComputeMedianFromBuffer(clamped, count));
            }
            return maxVal;
        }

        public int ComputeAudienceStaggeredWaitMsPure(int nowServerMs, int perfStartServerMs, int repPerformerOffsetMs, int localAudienceOffsetMs)
        {
            int elapsedMs = ComputeServerDeltaMs(nowServerMs, perfStartServerMs);
            int audienceDelayMs = Mathf.Max(0, repPerformerOffsetMs - localAudienceOffsetMs);
            return audienceDelayMs - elapsedMs;
        }

        public bool ShouldTriggerVerifySeekPure(bool isPerformer, float diffSec, float frameDeltaSec, float audLateThrSec, float audEarlyThrSec, float perfThrSec)
        {
            if (isPerformer)
            {
                return perfThrSec > 0f && Mathf.Abs(diffSec) > perfThrSec;
            }
            float lateThr = Mathf.Max(audLateThrSec, 3f * Mathf.Clamp(frameDeltaSec, 0.005f, 0.1f));
            return (diffSec < -lateThr) || (diffSec > audEarlyThrSec);
        }

        [NetworkCallable(100)]
        public void NetUpdatePerformerState(int playerId, bool isPerformer)
        {
            UpdatePerformerIdList(playerId, isPerformer);
        }

        private void UpdatePerformerIdList(int playerId, bool isPerformer)
        {
            bool hadPerformer = _performerPlayerIds.Count > 0;

            if (isPerformer)
            {
                if (!_performerPlayerIds.Contains(playerId))
                {
                    _performerPlayerIds.Add(playerId);
                }
            }
            else
            {
                RemoveFromList(_performerPlayerIds, playerId);
                _performerReportedOffsetsMs.Remove(playerId);
            }

            bool hasPerformer = _performerPlayerIds.Count > 0;
            if (!hadPerformer && hasPerformer && !_isStagePlaying)
            {
                // 演者が0人→1人以上になったタイミングで双方向Pingによる遅延計測を実行（上演中は禁止）
                RequestLatencyUpdate();
            }

            if (hadPerformer != hasPerformer)
            {
                if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked)
                {
                    _hasPendingLatencyUpdate = true;
                }
                else
                {
                    ApplyOffset();
                }

                if (_uiController != null)
                {
                    if (!_isWaitingForReady && !_isStagePlaying)
                    {
                        _uiController.UpdateStandbyPerformerStatus(hasPerformer);
                    }
                    else
                    {
                        _uiController.RefreshDelayStatusUI();
                    }
                }
            }
        }

        private void RemoveFromList(DataList list, int value)
        {
            int idx = list.IndexOf(value);
            if (idx >= 0)
            {
                list.RemoveAt(idx);
            }
        }

        private void InitializeLoadingSessionLocal(int sessionId, int objectIndex)
        {
            _localLoadingSessionId = sessionId;
            _playbackSessionId = sessionId;
            _playingObjectIndex = objectIndex;
            _isWaitingForReady = true;
            _isLoadedStandby = false;
            _isStagePlaying = false;
            _stageStartServerTime = 0;
            _stageStartedInFallback = false;
            _localReadySessionId = -1;
            _localErrorSessionId = -1;
            _localStartedSessionId = -1;
            _isStageOffsetLocked = false;
            _hasPendingLatencyUpdate = false;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            _nonOwnerYamaFallbackSessionId = -1;
            _nonOwnerIwaFallbackSessionId = -1;
            _loadingStartTime = Time.time;
            _lastAbortReason = "";
            _lastVideoErrorSummary = "";
            _playbackLatencyRpcCount = 0;
            _forcedPerformerBeaconActivatedInSession = false;
            _forcedPerformerBeaconRestoredAfterSession = false;
            _avProErrorCountInSession = 0;
            _hasFallenBackInSession = false;
            _isWaitingForStaggeredStart = false;
            _staggeredStartSessionId = -1;
            _verifySeekSessionId = -1;
            _localStageRepPerformerOffsetMs = 0;

            Debug.Log($"[SSS-Lifecycle] BeginLoading | Session={sessionId} | Object={objectIndex}");

            ApplyForcedPerformerBeaconModeIfNeeded();

            if (_uiController != null)
            {
                _uiController.SetSettingsLocked(true);
                _uiController.RefreshPlaybackControlsUI();
            }

            MuteVideoPlayerForLoading();
            StopAllDirections();

            if (!_isLoadingPollScheduled)
            {
                _isLoadingPollScheduled = true;
                SendCustomEventDelayedSeconds(nameof(PollLoadingReadyState), 0.25f);
            }
        }

        private void RequestVideoLoadForSession(int sessionId, int objectIndex, bool isOwnerLoad)
        {
#if SSS_YAMAPLAYER
            if (!isOwnerLoad && IsUsingYamaPlayer())
            {
                bool alreadyLoadingOrPlaying = IsCurrentDirectionTrackLoaded() &&
                    (YamaPlayer_controller.IsLoading || YamaPlayer_controller.IsPlaying || (Time.time - YamaPlayer_controller.LastLoaded <= 3.0f));
                if (alreadyLoadingOrPlaying)
                {
                    YamaPlayer_controller.OnVideoPause();
                    MuteVideoPlayerForLoading();
                    if (IsVideoPlayerPlaying())
                    {
                        PauseLocalVideoPlayerAtZero();
                        ReportLocalPlayerReady();
                    }
                    return;
                }

                if (!IsCurrentDirectionTrackLoaded())
                {
                    StopLocalVideoPlayer();
                }
                _nonOwnerYamaFallbackSessionId = sessionId;
                SendCustomEventDelayedSeconds(nameof(EnsureNonOwnerYamaLoad), 0.45f);
                return;
            }
#endif
#if SSS_IWASYNC
            if (!isOwnerLoad && IsUsingIwaSync())
            {
                if (IsCurrentDirectionTrackLoaded() && Iwasync_core.isPlaying)
                {
                    MuteVideoPlayerForLoading();
                    PauseLocalVideoPlayerAtZero();
                    ReportLocalPlayerReady();
                    return;
                }
                if (IsCurrentDirectionTrackLoaded() && Iwasync_core.isPrepared)
                {
                    MuteVideoPlayerForLoading();
                    if (!Iwasync_core.paused) Iwasync_core.Pause();
                    return;
                }

                if (!IsCurrentDirectionTrackLoaded())
                {
                    StopLocalVideoPlayer();
                }
                _nonOwnerIwaFallbackSessionId = sessionId;
                SendCustomEventDelayedSeconds(nameof(EnsureNonOwnerIwaSyncLoad), 0.45f);
                return;
            }
#endif
            // 既存の再生や先行クリックのYamaPlayer内部状態・_retryTargetUrlを即座にクリーン停止する
            StopLocalVideoPlayer();

            float elapsed = Time.time - _lastVideoPlayUrlTime;
            if (elapsed >= _VRC_VIDEO_LOAD_COOLDOWN)
            {
                _isWaitingForCooldownLoad = false;
                _pendingLoadSessionId = -1;
                ExecuteVideoLoadNow(sessionId, objectIndex, isOwnerLoad);
            }
            else
            {
                // 直前のURLロードから5.25秒未満の連打・切り替え時は、RateLimitedおよび先行yt-dlp解決との競合を防ぐため
                // クールダウン経過後に最新セッションのURLのみを単一ロードする
                _isWaitingForCooldownLoad = true;
                _pendingLoadSessionId = sessionId;
                float waitSeconds = (_VRC_VIDEO_LOAD_COOLDOWN - elapsed) + 0.05f;
                _loadingStartTime = Time.time + waitSeconds;
                SendCustomEventDelayedSeconds(nameof(ProcessPendingVideoLoad), waitSeconds);
                if (isOwnerLoad)
                {
                    SendCustomEventDelayedSeconds(nameof(CheckReadyTimeout), waitSeconds + ReadyTimeout);
                }
            }
        }

        public void EnsureNonOwnerYamaLoad()
        {
            if (!_isWaitingForReady || Networking.IsOwner(gameObject) || _nonOwnerYamaFallbackSessionId != _playbackSessionId) return;
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                bool alreadyLoadingOrPlaying = IsCurrentDirectionTrackLoaded() &&
                    (YamaPlayer_controller.IsLoading || IsVideoPlayerLoadedForStandby() || (Time.time - YamaPlayer_controller.LastLoaded <= 3.0f));
                if (alreadyLoadingOrPlaying)
                {
                    YamaPlayer_controller.OnVideoPause();
                    MuteVideoPlayerForLoading();
                    if (IsVideoPlayerLoadedForStandby())
                    {
                        PauseLocalVideoPlayerAtZero();
                        ReportLocalPlayerReady();
                    }
                    return;
                }

                float elapsed = Time.time - _lastVideoPlayUrlTime;
                if (elapsed >= _VRC_VIDEO_LOAD_COOLDOWN)
                {
                    _isWaitingForCooldownLoad = false;
                    _pendingLoadSessionId = -1;
                    ExecuteVideoLoadNow(_playbackSessionId, _playingObjectIndex, false);
                }
                else
                {
                    _isWaitingForCooldownLoad = true;
                    _pendingLoadSessionId = _playbackSessionId;
                    float waitSeconds = (_VRC_VIDEO_LOAD_COOLDOWN - elapsed) + 0.05f;
                    SendCustomEventDelayedSeconds(nameof(ProcessPendingVideoLoad), waitSeconds);
                }
            }
#endif
        }

        public void EnsureNonOwnerIwaSyncLoad()
        {
            if (!_isWaitingForReady || Networking.IsOwner(gameObject) || _nonOwnerIwaFallbackSessionId != _playbackSessionId) return;
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                if (IsCurrentDirectionTrackLoaded() && Iwasync_core.isPlaying)
                {
                    MuteVideoPlayerForLoading();
                    PauseLocalVideoPlayerAtZero();
                    ReportLocalPlayerReady();
                    return;
                }
                if (IsCurrentDirectionTrackLoaded() && Iwasync_core.isPrepared)
                {
                    MuteVideoPlayerForLoading();
                    return;
                }
                if (IsCurrentDirectionTrackLoaded())
                {
                    float elapsed = Time.time - _lastVideoPlayUrlTime;
                    if (elapsed >= _VRC_VIDEO_LOAD_COOLDOWN)
                    {
                        _isWaitingForCooldownLoad = false;
                        _pendingLoadSessionId = -1;
                        ExecuteVideoLoadNow(_playbackSessionId, _playingObjectIndex, false);
                    }
                    else
                    {
                        _isWaitingForCooldownLoad = true;
                        _pendingLoadSessionId = _playbackSessionId;
                        float waitSeconds = (_VRC_VIDEO_LOAD_COOLDOWN - elapsed) + 0.05f;
                        SendCustomEventDelayedSeconds(nameof(ProcessPendingVideoLoad), waitSeconds);
                    }
                }
            }
#endif
        }

        public void ProcessPendingVideoLoad()
        {
            if (!_isWaitingForReady || !_isWaitingForCooldownLoad) return;
            if (_pendingLoadSessionId != _playbackSessionId) return;

            float elapsed = Time.time - _lastVideoPlayUrlTime;
            if (elapsed < _VRC_VIDEO_LOAD_COOLDOWN - 0.05f)
            {
                float remaining = (_VRC_VIDEO_LOAD_COOLDOWN - elapsed) + 0.05f;
                SendCustomEventDelayedSeconds(nameof(ProcessPendingVideoLoad), remaining);
                return;
            }

            _isWaitingForCooldownLoad = false;
            _pendingLoadSessionId = -1;
            ExecuteVideoLoadNow(_playbackSessionId, _playingObjectIndex, Networking.IsOwner(gameObject));
        }

        private void ExecuteVideoLoadNow(int sessionId, int objectIndex, bool isOwnerLoad)
        {
            if (!_isWaitingForReady || sessionId != _playbackSessionId) return;
            if (_directions == null || objectIndex < 0 || objectIndex >= _directions.Length) return;
            DirectionObject dir = _directions[objectIndex];
            if (dir == null) return;

            // クールダウン待機中に先行クリックのURL解決が完了してAVProがOpen処理に入っていた場合も確実に閉じてから新URLをロードする
            StopLocalVideoPlayer();

            _lastVideoPlayUrlTime = Time.time;
            _loadingStartTime = Time.time;

            if (isOwnerLoad)
            {
                LoadVideoOnPlayer(objectIndex);
                SendCustomEventDelayedSeconds(nameof(CheckReadyTimeout), ReadyTimeout);
            }
            else
            {
#if SSS_YAMAPLAYER
                if (IsUsingYamaPlayer())
                {
                    bool alreadyLoadingOrPlaying = IsCurrentDirectionTrackLoaded() &&
                        (YamaPlayer_controller.IsLoading || IsVideoPlayerLoadedForStandby() || (Time.time - YamaPlayer_controller.LastLoaded <= 2.0f));
                    if (!alreadyLoadingOrPlaying)
                    {
                        YamaPlayer_controller.OnVideoPause();
                        Yamadev.YamaStream.VideoPlayerType targetPlayerType = _useUnityVideoPlayerForSession
                            ? Yamadev.YamaStream.VideoPlayerType.UnityVideoPlayer
                            : Yamadev.YamaStream.VideoPlayerType.AVProVideoPlayer;
                        VRCUrl targetUrl = GetEffectiveVideoUrl(objectIndex);
                        Track track = Track.New(
                            targetPlayerType,
                            dir.directionName,
                            targetUrl
                        );
                        YamaPlayer_controller.PlayTrack(track);
                    }
                    else if (IsVideoPlayerLoadedForStandby())
                    {
                        MuteVideoPlayerForLoading();
                        PauseLocalVideoPlayerAtZero();
                        ReportLocalPlayerReady();
                    }
                    else
                    {
                        YamaPlayer_controller.OnVideoPause();
                    }
                }
#endif
#if SSS_IWASYNC
                if (IsUsingIwaSync())
                {
                    if (IsCurrentDirectionTrackLoaded() && IsVideoPlayerPlaying())
                    {
                        MuteVideoPlayerForLoading();
                        PauseLocalVideoPlayerAtZero();
                        ReportLocalPlayerReady();
                    }
                    else if (IsCurrentDirectionTrackLoaded() && !IsVideoPlayerPlaying() && !Iwasync_core.isPrepared)
                    {
                        MuteVideoPlayerForLoading();
                        if (!Iwasync_core.paused) Iwasync_core.Pause();
                        Iwasync_core.Reload();
                    }
                }
#endif
            }
        }

        [NetworkCallable(100)]
        public void NetOnBeginLoading(int sessionId, int objectIndex)
        {
            LogStructuredEvent("NetOnBeginLoading", $"sessionId={sessionId} obj={objectIndex}");
            // 連打時に古いセッションの遅延イベントが後から到着した場合は無視する
            if (sessionId < _playbackSessionId) return;

            // Owner自身は StartHandling 内で同期的に初期化済みのため、ネットワークループバックによるリセットを防止
            bool alreadyInitializedOnLocal = (_localLoadingSessionId == sessionId);
            if (!alreadyInitializedOnLocal)
            {
                InitializeLoadingSessionLocal(sessionId, objectIndex);
                RecordExpectedPlayers();
            }

            if (_isPerformer)
            {
                SyncLocalPerformerState();
            }

            if (!Networking.IsOwner(gameObject) && !alreadyInitializedOnLocal)
            {
                RequestVideoLoadForSession(sessionId, objectIndex, false);
            }

            // 演者が存在する場合のみ動画ロード時間を利用してインスタンス内の通信遅延を計測
            if (HasActivePerformer())
            {
                TriggerBeaconLatencyPing();
            }

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
            }

            if (_performerUIController != null)
            {
                _performerUIController.OnStageLoadingBegan(objectIndex, sessionId);
            }
        }

        private void ReportLocalPlayerReady()
        {
            if (_localReadySessionId == _playbackSessionId) return;
            _localReadySessionId = _playbackSessionId;

            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : 1;
            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetNotifyPlayerLoadStatus),
                _playbackSessionId,
                localId,
                true,
                _isPerformer,
                Networking.GetServerTimeInMilliseconds()
            );
            if (_isPerformer && !_isStagePlaying)
            {
                ReportLocalPerformerOffsetToOwner();
            }
        }

        private void ReportLocalPlayerError()
        {
            if (_localReadySessionId == _playbackSessionId) return;
            if (_localErrorSessionId == _playbackSessionId) return;
            _localErrorSessionId = _playbackSessionId;

            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : 1;
            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetNotifyPlayerLoadStatus),
                _playbackSessionId,
                localId,
                false,
                _isPerformer,
                Networking.GetServerTimeInMilliseconds()
            );
        }

        [NetworkCallable(100)]
        public void NetNotifyPlayerLoadStatus(int sessionId, int playerId, bool isSuccess, bool isPerformer, int sendServerTime)
        {
            if (NetworkCalling.InNetworkCall)
            {
                if (!Utilities.IsValid(NetworkCalling.CallingPlayer)) return;
                playerId = NetworkCalling.CallingPlayer.playerId;
            }
            LogStructuredEvent("NetNotifyLoadStatus", $"pid={playerId} ok={isSuccess} perf={isPerformer}");
            UpdatePerformerIdList(playerId, isPerformer);

            // 動画ロード完了通知のサーバー時刻をピギーバック活用し、yt-dlp負荷が収まった状態での高精度な片道遅延サンプルを取得する
            // ただし上演中や、受信側自身がまだ動画ロード中（AVPro初期化等によるメインスレッドスパイク中）の場合は記録・中継しない
            if (!_isStagePlaying && Utilities.IsValid(Networking.LocalPlayer))
            {
                int localId = Networking.LocalPlayer.playerId;
                bool localIsReadyForSession = !_isWaitingForReady || (_localReadySessionId == sessionId);
                if (localId != playerId && sendServerTime != 0 && localIsReadyForSession)
                {
                    int rawDelayMs = ComputeServerDeltaMs(Networking.GetServerTimeInMilliseconds(), sendServerTime);
                    RecordDirectedPairDelay(playerId, localId, rawDelayMs);
                    UpdateNetworkDelay();

                    int beaconOrder = GetLocalBeaconIndex();
                    if (beaconOrder >= 0 && beaconOrder < 3)
                    {
                        _localBeaconRelaySentCount++;
                        SendCustomNetworkEvent(
                            NetworkEventTarget.All,
                            nameof(NetReceiveLatencyRecord),
                            playerId,
                            localId,
                            rawDelayMs
                        );
                    }
                }
            }

            if (!_isWaitingForReady || sessionId != _playbackSessionId) return;

            if (isSuccess)
            {
                RemoveFromList(_failedPlayerIds, playerId);
                if (!_readyPlayerIds.Contains(playerId))
                {
                    _readyPlayerIds.Add(playerId);
                }
            }
            else
            {
                if (!_readyPlayerIds.Contains(playerId) && !_failedPlayerIds.Contains(playerId))
                {
                    _failedPlayerIds.Add(playerId);
                }
            }

            if (Networking.IsOwner(gameObject))
            {
                EvaluatePlayersLoadState(false);
            }
        }

        private void RecordExpectedPlayers()
        {
            _expectedPlayerIds.Clear();
            _readyPlayerIds.Clear();
            _failedPlayerIds.Clear();

            int count = VRCPlayerApi.GetPlayerCount();
            if (count <= 0) return;

            VRCPlayerApi[] players = new VRCPlayerApi[count];
            VRCPlayerApi.GetPlayers(players);
            for (int i = 0; i < players.Length; i++)
            {
                if (Utilities.IsValid(players[i]))
                {
                    _expectedPlayerIds.Add(players[i].playerId);
                }
            }
        }

        private void EvaluatePlayersLoadState(bool isTimeout)
        {
            if (!Networking.IsOwner(gameObject) || !_isWaitingForReady) return;

            int totalExpected = 0;
            int readyCount = 0;
            int failedCount = 0;
            int totalPerformers = 0;
            int readyPerformers = 0;
            bool performerFailed = false;

            int count = VRCPlayerApi.GetPlayerCount();
            if (count > 0)
            {
                VRCPlayerApi[] players = new VRCPlayerApi[count];
                VRCPlayerApi.GetPlayers(players);
                for (int i = 0; i < players.Length; i++)
                {
                    VRCPlayerApi player = players[i];
                    if (!Utilities.IsValid(player)) continue;

                    int pid = player.playerId;
                    if (_expectedPlayerIds.Count > 0 && !_expectedPlayerIds.Contains(pid))
                    {
                        continue;
                    }

                    totalExpected++;
                    bool isReady = _readyPlayerIds.Contains(pid);
                    bool isFailed = _failedPlayerIds.Contains(pid) || (isTimeout && !isReady);
                    bool isPerf = _performerPlayerIds.Contains(pid);

                    if (isPerf)
                    {
                        totalPerformers++;
                    }

                    if (isReady)
                    {
                        readyCount++;
                        if (isPerf)
                        {
                            readyPerformers++;
                        }
                    }
                    else if (isFailed)
                    {
                        failedCount++;
                        if (isPerf)
                        {
                            performerFailed = true;
                        }
                    }
                }
            }

            if (_uiController != null)
            {
                bool hasPerformer = totalPerformers > 0;
                bool allPerformersReady = hasPerformer && readyPerformers >= totalPerformers && !performerFailed;
                _uiController.UpdateLoadProgress(
                    readyCount,
                    totalExpected,
                    failedCount,
                    ErrorAbortThreshold,
                    hasPerformer,
                    allPerformersReady,
                    performerFailed
                );
            }

            if (_performerUIController != null)
            {
                _performerUIController.OnLoadProgressUpdated(readyCount, totalExpected);
            }

            // 全員の応答が揃ったか、タイムアウトに達した時点でのみ中止/開始判定を確定する
            // （ロード進行中に1人の一時エラーが返った瞬間に即AbortしてForcePlayやリトライを潰すのを防止）
            bool allResponded = (readyCount + failedCount >= totalExpected);
            if (!isTimeout && !allResponded)
            {
                if (_pendingForceLaunchWhenOwnerReady && _pendingForceLaunchSessionId == _playbackSessionId &&
                    (_localReadySessionId == _playbackSessionId || IsVideoPlayerPlaying() || _localErrorSessionId == _playbackSessionId))
                {
                    _pendingForceLaunchWhenOwnerReady = false;
                    _pendingForceLaunchSessionId = -1;
                    TriggerStagePlaybackLaunch();
                }
                return;
            }

            // 1. 演者が1人でも読み込み失敗（またはタイムアウト未完了）している場合は割合に関係なく再生中止（Force Launchで無効化されていない場合）
            if (performerFailed && !_ignorePerformerError)
            {
                if (_enableUnityVideoPlayerFallback && !_useUnityVideoPlayerForSession && !_hasFallenBackInSession)
                {
                    ExecuteUnityVideoPlayerFallbackAsOwner();
                    return;
                }
                _lastAbortReason = isTimeout ? "PerformerTimeout" : "PerformerError";
                if (_uiController != null) _uiController.ConsumeForceLaunchIfOnce();
                AbortSynchronizedStagePlayback();
                return;
            }

            // 2. 失敗（またはタイムアウト未完了）したプレイヤーの割合が閾値（デフォルト50%）以上の場合は再生中止（Force Launchで無効化されていない場合）
            if (totalExpected > 0 && failedCount > 0 && !_ignoreThresholdError)
            {
                float failureRate = (float)failedCount / totalExpected;
                float thresholdRatio = Mathf.Clamp01(ErrorAbortThreshold / 100f);
                if (failureRate >= thresholdRatio)
                {
                    if (_enableUnityVideoPlayerFallback && !_useUnityVideoPlayerForSession && !_hasFallenBackInSession)
                    {
                        ExecuteUnityVideoPlayerFallbackAsOwner();
                        return;
                    }
                    _lastAbortReason = isTimeout ? "ThresholdTimeout" : "ThresholdExceeded";
                    if (_uiController != null) _uiController.ConsumeForceLaunchIfOnce();
                    AbortSynchronizedStagePlayback();
                    return;
                }
            }

            // 3. Force Play予約中であれば即座に上演開始、通常時はLoadedStandby(再生待機)へ遷移する
            if (_pendingForceLaunchWhenOwnerReady && _pendingForceLaunchSessionId == _playbackSessionId)
            {
                _pendingForceLaunchWhenOwnerReady = false;
                _pendingForceLaunchSessionId = -1;
                TriggerStagePlaybackLaunch();
            }
            else
            {
                EnterLoadedStandby();
            }
        }

        [NetworkCallable(100)]
        public void NetRequestUnityVideoPlayerFallback(int sessionId)
        {
            if (!Networking.IsOwner(gameObject) || !_isWaitingForReady || sessionId != _playbackSessionId) return;
            ExecuteUnityVideoPlayerFallbackAsOwner();
        }

        private void ExecuteUnityVideoPlayerFallbackAsOwner()
        {
            if (!Networking.IsOwner(gameObject) || !_isWaitingForReady || _hasFallenBackInSession) return;

            _hasFallenBackInSession = true;
            _useUnityVideoPlayerForSession = true;
            _readyPlayerIds.Clear();
            _failedPlayerIds.Clear();
            _localReadySessionId = -1;
            _localErrorSessionId = -1;
            _avProErrorCountInSession = 0;

            Debug.Log($"[SSS-Lifecycle] UnityVideoPlayerFallback | Session={_playbackSessionId} | Object={_playingObjectIndex}");
            RequestSerialization();

            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetFallbackToUnityVideoPlayer),
                _playbackSessionId,
                _playingObjectIndex
            );
        }

        [NetworkCallable(100)]
        public void NetFallbackToUnityVideoPlayer(int sessionId, int objectIndex)
        {
            LogStructuredEvent("NetUnityFallback", $"sessionId={sessionId} obj={objectIndex}");
            if (!_isWaitingForReady || sessionId != _playbackSessionId) return;

            _hasFallenBackInSession = true;
            _useUnityVideoPlayerForSession = true;
            _localReadySessionId = -1;
            _localErrorSessionId = -1;
            _avProErrorCountInSession = 0;
            _loadingStartTime = Time.time;

            RequestVideoLoadForSession(sessionId, objectIndex, Networking.IsOwner(gameObject));

            if (_uiController != null)
            {
                _uiController.RefreshPlaybackControlsUI();
                _uiController.RefreshDelayStatusUI();
            }
        }

        private void EnterLoadedStandby()
        {
            if (!Networking.IsOwner(gameObject) || !_isWaitingForReady) return;

            _isWaitingForReady = false;
            _isLoadedStandby = true;
            _isStagePlaying = false;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            RequestSerialization();

            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetEnterLoadedStandby),
                _playbackSessionId,
                _playingObjectIndex
            );
        }

        [NetworkCallable(100)]
        public void NetEnterLoadedStandby(int sessionId, int objectIndex)
        {
            if (sessionId != _playbackSessionId) return;
            LogStructuredEvent("NetEnterLoadedStandby", $"sessionId={sessionId} obj={objectIndex}");

            _isWaitingForReady = false;
            _isLoadedStandby = true;
            _isStagePlaying = false;
            _isWaitingForCooldownLoad = false;
            _pendingLoadSessionId = -1;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            _playingObjectIndex = objectIndex;
            _isStageOffsetLocked = true;
            Debug.Log($"[SSS-Lifecycle] LoadedStandby | Session={sessionId} | Object={objectIndex}");

            ApplyForcedPerformerBeaconModeIfNeeded();
            ApplyOffset();
            if (_isPerformer && !_isStagePlaying)
            {
                ReportLocalPerformerOffsetToOwner();
            }
            if (!_enableAudienceStaggeredStart)
            {
                PreSeekPausedPlayerForStageStart();
            }

            if (_uiController != null)
            {
                _uiController.SetSettingsLocked(true);
                _uiController.RefreshDelayStatusUI();
                _uiController.RefreshPlaybackControlsUI();
            }

            if (_performerUIController != null)
            {
                _performerUIController.OnStageLoadedStandby(objectIndex, sessionId);
            }
        }

        private void TriggerStagePlaybackLaunch()
        {
            if (!Networking.IsOwner(gameObject) || (!_isWaitingForReady && !_isLoadedStandby)) return;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            if (_uiController != null) _uiController.ConsumeForceLaunchIfOnce();
            BeginSynchronizedStagePlayback();
        }

        public void CheckReadyTimeout()
        {
            if (!Networking.IsOwner(gameObject) || !_isWaitingForReady) return;
            if (Time.time - _loadingStartTime >= ReadyTimeout - 0.1f)
            {
                EvaluatePlayersLoadState(true);
            }
        }

        private void BeginSynchronizedStagePlayback()
        {
            if (!Networking.IsOwner(gameObject) || (!_isWaitingForReady && !_isLoadedStandby)) return;

            _isWaitingForReady = false;
            _isLoadedStandby = false;
            _isStagePlaying = true;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            _stageStartServerTime = Networking.GetServerTimeInMilliseconds();
            _stageStartedInFallback = _useFallbackDelay || (VRCPlayerApi.GetPlayerCount() < 2) || (HasActivePerformer() && !_hasMeasuredNetworkDelay);
            _stageRepPerformerOffsetMs = _enableAudienceStaggeredStart ? AggregateRepresentativePerformerOffsetMs() : 0;
            _localStageRepPerformerOffsetMs = _stageRepPerformerOffsetMs;
            RequestSerialization();

#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                // Owner自身が読み込み失敗している状態で RequestSerialization を呼ぶと _stopped = true が全員へ送信され、
                // 読み込み完了していた他プレイヤーの動画まで停止してしまうため、Ownerが読み込み完了している場合のみシリアライズする
                if (!YamaPlayer_controller.Stopped)
                {
                    if (!Networking.IsOwner(YamaPlayer_controller.gameObject))
                    {
                        Networking.SetOwner(Networking.LocalPlayer, YamaPlayer_controller.gameObject);
                    }
                    YamaPlayer_controller.SetTime(0f);
                    YamaPlayer_controller.Paused = false;
                    YamaPlayer_controller.SyncTime = 0f;
                    YamaPlayer_controller.RequestSerialization();
                }
                else
                {
                    // Owner自身がリトライ待ちの場合は RequestSerialization を発火させずにローカルの _paused のみ解除しておく
                    YamaPlayer_controller.OnVideoPlay();
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                Iwasync_core.TakeOwnership();
                Iwasync_core.clockTime = _stageStartServerTime;
                if (Iwasync_core.isPlaying)
                {
                    Iwasync_core.Play();
                }
                Iwasync_core.RequestSerialization();
            }
#endif

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
                _uiController.RefreshPlaybackControlsUI();
            }

            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetStartStagePlayback),
                _playbackSessionId,
                _playingObjectIndex,
                _stageStartServerTime,
                _stageStartedInFallback,
                _stageRepPerformerOffsetMs
            );
        }

        private void AbortSynchronizedStagePlayback()
        {
            if (!Networking.IsOwner(gameObject) || (!_isWaitingForReady && !_isLoadedStandby)) return;

            _isWaitingForReady = false;
            _isLoadedStandby = false;
            _isStagePlaying = false;
            _isWaitingForCooldownLoad = false;
            _pendingLoadSessionId = -1;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            _playingObjectIndex = -1;
            _stageStartServerTime = 0;
            _stageStartedInFallback = false;
            RequestSerialization();

            StopVideoOnPlayer();

            if (_uiController != null)
            {
                _uiController.SetSettingsLocked(false);
                _uiController.RefreshPlaybackControlsUI();
            }

            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetAbortStagePlayback),
                _playbackSessionId
            );
        }

        public void RequestPlayOrForceLaunch()
        {
            if (_isLoadedStandby)
            {
                SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetRequestPlayLoaded), _playbackSessionId);
            }
            else if (_isWaitingForReady)
            {
                SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetRequestForceLaunchNow), _playbackSessionId);
            }
        }

        public void RequestStopFromUI()
        {
            if (!IsLoadingOrPlaying) return;
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetRequestStopFromPerformer), _playbackSessionId);
        }

        [NetworkCallable(100)]
        public void NetRequestPlayLoaded(int sessionId)
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (!_isLoadedStandby || _playbackSessionId != sessionId) return;

            TriggerStagePlaybackLaunch();
        }

        [NetworkCallable(100)]
        public void NetRequestStartFromPerformer(int objectIndex, bool ignoreThreshold, bool ignorePerformerError)
        {
            if (!Networking.IsOwner(gameObject)) return;
            // 既にロード待機中または上演中の場合は二重発火を防止
            if (IsLoadingOrPlaying) return;
            if (_directions == null || objectIndex < 0 || objectIndex >= _directions.Length) return;
            if (_directions[objectIndex] == null) return;

            // メインUIへ操作指示を反映し、メインUIを操作した場合と完全に同等の処理を実行する
            if (_uiController != null)
            {
                _uiController.ApplyForceLaunchFromPerformerRequest(ignoreThreshold, ignorePerformerError);
            }
            _ignoreThresholdError = ignoreThreshold;
            _ignorePerformerError = ignorePerformerError;

            StartHandling(objectIndex);
        }

        [NetworkCallable(100)]
        public void NetRequestForceLaunchNow(int sessionId)
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (_playbackSessionId != sessionId) return;

            if (_isLoadedStandby)
            {
                TriggerStagePlaybackLaunch();
                return;
            }

            if (!_isWaitingForReady) return;

            _ignoreThresholdError = true;
            _ignorePerformerError = true;

            // Ownerが既に準備完了/再生中/エラー確定済みなら即座に上演開始
            if (_localReadySessionId == sessionId || IsVideoPlayerPlaying() || _localErrorSessionId == sessionId)
            {
                TriggerStagePlaybackLaunch();
                return;
            }

            // Owner自身がまだクールダウンまたはyt-dlp解決中の場合は予約し、3.5秒の安全フォールバックを設けて永久無反応を防ぐ
            _pendingForceLaunchWhenOwnerReady = true;
            _pendingForceLaunchSessionId = sessionId;
            SendCustomEventDelayedSeconds(nameof(ExecutePendingForceLaunchTimeout), 3.5f);
        }

        public void ExecutePendingForceLaunchTimeout()
        {
            if (!Networking.IsOwner(gameObject) || !_isWaitingForReady) return;
            if (!_pendingForceLaunchWhenOwnerReady || _pendingForceLaunchSessionId != _playbackSessionId) return;

            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            TriggerStagePlaybackLaunch();
        }

        [NetworkCallable(100)]
        public void NetRequestStopFromPerformer(int sessionId)
        {
            if (!Networking.IsOwner(gameObject)) return;
            if (_playbackSessionId != sessionId) return;
            if (!IsLoadingOrPlaying) return;

            if (_isWaitingForReady || _isLoadedStandby)
            {
                AbortSynchronizedStagePlayback();
            }
            else
            {
                _isWaitingForReady = false;
                _isLoadedStandby = false;
                _isStagePlaying = false;
                _isWaitingForCooldownLoad = false;
                _pendingLoadSessionId = -1;
                _pendingForceLaunchWhenOwnerReady = false;
                _pendingForceLaunchSessionId = -1;
                _playingObjectIndex = -1;
                _stageStartServerTime = 0;
                _stageStartedInFallback = false;
                RequestSerialization();

                StopVideoOnPlayer();

                if (_uiController != null)
                {
                    _uiController.SetSettingsLocked(false);
                    _uiController.RefreshPlaybackControlsUI();
                }

                SendCustomNetworkEvent(
                    NetworkEventTarget.All,
                    nameof(NetAbortStagePlayback),
                    _playbackSessionId
                );
            }
        }

        [NetworkCallable(100)]
        public void NetAbortStagePlayback(int sessionId)
        {
            if (sessionId != _playbackSessionId) return;
            LogStructuredEvent("NetAbortPlayback", $"sessionId={sessionId} reason={_lastAbortReason}");

            _isWaitingForReady = false;
            _isLoadedStandby = false;
            _isStagePlaying = false;
            _isWaitingForCooldownLoad = false;
            _pendingLoadSessionId = -1;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            _playingObjectIndex = -1;
            _stageStartServerTime = 0;
            _stageStartedInFallback = false;

            StopLocalVideoPlayer();
            RestoreVideoPlayerVolume();
            StopAllDirections();
            OnStagePlaybackEnded();

            if (_uiController != null)
            {
                _uiController.RefreshPlaybackControlsUI();
            }

            if (_performerUIController != null)
            {
                _performerUIController.OnStagePlaybackAborted(sessionId);
            }
        }

        [NetworkCallable(100)]
        public void NetStartStagePlayback(int sessionId, int objectIndex, int startServerTime, bool startedInFallback, int repPerformerOffsetMs)
        {
            // 直前に押した古いセッションの再生開始イベントが遅れて到着した場合は無視する
            if (sessionId != _playbackSessionId) return;
            if (_localStartedSessionId == sessionId) return;
            LogStructuredEvent("NetStartPlayback", $"sessionId={sessionId} obj={objectIndex} startMs={startServerTime} fb={startedInFallback} oRep={repPerformerOffsetMs}");
            _localStartedSessionId = sessionId;

            _isWaitingForCooldownLoad = false;
            _pendingLoadSessionId = -1;
            _pendingForceLaunchWhenOwnerReady = false;
            _pendingForceLaunchSessionId = -1;
            _playbackSessionId = sessionId;
            _playingObjectIndex = objectIndex;
            _stageStartServerTime = startServerTime;
            _stageStartedInFallback = startedInFallback;
            _localStageRepPerformerOffsetMs = repPerformerOffsetMs;
            _isWaitingForReady = false;
            _isLoadedStandby = false;
            _isStagePlaying = true;
            _isStageOffsetLocked = true;
            _isWaitingForStaggeredStart = false;
            _staggeredStartSessionId = -1;
            _verifySeekSessionId = -1;
            _lastStaggeredWaitMs = 0;
            _lastStartWasSeekJoin = false;

            ApplyForcedPerformerBeaconModeIfNeeded();

            if (_uiController != null)
            {
                _uiController.SetSettingsLocked(true);
            }

            ApplyOffset();

            // 動画を正常に読み込めたプレイヤーのみ即座に音声復元・再生再開・シーク・演出を開始する。
            // まだyt-dlp解決中またはリトライ待ちのプレイヤーは、旧動画の誤再生や先行発火を防ぐため OnVideoStart 時点で同時に開始する。
            if (IsVideoPlayerPlaying() || _localReadySessionId == sessionId)
            {
                if (_enableAudienceStaggeredStart && HasActivePerformer() && !_isPerformer)
                {
                    int localOffMs = Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
                    int waitMs = ComputeAudienceStaggeredWaitMsPure(Networking.GetServerTimeInMilliseconds(), startServerTime, repPerformerOffsetMs, localOffMs);
                    _lastStaggeredWaitMs = waitMs;
                    if (waitMs > 5)
                    {
                        _isWaitingForStaggeredStart = true;
                        _staggeredStartSessionId = sessionId;
                        MuteVideoPlayerForLoading();
                        PauseLocalVideoPlayerAtZero();
                        Debug.Log($"[SSS-Start] Session={sessionId} Role=Aud Mode=StaggeredWait oRepMs={repPerformerOffsetMs} oLocalMs={localOffMs} WaitMs={waitMs}");
                        SendCustomEventDelayedSeconds(nameof(OnAudienceStaggeredStart), waitMs / 1000f);
                    }
                    else
                    {
                        _lastStartWasSeekJoin = true;
                        Debug.Log($"[SSS-Start] Session={sessionId} Role=Aud Mode=SeekJoin oRepMs={repPerformerOffsetMs} oLocalMs={localOffMs} WaitMs={waitMs}");
                        ExecuteLocalStagePlaybackStart(true);
                    }
                }
                else
                {
                    int elapsedMs = ComputeServerDeltaMs(Networking.GetServerTimeInMilliseconds(), startServerTime);
                    bool needSeek = !_enableAudienceStaggeredStart || (elapsedMs > 100);
                    Debug.Log($"[SSS-Start] Session={sessionId} Role={(_isPerformer ? "Perf" : "Aud")} Mode={(_enableAudienceStaggeredStart ? "PerfNoWait" : "Legacy")} oRepMs={repPerformerOffsetMs} oLocalMs={Mathf.RoundToInt(GetOffsetSeconds() * 1000f)} WaitMs=0");
                    ExecuteLocalStagePlaybackStart(needSeek);
                }
            }
            else
            {
                StopAllDirections();
            }

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
                _uiController.RefreshPlaybackControlsUI();
            }

            if (_performerUIController != null)
            {
                _performerUIController.OnStagePlaybackStarted(objectIndex, sessionId);
            }
        }

        public void OnAudienceStaggeredStart()
        {
            if (!_isStagePlaying || !_isWaitingForStaggeredStart || _staggeredStartSessionId != _playbackSessionId) return;
            _isWaitingForStaggeredStart = false;
            ExecuteLocalStagePlaybackStart(false);
        }

        private void ExecuteLocalStagePlaybackStart(bool seekToTarget)
        {
            RestoreVideoPlayerVolume();
            _localResumeRealtime = Time.realtimeSinceStartup;
            _localResumeSeq++;
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                if (Iwasync_core.paused)
                {
                    Iwasync_core.Play();
                }
            }
            else
            {
                ResumeLocalVideoPlayer();
            }
#else
            ResumeLocalVideoPlayer();
#endif
            if (seekToTarget)
            {
                SeekLocalVideoToCurrentStageTime();
            }
            SyncActiveDirection(true);

            if (_enableAudienceStaggeredStart && _verifySeekDelaySeconds > 0.2f)
            {
                _verifySeekSessionId = _playbackSessionId;
                SendCustomEventDelayedSeconds(nameof(VerifyPostStartVideoSync), _verifySeekDelaySeconds);
            }
        }

        public void VerifyPostStartVideoSync()
        {
            if (!_isStagePlaying || _isWaitingForStaggeredStart || _verifySeekSessionId != _playbackSessionId) return;
            _verifySeekSessionId = -1;
            if (!IsVideoPlayerPlaying()) return;

            float videoTime = GetCurrentVideoTime();
            float targetTime = GetTargetStageVideoTime();
            float diffSec = videoTime - targetTime;
            float duration = DebugVideoDuration;
            if (DebugIsVideoLooping && duration > 0.5f && !float.IsInfinity(duration))
            {
                float half = duration * 0.5f;
                while (diffSec > half) diffSec -= duration;
                while (diffSec < -half) diffSec += duration;
            }

            bool shouldSeek = ShouldTriggerVerifySeekPure(
                _isPerformer,
                diffSec,
                Time.deltaTime,
                _verifySeekAudienceLateThresholdSec,
                _verifySeekAudienceEarlyThresholdSec,
                _verifySeekPerformerThresholdSec
            );
            _lastVerifySeekDiffMs = diffSec * 1000f;
            _lastVerifySeekDidSeek = shouldSeek;
            if (shouldSeek)
            {
                SeekLocalVideoToCurrentStageTime();
                SyncTimelineToTargetStageTime();
            }
            Debug.Log($"[SSS-VerifySeek] Session={_playbackSessionId} Role={(_isPerformer ? "Perf" : "Aud")} DiffMs={_lastVerifySeekDiffMs:F1} DidSeek={shouldSeek} VideoT={videoTime * 1000f:F0} TargetT={targetTime * 1000f:F0} FrameMs={Time.deltaTime * 1000f:F1}");
        }

        #endregion

        #region Latency Calculation (Bidirectional Triangulation & 2-Player Pair Method)

        public void RequestLatencyUpdate()
        {
            if (_useRttDelayEstimator)
            {
                SampleRttNow();
                return;
            }
            if (_isStagePlaying) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            if (!HasActivePerformer() || _useFallbackDelay) return;
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetRequestBeaconPings));
            SendLatencyPing();
        }

        [NetworkCallable(100)]
        public void NetRequestBeaconPings()
        {
            if (_useRttDelayEstimator || _isStagePlaying) return;
            TriggerBeaconLatencyPing();
        }

        private void TriggerBeaconLatencyPing()
        {
            if (_useRttDelayEstimator || _isStagePlaying) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            if (!HasActivePerformer() || _useFallbackDelay) return;
            int beaconOrder = GetLocalBeaconIndex();
            if (beaconOrder >= 0 && beaconOrder < 3)
            {
                float delay = 0.05f + beaconOrder * 0.15f;
                SendCustomEventDelayedSeconds(nameof(SendLatencyPing), delay);
            }
        }

        public void SendLatencyPing()
        {
            if (_isStagePlaying) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            _localBeaconPingSentCount++;
            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetReceiveLatencyPing),
                Networking.LocalPlayer.playerId,
                Networking.GetServerTimeInMilliseconds()
            );
        }

        [NetworkCallable(100)]
        public void NetReceiveLatencyPing(int senderId, int sendServerTime)
        {
            if (_isStagePlaying)
            {
                _playbackLatencyRpcCount++;
                return;
            }
            if (NetworkCalling.InNetworkCall)
            {
                if (!Utilities.IsValid(NetworkCalling.CallingPlayer)) return;
                senderId = NetworkCalling.CallingPlayer.playerId;
            }
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            int localId = Networking.LocalPlayer.playerId;
            if (localId == senderId) return;

            int rawDelayMs = ComputeServerDeltaMs(Networking.GetServerTimeInMilliseconds(), sendServerTime);

            RecordDirectedPairDelay(senderId, localId, rawDelayMs);
            RequestThrottledLatencyUpdate();

            int beaconOrder = GetLocalBeaconIndex();
            if (beaconOrder >= 0 && beaconOrder < 3)
            {
                _localBeaconRelaySentCount++;
                SendCustomNetworkEvent(
                    NetworkEventTarget.All,
                    nameof(NetReceiveLatencyRecord),
                    senderId,
                    localId,
                    rawDelayMs
                );
            }
        }

        [NetworkCallable(100)]
        public void NetReceiveLatencyRecord(int senderId, int receiverId, int delayMs)
        {
            if (_isStagePlaying)
            {
                _playbackLatencyRpcCount++;
                return;
            }
            if (NetworkCalling.InNetworkCall)
            {
                if (!Utilities.IsValid(NetworkCalling.CallingPlayer))
                {
                    _rejectedLatencyRpcCount++;
                    return;
                }
                int callerId = NetworkCalling.CallingPlayer.playerId;
                if (callerId != receiverId || !IsPlayerBeacon(callerId))
                {
                    _rejectedLatencyRpcCount++;
                    return;
                }
            }
            // 受信者本人は NetReceiveLatencyPing / NetNotifyPlayerLoadStatus 内で既に記録済みのため重複履歴投入を防ぐ
            if (Utilities.IsValid(Networking.LocalPlayer) && Networking.LocalPlayer.playerId == receiverId) return;
            RecordDirectedPairDelay(senderId, receiverId, delayMs);
            RequestThrottledLatencyUpdate();
        }

        private void RequestThrottledLatencyUpdate()
        {
            float elapsed = Time.time - _lastLatencyRecalcTime;
            if (elapsed >= 0.35f)
            {
                UpdateNetworkDelay();
            }
            else if (!_isLatencyRecalcScheduled)
            {
                _isLatencyRecalcScheduled = true;
                SendCustomEventDelayedSeconds(nameof(ExecuteThrottledLatencyUpdate), 0.35f - elapsed);
            }
        }

        public void ExecuteThrottledLatencyUpdate()
        {
            _isLatencyRecalcScheduled = false;
            if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked)
            {
                _hasPendingLatencyUpdate = true;
                return;
            }
            UpdateNetworkDelay();
        }

        public void SetDesignatedBeacons(int slot0, int slot1, int slot2)
        {
            // 重複ID除去
            if (slot1 >= 0 && slot1 == slot0) slot1 = -1;
            if (slot2 >= 0 && (slot2 == slot0 || slot2 == slot1)) slot2 = -1;

            _beaconPlayerId0 = slot0;
            _beaconPlayerId1 = slot1;
            _beaconPlayerId2 = slot2;

            if (Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }

            if (!_isStagePlaying)
            {
                UpdateNetworkDelay();
                ApplyOffset();
                if (HasActivePerformer())
                {
                    RequestLatencyUpdate();
                }
            }
        }

        private void ApplyForcedPerformerBeaconModeIfNeeded()
        {
            if (!IsLocalForcedPerformerBeacon || !IsLoadingOrPlaying) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;

            _forcedPerformerBeaconActivatedInSession = true;
            int localId = Networking.LocalPlayer.playerId;
            if (!_isPerformer)
            {
                _isPerformer = true;
                ApplyOffset();
                ApplyPerformerObjects();
                UpdatePerformerIdList(localId, true);
                if (!_isStagePlaying)
                {
                    SyncLocalPerformerState();
                }
                if (_performerUIController != null)
                {
                    _performerUIController.OnPerformerRoleChanged(true);
                }
            }
        }

        private bool IsPlayerBeacon(int targetPlayerId)
        {
            if (targetPlayerId < 0) return false;
            int count = VRCPlayerApi.GetPlayerCount();
            if (count <= 0) return false;

            VRCPlayerApi[] players = new VRCPlayerApi[count];
            VRCPlayerApi.GetPlayers(players);
            int[] playerIds = new int[count];
            int validCount = 0;
            for (int i = 0; i < players.Length; i++)
            {
                if (Utilities.IsValid(players[i]))
                {
                    playerIds[validCount++] = players[i].playerId;
                }
            }
            int[] activePlayerIds = new int[validCount];
            for (int i = 0; i < validCount; i++) activePlayerIds[i] = playerIds[i];

            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            int perfCount = _performerPlayerIds != null ? _performerPlayerIds.Count : 0;
            int[] performerIds = new int[perfCount + (_isPerformer ? 1 : 0)];
            for (int i = 0; i < perfCount; i++) performerIds[i] = _performerPlayerIds[i].Int;
            if (_isPerformer && localId >= 0) performerIds[perfCount] = localId;

            return ResolveBeaconIndexPure(targetPlayerId, activePlayerIds, performerIds, _beaconPlayerId0, _beaconPlayerId1, _beaconPlayerId2) < 3;
        }

        private int GetLocalBeaconIndex()
        {
            if (!Utilities.IsValid(Networking.LocalPlayer)) return -1;
            int localId = Networking.LocalPlayer.playerId;

            int count = VRCPlayerApi.GetPlayerCount();
            if (count <= 0) return 0;

            VRCPlayerApi[] players = new VRCPlayerApi[count];
            VRCPlayerApi.GetPlayers(players);

            int[] playerIds = new int[count];
            int validCount = 0;
            for (int i = 0; i < players.Length; i++)
            {
                if (Utilities.IsValid(players[i]))
                {
                    playerIds[validCount] = players[i].playerId;
                    validCount++;
                }
            }
            int[] activePlayerIds = new int[validCount];
            for (int i = 0; i < validCount; i++) activePlayerIds[i] = playerIds[i];

            int perfCount = _performerPlayerIds != null ? _performerPlayerIds.Count : 0;
            int[] performerIds = new int[perfCount + (_isPerformer ? 1 : 0)];
            for (int i = 0; i < perfCount; i++)
            {
                performerIds[i] = _performerPlayerIds[i].Int;
            }
            if (_isPerformer)
            {
                performerIds[perfCount] = localId;
            }

            return ResolveBeaconIndexPure(localId, activePlayerIds, performerIds, _beaconPlayerId0, _beaconPlayerId1, _beaconPlayerId2);
        }

        public int ResolveBeaconIndexPure(int localId, int[] playerIds, int[] performerIds, int slot0, int slot1, int slot2)
        {
            if (playerIds == null || playerIds.Length == 0) return 0;

            int[] designated = new int[3];
            designated[0] = ContainsInt(playerIds, slot0) ? slot0 : -1;
            designated[1] = ContainsInt(playerIds, slot1) ? slot1 : -1;
            designated[2] = ContainsInt(playerIds, slot2) ? slot2 : -1;

            for (int k = 0; k < 3; k++)
            {
                if (designated[k] == localId) return k;
            }

            int openSlots = 0;
            for (int k = 0; k < 3; k++)
            {
                if (designated[k] < 0) openSlots++;
            }
            if (openSlots <= 0) return 3;

            bool hasDesignatedPerformerBeacon = designated[0] >= 0;
            bool localIsPerformer = ContainsInt(performerIds, localId);

            // Slot 0 が明示指定されている場合は実演者に負荷を掛けないため、空き枠の自動補完から実演者を除外する
            if (hasDesignatedPerformerBeacon && localIsPerformer)
            {
                return 3;
            }

            int higherAutoCount = 0;
            for (int i = 0; i < playerIds.Length; i++)
            {
                int pid = playerIds[i];
                if (pid == localId) continue;
                if (pid == designated[0] || pid == designated[1] || pid == designated[2]) continue;

                bool otherIsPerformer = ContainsInt(performerIds, pid);
                if (hasDesignatedPerformerBeacon)
                {
                    if (!otherIsPerformer && pid < localId)
                    {
                        higherAutoCount++;
                    }
                }
                else
                {
                    if (localIsPerformer)
                    {
                        if (otherIsPerformer && pid < localId)
                        {
                            higherAutoCount++;
                        }
                    }
                    else
                    {
                        if (otherIsPerformer || pid < localId)
                        {
                            higherAutoCount++;
                        }
                    }
                }
            }

            if (higherAutoCount >= openSlots) return 3;

            int seenOpen = 0;
            for (int k = 0; k < 3; k++)
            {
                if (designated[k] < 0)
                {
                    if (seenOpen == higherAutoCount) return k;
                    seenOpen++;
                }
            }
            return 3;
        }

        private bool ContainsInt(int[] arr, int value)
        {
            if (arr == null || value < 0) return false;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] == value) return true;
            }
            return false;
        }

        private bool IsPlayerActiveInList(VRCPlayerApi[] players, int targetId)
        {
            if (targetId < 0 || players == null) return false;
            for (int i = 0; i < players.Length; i++)
            {
                if (Utilities.IsValid(players[i]) && players[i].playerId == targetId) return true;
            }
            return false;
        }

        private string GetPairKey(int player1, int player2)
        {
            return player1 < player2 ? $"{player1}_{player2}" : $"{player2}_{player1}";
        }

        private void RecordDirectedPairDelay(int senderId, int receiverId, int rawDelayMs)
        {
            if (senderId == receiverId) return;
            if (!_knownPlayers.Contains(senderId)) _knownPlayers.Add(senderId);
            if (!_knownPlayers.Contains(receiverId)) _knownPlayers.Add(receiverId);

            int nowServerMs = Networking.GetServerTimeInMilliseconds();

            // 異常値保護（時計ズレ δ を相殺できるよう符号付きのまま保持する）
            bool isOutlier = rawDelayMs < -2000 || rawDelayMs > 5000;
            int clampedRaw = Mathf.Clamp(rawDelayMs, -2000, 5000);
            string dirKey = $"{senderId}_{receiverId}";
            int filteredDirDelay = clampedRaw;

            // 現行 Operational: 直近3サンプル窓の最小値フィルタ
            if (_directedPairPrev1.TryGetValue(dirKey, TokenType.Int, out DataToken prev1Token))
            {
                int prev1 = prev1Token.Int;
                filteredDirDelay = Mathf.Min(clampedRaw, prev1);
                if (_directedPairPrev2.TryGetValue(dirKey, TokenType.Int, out DataToken prev2Token))
                {
                    filteredDirDelay = Mathf.Min(filteredDirDelay, prev2Token.Int);
                }
                _directedPairPrev2.SetValue(dirKey, prev1);
            }
            _directedPairPrev1.SetValue(dirKey, clampedRaw);
            _directedPairDelays.SetValue(dirKey, filteredDirDelay);

            string revKey = $"{receiverId}_{senderId}";
            int pairDelay;
            if (_directedPairDelays.TryGetValue(revKey, TokenType.Int, out DataToken revToken))
            {
                pairDelay = Mathf.Max(0, (filteredDirDelay + revToken.Int) / 2);
            }
            else
            {
                pairDelay = Mathf.Max(0, filteredDirDelay);
            }

            string undirectedKey = GetPairKey(senderId, receiverId);
            _pairDelays.SetValue(undirectedKey, pairDelay);

            // 方式A (Shadow / Opt-in): N=9 時刻付き履歴・異常値除外・中央値・鮮度管理
            int filteredMedDelay = filteredDirDelay;
            float skewMs = 0f;
            if (isOutlier)
            {
                _directedOutlierCount++;
            }
            else
            {
                DataList valList;
                DataList timeList;
                if (_directedHistoryValues.TryGetValue(dirKey, TokenType.DataList, out DataToken valToken) &&
                    _directedHistoryTimes.TryGetValue(dirKey, TokenType.DataList, out DataToken timeToken))
                {
                    valList = valToken.DataList;
                    timeList = timeToken.DataList;
                }
                else
                {
                    valList = new DataList();
                    timeList = new DataList();
                    _directedHistoryValues.SetValue(dirKey, valList);
                    _directedHistoryTimes.SetValue(dirKey, timeList);
                }

                valList.Add(rawDelayMs);
                timeList.Add(nowServerMs);
                while (valList.Count > DirectedHistoryCapacity)
                {
                    valList.RemoveAt(0);
                    timeList.RemoveAt(0);
                }

                int[] freshBuf = new int[valList.Count];
                int freshCount = 0;
                for (int i = 0; i < valList.Count; i++)
                {
                    int age = ComputeServerDeltaMs(nowServerMs, timeList[i].Int);
                    if (age >= -5000 && age <= _methodAMaxSampleAgeMs)
                    {
                        freshBuf[freshCount++] = valList[i].Int;
                    }
                }

                if (freshCount > 0)
                {
                    filteredMedDelay = Mathf.RoundToInt(ComputeMedianFromBuffer(freshBuf, freshCount));
                    _directedMedianDelays.SetValue(dirKey, filteredMedDelay);
                    _directedMedianTimestamps.SetValue(dirKey, nowServerMs);
                    _directedMedianSampleCounts.SetValue(dirKey, freshCount);

                    int biAvgMed;
                    if (_directedMedianDelays.TryGetValue(revKey, TokenType.Int, out DataToken revMedToken) &&
                        _directedMedianTimestamps.TryGetValue(revKey, TokenType.Int, out DataToken revTimeToken) &&
                        ComputeServerDeltaMs(nowServerMs, revTimeToken.Int) <= _methodAMaxSampleAgeMs)
                    {
                        int revMed = revMedToken.Int;
                        biAvgMed = Mathf.Max(0, (filteredMedDelay + revMed) / 2);
                        skewMs = senderId < receiverId
                            ? (filteredMedDelay - revMed) * 0.5f
                            : (revMed - filteredMedDelay) * 0.5f;
                        _pairSkewMs.SetValue(undirectedKey, skewMs);
                        if (Mathf.Abs(skewMs) > 500f)
                        {
                            _clockSkewAnomalyCount++;
                        }
                    }
                    else
                    {
                        biAvgMed = Mathf.Max(0, filteredMedDelay);
                    }
                    _undirectedMedianDelays.SetValue(undirectedKey, biAvgMed);
                    _undirectedMedianTimestamps.SetValue(undirectedKey, nowServerMs);
                }
            }

            // 16スロット生サンプルリングへ記録（SSSDelayDebugMonitor が単方向参照で読み取る）
            int slot = _recentSampleSeq % RecentSampleRingSize;
            _recentSampleServerTime[slot] = nowServerMs;
            _recentSampleSender[slot] = senderId;
            _recentSampleReceiver[slot] = receiverId;
            _recentSampleRawMs[slot] = rawDelayMs;
            _recentSampleFilteredMin3Ms[slot] = filteredDirDelay;
            _recentSampleFilteredMedMs[slot] = filteredMedDelay;
            _recentSampleSkewMs[slot] = skewMs;
            _recentSampleOutlier[slot] = isOutlier;
            _recentSampleSeq++;
        }

        public int GetDelayWithTwoPlayers(int player1, int player2)
        {
            if (player1 == player2) return -1;
            string key = GetPairKey(player1, player2);
            if (_pairDelays.TryGetValue(key, TokenType.Int, out DataToken token))
            {
                return token.Int;
            }
            return -1;
        }

        public DataDictionary GetMyLatencyRecords()
        {
            DataDictionary results = new DataDictionary();
            if (!Utilities.IsValid(Networking.LocalPlayer)) return results;

            int localId = Networking.LocalPlayer.playerId;
            for (int i = 0; i < _knownPlayers.Count; i++)
            {
                int otherId = _knownPlayers[i].Int;
                if (otherId == localId) continue;

                VRCPlayerApi otherPlayer = VRCPlayerApi.GetPlayerById(otherId);
                if (!Utilities.IsValid(otherPlayer)) continue;

                int record = GetDelayWithTwoPlayers(localId, otherId);
                if (record >= 0)
                {
                    results.SetValue(otherId, record);
                }
            }
            return results;
        }

        private bool HasBidirectionalPairDelay(int player1, int player2)
        {
            if (player1 == player2) return false;
            string keyAB = $"{player1}_{player2}";
            string keyBA = $"{player2}_{player1}";
            return _directedPairDelays.ContainsKey(keyAB) && _directedPairDelays.ContainsKey(keyBA);
        }

        public int ComputeServerDeltaMs(int currentMs, int previousMs)
        {
            long diff = (long)currentMs - (long)previousMs;
            if (diff > 2147483647L) diff -= 4294967296L;
            else if (diff < -2147483648L) diff += 4294967296L;
            return (int)diff;
        }

        public float ComputeIQRFromBuffer(int[] buffer, int count)
        {
            if (buffer == null || count < 2) return 0f;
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
            int half = count / 2;
            int[] lower = new int[half];
            for (int i = 0; i < half; i++) lower[i] = sorted[i];
            int upperStart = (count + 1) / 2;
            int upperLen = count - upperStart;
            int[] upper = new int[upperLen];
            for (int i = 0; i < upperLen; i++) upper[i] = sorted[upperStart + i];

            float q1 = ComputeMedianFromBuffer(lower, half);
            float q3 = ComputeMedianFromBuffer(upper, upperLen);
            return Mathf.Max(0f, q3 - q1);
        }

        public bool EvaluateMethodAConfidencePure(int candidateCount, int minEdgeSamples, float iqrMs, int ageMs)
        {
            return candidateCount > 0
                && minEdgeSamples >= _methodAMinDirectedSamples
                && iqrMs <= _methodAMaxIqrMs
                && ageMs >= 0
                && ageMs <= _methodAMaxSampleAgeMs;
        }

        public float ComputeMedianFromBuffer(int[] buffer, int count)
        {
            if (count <= 0) return -1f;
            for (int i = 1; i < count; i++)
            {
                int key = buffer[i];
                int j = i - 1;
                while (j >= 0 && buffer[j] > key)
                {
                    buffer[j + 1] = buffer[j];
                    j--;
                }
                buffer[j + 1] = key;
            }
            int mid = count / 2;
            if ((count % 2) == 1)
            {
                return buffer[mid];
            }
            return (buffer[mid - 1] + buffer[mid]) * 0.5f;
        }

        public float GetServerDelaySeconds()
        {
            DataDictionary records = GetMyLatencyRecords();
            if (records.Count <= 0) return 0f;

            int localId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            DataList keys = records.GetKeys();
            int keyCount = keys.Count;

            // 1. 3人以上での三角測量（全3辺で双方向計測が完了し時計ズレδが相殺された三角形を優先し、全候補の中央値で単一ペア異常値を排除）
            if (keyCount >= 2)
            {
                int maxTriangles = (keyCount * (keyCount - 1)) / 2;
                int[] biPerfTriangles = new int[maxTriangles];
                int biPerfCount = 0;
                int[] biAllTriangles = new int[maxTriangles];
                int biAllCount = 0;
                int[] fallbackPerfTriangles = new int[maxTriangles];
                int fallbackPerfCount = 0;
                int[] fallbackAllTriangles = new int[maxTriangles];
                int fallbackAllCount = 0;

                for (int x = keyCount - 1; x >= 0; x--)
                {
                    for (int y = x - 1; y >= 0; y--)
                    {
                        int playerX = keys[x].Int;
                        int playerY = keys[y].Int;
                        int delayXY = GetDelayWithTwoPlayers(playerX, playerY);
                        if (delayXY < 0) continue;

                        int delayX = records[playerX].Int;
                        int delayY = records[playerY].Int;
                        int candidateMs = Mathf.Max(0, (delayX + delayY - delayXY) / 2);
                        bool involvesPerformer = _performerPlayerIds.Contains(playerX) || _performerPlayerIds.Contains(playerY);
                        bool isFullyBidirectional = localId >= 0
                            && HasBidirectionalPairDelay(localId, playerX)
                            && HasBidirectionalPairDelay(localId, playerY)
                            && HasBidirectionalPairDelay(playerX, playerY);

                        if (isFullyBidirectional)
                        {
                            biAllTriangles[biAllCount++] = candidateMs;
                            if (involvesPerformer)
                            {
                                biPerfTriangles[biPerfCount++] = candidateMs;
                            }
                        }

                        fallbackAllTriangles[fallbackAllCount++] = candidateMs;
                        if (involvesPerformer)
                        {
                            fallbackPerfTriangles[fallbackPerfCount++] = candidateMs;
                        }
                    }
                }

                float medianTriangleMs = -1f;
                if (biAllCount > 0)
                {
                    medianTriangleMs = ComputeMedianFromBuffer(biAllTriangles, biAllCount);
                }
                else if (fallbackPerfCount > 0)
                {
                    medianTriangleMs = ComputeMedianFromBuffer(fallbackPerfTriangles, fallbackPerfCount);
                }
                else if (fallbackAllCount > 0)
                {
                    medianTriangleMs = ComputeMedianFromBuffer(fallbackAllTriangles, fallbackAllCount);
                }

                if (medianTriangleMs >= 0f)
                {
                    _hasMeasuredNetworkDelay = true;
                    return medianTriangleMs / 1000f;
                }
            }

            // 2. 2人インスタンス時（または三角ペア成立前）の双方向ペア遅延折半方式（中央値採用）
            int[] biPerfPairs = new int[keyCount];
            int biPerfPairCount = 0;
            int[] biAllPairs = new int[keyCount];
            int biAllPairCount = 0;
            int[] fallbackPerfPairs = new int[keyCount];
            int fallbackPerfPairCount = 0;
            int[] fallbackAllPairs = new int[keyCount];
            int fallbackAllPairCount = 0;

            for (int i = keyCount - 1; i >= 0; i--)
            {
                int otherId = keys[i].Int;
                int delayMs = records[otherId].Int;
                bool isPerf = _performerPlayerIds.Contains(otherId);
                bool isBi = localId >= 0 && HasBidirectionalPairDelay(localId, otherId);

                if (isBi)
                {
                    biAllPairs[biAllPairCount++] = delayMs;
                    if (isPerf)
                    {
                        biPerfPairs[biPerfPairCount++] = delayMs;
                    }
                }

                fallbackAllPairs[fallbackAllPairCount++] = delayMs;
                if (isPerf)
                {
                    fallbackPerfPairs[fallbackPerfPairCount++] = delayMs;
                }
            }

            float medianPairMs = -1f;
            if (biPerfPairCount > 0)
            {
                medianPairMs = ComputeMedianFromBuffer(biPerfPairs, biPerfPairCount);
            }
            else if (biAllPairCount > 0)
            {
                medianPairMs = ComputeMedianFromBuffer(biAllPairs, biAllPairCount);
            }
            else if (fallbackPerfPairCount > 0)
            {
                medianPairMs = ComputeMedianFromBuffer(fallbackPerfPairs, fallbackPerfPairCount);
            }
            else if (fallbackAllPairCount > 0)
            {
                medianPairMs = ComputeMedianFromBuffer(fallbackAllPairs, fallbackAllPairCount);
            }

            if (medianPairMs >= 0f)
            {
                _hasMeasuredNetworkDelay = true;
                return (medianPairMs * 0.5f) / 1000f;
            }

            return 0f;
        }

        public int EvaluateRttSamplePure(int rawRttMs, int prevValidRttMs, int maxValidMs, int maxJumpMs)
        {
            if (rawRttMs <= 0 || rawRttMs > maxValidMs) return 1;
            if (prevValidRttMs > 0 && Mathf.Abs(rawRttMs - prevValidRttMs) > maxJumpMs) return 2;
            return 0;
        }

        public float ComputeClampedPerformerOffsetSecondsPure(int baseSystemDelayMs, int humanOffsetMs, float networkDelaySec)
        {
            float baseSec = Mathf.Clamp(baseSystemDelayMs, 0, 500) / 1000f;
            float humanSec = Mathf.Clamp(humanOffsetMs, -200, 200) / 1000f;
            return Mathf.Clamp(baseSec + humanSec + networkDelaySec, 0f, 1.5f);
        }

        private void ScheduleRttPollIfNeeded()
        {
            if (!_useRttDelayEstimator || _isRttPollScheduled) return;
            if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked) return;
            _isRttPollScheduled = true;
            float interval = Mathf.Max(0.5f, _rttSampleIntervalSeconds);
            SendCustomEventDelayedSeconds(nameof(PollRttDelaySample), interval);
        }

        public void PollRttDelaySample()
        {
            _isRttPollScheduled = false;
            if (!_useRttDelayEstimator) return;
            if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked)
            {
                _hasPendingLatencyUpdate = true;
                return;
            }
            SampleRttNow();
            ScheduleRttPollIfNeeded();
        }

        public void SampleRttNow()
        {
            if (!_useRttDelayEstimator) return;
            if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked)
            {
                _hasPendingLatencyUpdate = true;
                return;
            }

            int rawRtt = Stats.RoundTripTime;
            if (!Networking.IsNetworkSettled && rawRtt <= 0) return;

            int eval = EvaluateRttSamplePure(rawRtt, _rttPrevValidMs, _rttMaxValidMs, _rttMaxJumpMs);
            if (eval != 0)
            {
                _rttConsecutiveFailCount++;
                if (_rttConsecutiveFailCount >= _rttGuardFailThreshold && !_rttGuardFallbackActive)
                {
                    _rttGuardFallbackActive = true;
                    Debug.Log($"[SSS-Delay] Ev=RttGuardFallback Reason={(eval == 1 ? "Range" : "Jump")} RawRtt={rawRtt} PrevRtt={_rttPrevValidMs} FailCount={_rttConsecutiveFailCount}");
                    ApplyOffset();
                    if (_uiController != null) _uiController.RefreshDelayStatusUI();
                }
                return;
            }

            _rttConsecutiveFailCount = 0;
            bool wasGuardFallback = _rttGuardFallbackActive;
            _rttGuardFallbackActive = false;
            _rttPrevValidMs = rawRtt;

            _rttRing[_rttRingWriteIdx] = rawRtt;
            _rttRingWriteIdx = (_rttRingWriteIdx + 1) % RttRingCapacity;
            if (_rttRingCount < RttRingCapacity) _rttRingCount++;

            int[] tmp = new int[_rttRingCount];
            for (int i = 0; i < _rttRingCount; i++) tmp[i] = _rttRing[i];
            _rttMedianMs = ComputeMedianFromBuffer(tmp, _rttRingCount);

            float prevDelay = _networkDelay;
            _networkDelay = Mathf.Clamp((_rttMedianMs * 0.5f) / 1000f, 0f, 1.0f);
            _hasMeasuredNetworkDelay = true;
            _lastLatencyRecalcTime = Time.time;

            if (wasGuardFallback || Mathf.Abs(_networkDelay - prevDelay) > 0.001f)
            {
                ApplyOffset();
                if (_isPerformer && !_isStagePlaying)
                {
                    int curOffMs = Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
                    if (Mathf.Abs(curOffMs - _lastReportedPerformerOffsetMs) >= 5)
                    {
                        _lastReportedPerformerOffsetMs = curOffMs;
                        SyncLocalPerformerState();
                    }
                }
                if (_uiController != null) _uiController.RefreshDelayStatusUI();
            }
        }

        public void UpdateNetworkDelay()
        {
            if (_useRttDelayEstimator)
            {
                SampleRttNow();
                return;
            }
            // 上演中かつ既に自分のオフセットが確定している既存プレイヤーは、上演終了まで遅延再計算・オフセット更新を保留する
            if (_isStagePlaying && !_isWaitingForReady && _isStageOffsetLocked)
            {
                _hasPendingLatencyUpdate = true;
                return;
            }

            _lastLatencyRecalcTime = Time.time;
            float prevDelay = _networkDelay;
            float prevShadowDelay = _shadowMethodADelaySeconds;
            bool prevShadowConfident = _shadowMethodAConfident;
            _networkDelay = Mathf.Clamp(GetServerDelaySeconds(), 0f, 1f);
            ComputeMethodAForLocalPlayer();
            bool activeChanged = _delayEstimatorMode == 1
                ? (Mathf.Abs(_shadowMethodADelaySeconds - prevShadowDelay) > 0.001f || _shadowMethodAConfident != prevShadowConfident)
                : (Mathf.Abs(_networkDelay - prevDelay) > 0.001f);

            if (_isStagePlaying && !_isWaitingForReady)
            {
                // 上演中に途中参加したプレイヤー本人のみ、自身の初回遅延計測が完了した時点で一度だけオフセットを適用しロックする
                bool readyToLock = _delayEstimatorMode == 1 ? _shadowMethodAValid : _hasMeasuredNetworkDelay;
                if (readyToLock)
                {
                    _isStageOffsetLocked = true;
                    if (activeChanged)
                    {
                        ApplyOffset();
                    }
                }
            }
            else
            {
                if (activeChanged)
                {
                    ApplyOffset();
                }
            }

            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
            }
        }

        private void ComputeMethodAForLocalPlayer()
        {
            if (!Utilities.IsValid(Networking.LocalPlayer))
            {
                _shadowMethodAValid = false;
                _shadowMethodAConfident = false;
                return;
            }
            int localId = Networking.LocalPlayer.playerId;
            int nowMs = Networking.GetServerTimeInMilliseconds();

            int[] candOut = new int[3]; // [0]=count, [1]=minEdgeSamples, [2]=maxAgeMs
            float[] iqrOut = new float[1];
            float estMs = EstimatePlayerServerDelayMsInternal(localId, nowMs, candOut, iqrOut);

            if (estMs >= 0f)
            {
                _shadowMethodADelaySeconds = Mathf.Clamp(estMs / 1000f, 0f, 1f);
                _shadowMethodAValid = true;
                _shadowMethodACandidateCount = candOut[0];
                _shadowMethodAMinEdgeSamples = candOut[1];
                _shadowMethodAAgeMs = candOut[2];
                _shadowMethodAIqrMs = iqrOut[0];
                _shadowMethodAConfident = EvaluateMethodAConfidencePure(
                    _shadowMethodACandidateCount,
                    _shadowMethodAMinEdgeSamples,
                    _shadowMethodAIqrMs,
                    _shadowMethodAAgeMs
                );
            }
            else
            {
                _shadowMethodADelaySeconds = 0f;
                _shadowMethodAValid = false;
                _shadowMethodACandidateCount = 0;
                _shadowMethodAMinEdgeSamples = 0;
                _shadowMethodAAgeMs = 0;
                _shadowMethodAIqrMs = 0f;
                _shadowMethodAConfident = false;
            }
        }

        public float EstimatePlayerServerDelayMs(int targetPlayerId)
        {
            if (targetPlayerId < 0) return -1f;
            return EstimatePlayerServerDelayMsInternal(targetPlayerId, Networking.GetServerTimeInMilliseconds(), null, null);
        }

        private float EstimatePlayerServerDelayMsInternal(int targetId, int nowMs, int[] candOut, float[] iqrOut)
        {
            DataDictionary records = new DataDictionary();
            DataDictionary edgeSamples = new DataDictionary();
            DataDictionary edgeAges = new DataDictionary();

            for (int i = 0; i < _knownPlayers.Count; i++)
            {
                int otherId = _knownPlayers[i].Int;
                if (otherId == targetId) continue;
                VRCPlayerApi otherPlayer = VRCPlayerApi.GetPlayerById(otherId);
                if (!Utilities.IsValid(otherPlayer)) continue;

                string undirKey = GetPairKey(targetId, otherId);
                if (!_undirectedMedianDelays.TryGetValue(undirKey, TokenType.Int, out DataToken dTok)) continue;
                if (!_undirectedMedianTimestamps.TryGetValue(undirKey, TokenType.Int, out DataToken tTok)) continue;
                int age = ComputeServerDeltaMs(nowMs, tTok.Int);
                if (age < -5000 || age > _methodAMaxSampleAgeMs) continue;

                records.SetValue(otherId, dTok.Int);
                edgeAges.SetValue(otherId, age);

                int s1 = _directedMedianSampleCounts.TryGetValue($"{targetId}_{otherId}", TokenType.Int, out DataToken sc1) ? sc1.Int : 0;
                int s2 = _directedMedianSampleCounts.TryGetValue($"{otherId}_{targetId}", TokenType.Int, out DataToken sc2) ? sc2.Int : 0;
                edgeSamples.SetValue(otherId, Mathf.Min(s1 > 0 ? s1 : s2, s2 > 0 ? s2 : s1));
            }

            if (records.Count <= 0) return -1f;

            DataList keys = records.GetKeys();
            int keyCount = keys.Count;

            if (keyCount >= 2)
            {
                int maxT = (keyCount * (keyCount - 1)) / 2;
                int[] biAll = new int[maxT]; int biAllN = 0;
                int[] fbPerf = new int[maxT]; int fbPerfN = 0;
                int[] fbAll = new int[maxT]; int fbAllN = 0;
                int minSamplesBi = 999, maxAgeBi = 0;
                int minSamplesFbP = 999, maxAgeFbP = 0;
                int minSamplesFbA = 999, maxAgeFbA = 0;

                for (int x = keyCount - 1; x >= 0; x--)
                {
                    for (int y = x - 1; y >= 0; y--)
                    {
                        int px = keys[x].Int;
                        int py = keys[y].Int;
                        string xyKey = GetPairKey(px, py);
                        if (!_undirectedMedianDelays.TryGetValue(xyKey, TokenType.Int, out DataToken xyTok)) continue;
                        if (!_undirectedMedianTimestamps.TryGetValue(xyKey, TokenType.Int, out DataToken xyTimeTok)) continue;
                        int xyAge = ComputeServerDeltaMs(nowMs, xyTimeTok.Int);
                        if (xyAge < -5000 || xyAge > _methodAMaxSampleAgeMs) continue;

                        int cand = Mathf.Max(0, (records[px].Int + records[py].Int - xyTok.Int) / 2);
                        bool invPerf = _performerPlayerIds.Contains(px) || _performerPlayerIds.Contains(py);
                        bool isBi = _directedMedianDelays.ContainsKey($"{targetId}_{px}") && _directedMedianDelays.ContainsKey($"{px}_{targetId}")
                                 && _directedMedianDelays.ContainsKey($"{targetId}_{py}") && _directedMedianDelays.ContainsKey($"{py}_{targetId}")
                                 && _directedMedianDelays.ContainsKey($"{px}_{py}") && _directedMedianDelays.ContainsKey($"{py}_{px}");

                        int eMin = Mathf.Min(edgeSamples[px].Int, edgeSamples[py].Int);
                        int eAge = Mathf.Max(xyAge, Mathf.Max(edgeAges[px].Int, edgeAges[py].Int));

                        if (isBi)
                        {
                            biAll[biAllN++] = cand;
                            if (eMin < minSamplesBi) minSamplesBi = eMin;
                            if (eAge > maxAgeBi) maxAgeBi = eAge;
                        }
                        fbAll[fbAllN++] = cand;
                        if (eMin < minSamplesFbA) minSamplesFbA = eMin;
                        if (eAge > maxAgeFbA) maxAgeFbA = eAge;
                        if (invPerf)
                        {
                            fbPerf[fbPerfN++] = cand;
                            if (eMin < minSamplesFbP) minSamplesFbP = eMin;
                            if (eAge > maxAgeFbP) maxAgeFbP = eAge;
                        }
                    }
                }

                if (biAllN > 0)
                {
                    if (candOut != null) { candOut[0] = biAllN; candOut[1] = minSamplesBi == 999 ? 0 : minSamplesBi; candOut[2] = maxAgeBi; }
                    if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(biAll, biAllN);
                    return ComputeMedianFromBuffer(biAll, biAllN);
                }
                if (fbPerfN > 0)
                {
                    if (candOut != null) { candOut[0] = fbPerfN; candOut[1] = minSamplesFbP == 999 ? 0 : minSamplesFbP; candOut[2] = maxAgeFbP; }
                    if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(fbPerf, fbPerfN);
                    return ComputeMedianFromBuffer(fbPerf, fbPerfN);
                }
                if (fbAllN > 0)
                {
                    if (candOut != null) { candOut[0] = fbAllN; candOut[1] = minSamplesFbA == 999 ? 0 : minSamplesFbA; candOut[2] = maxAgeFbA; }
                    if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(fbAll, fbAllN);
                    return ComputeMedianFromBuffer(fbAll, fbAllN);
                }
            }

            int[] biP = new int[keyCount]; int biPN = 0;
            int[] biA = new int[keyCount]; int biAN = 0;
            int[] fbP = new int[keyCount]; int fbPN = 0;
            int[] fbA = new int[keyCount]; int fbAN = 0;
            int bestMinS = 999, bestMaxAge = 0;

            for (int i = keyCount - 1; i >= 0; i--)
            {
                int oid = keys[i].Int;
                int dMs = records[oid].Int;
                bool isPerf = _performerPlayerIds.Contains(oid);
                bool isBi = _directedMedianDelays.ContainsKey($"{targetId}_{oid}") && _directedMedianDelays.ContainsKey($"{oid}_{targetId}");
                int s = edgeSamples[oid].Int;
                int a = edgeAges[oid].Int;
                if (s < bestMinS) bestMinS = s;
                if (a > bestMaxAge) bestMaxAge = a;

                if (isBi)
                {
                    biA[biAN++] = dMs;
                    if (isPerf) biP[biPN++] = dMs;
                }
                fbA[fbAN++] = dMs;
                if (isPerf) fbP[fbPN++] = dMs;
            }

            float pairMed = -1f;
            int usedN = 0;
            if (biPN > 0) { usedN = biPN; if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(biP, biPN) * 0.5f; pairMed = ComputeMedianFromBuffer(biP, biPN); }
            else if (biAN > 0) { usedN = biAN; if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(biA, biAN) * 0.5f; pairMed = ComputeMedianFromBuffer(biA, biAN); }
            else if (fbPN > 0) { usedN = fbPN; if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(fbP, fbPN) * 0.5f; pairMed = ComputeMedianFromBuffer(fbP, fbPN); }
            else if (fbAN > 0) { usedN = fbAN; if (iqrOut != null) iqrOut[0] = ComputeIQRFromBuffer(fbA, fbAN) * 0.5f; pairMed = ComputeMedianFromBuffer(fbA, fbAN); }

            if (pairMed >= 0f)
            {
                if (candOut != null) { candOut[0] = usedN; candOut[1] = bestMinS == 999 ? 0 : bestMinS; candOut[2] = bestMaxAge; }
                return pairMed * 0.5f;
            }
            return -1f;
        }

        private void RemovePlayerFromDelayDictionaries(int leftId)
        {
            string pfx = $"{leftId}_";
            string sfx = $"_{leftId}";
            RemoveKeysForPlayer(_pairDelays, pfx, sfx);
            RemoveKeysForPlayer(_directedPairDelays, pfx, sfx);
            RemoveKeysForPlayer(_directedPairPrev1, pfx, sfx);
            RemoveKeysForPlayer(_directedPairPrev2, pfx, sfx);
            RemoveKeysForPlayer(_directedHistoryValues, pfx, sfx);
            RemoveKeysForPlayer(_directedHistoryTimes, pfx, sfx);
            RemoveKeysForPlayer(_directedMedianDelays, pfx, sfx);
            RemoveKeysForPlayer(_directedMedianTimestamps, pfx, sfx);
            RemoveKeysForPlayer(_directedMedianSampleCounts, pfx, sfx);
            RemoveKeysForPlayer(_undirectedMedianDelays, pfx, sfx);
            RemoveKeysForPlayer(_undirectedMedianTimestamps, pfx, sfx);
            RemoveKeysForPlayer(_pairSkewMs, pfx, sfx);
        }

        private void RemoveKeysForPlayer(DataDictionary dict, string prefix, string suffix)
        {
            if (dict == null || dict.Count == 0) return;
            DataList keys = dict.GetKeys();
            for (int i = keys.Count - 1; i >= 0; i--)
            {
                if (keys[i].TokenType == TokenType.String)
                {
                    string k = keys[i].String;
                    if (k.StartsWith(prefix) || k.EndsWith(suffix))
                    {
                        dict.Remove(k);
                    }
                }
            }
        }

        private void OnStagePlaybackEnded()
        {
            _isWaitingForCooldownLoad = false;
            _pendingLoadSessionId = -1;
            _isStageOffsetLocked = false;
            _isWaitingForStaggeredStart = false;
            _staggeredStartSessionId = -1;
            _verifySeekSessionId = -1;
            _localStageRepPerformerOffsetMs = 0;
            if (Networking.IsOwner(gameObject))
            {
                _stageRepPerformerOffsetMs = 0;
            }
            if (_uiController != null)
            {
                _uiController.SetSettingsLocked(false);
            }

            // 上演中にトリガーから退出して演者状態がロックされていた場合、上演終了時点で実際のエリア在室状態(_isInsidePerformerArea)へ同期解除する
            if (_isPerformer != _isInsidePerformerArea)
            {
                _isPerformer = _isInsidePerformerArea;
                if (_forcedPerformerBeaconActivatedInSession && !_isPerformer)
                {
                    _forcedPerformerBeaconRestoredAfterSession = true;
                }
                ApplyOffset();
                ApplyPerformerObjects();
                SyncLocalPerformerState();
                if (_performerUIController != null)
                {
                    _performerUIController.OnPerformerRoleChanged(_isPerformer);
                }
            }

            if (_hasPendingLatencyUpdate)
            {
                _hasPendingLatencyUpdate = false;
                _postStageLatencyRecalcCount++;
                UpdateNetworkDelay();
                ApplyOffset();
                if (HasActivePerformer())
                {
                    TriggerBeaconLatencyPing();
                }
            }
            if (_useRttDelayEstimator)
            {
                ScheduleRttPollIfNeeded();
            }
        }

        #endregion

        #region Independent Private Methods

        private void InitializeBridges()
        {
            if (_yamaBridge == null) _yamaBridge = GetComponentInChildren<SSSYamaBridge>(true);
            if (_yamaBridge != null)
            {
                _yamaBridge.SSSCore = this;
#if SSS_YAMAPLAYER
                if (YamaPlayer_controller != null) _yamaBridge.Controller = YamaPlayer_controller;
#endif
            }

            if (_iwaSyncBridge == null) _iwaSyncBridge = GetComponentInChildren<SSSIwaSyncBridge>(true);
            if (_iwaSyncBridge != null)
            {
                _iwaSyncBridge.SSSCore = this;
#if SSS_IWASYNC
                if (Iwasync_core != null) _iwaSyncBridge.IwasyncCore = Iwasync_core;
#endif
            }

            if (_uiController == null && transform.parent != null)
            {
                _uiController = transform.parent.GetComponentInChildren<SSSUIController>(true);
            }
            if (_uiController != null)
            {
                _uiController.SSSCore = this;
            }

            if (_performerUIController == null && transform.parent != null)
            {
                _performerUIController = transform.parent.GetComponentInChildren<SSSPerformerUIController>(true);
            }
            if (_performerUIController != null)
            {
                _performerUIController.SSSCore = this;
                if (_uiController != null)
                {
                    _performerUIController.MainUIController = _uiController;
                    _uiController.PerformerUIController = _performerUIController;
                }
            }
        }

        private void InitializeVolumeTemp()
        {
            float initialVol = GetVideoPlayerVolume();
            if (initialVol > 0.0f)
            {
                _volumeTemp = initialVol;
            }
        }

        private void TakeOwnership()
        {
            if (Utilities.IsValid(Networking.LocalPlayer) && !Networking.IsOwner(Networking.LocalPlayer, gameObject))
            {
                VRCPlayerApi prevOwner = Networking.GetOwner(gameObject);
                int prevOwnId = Utilities.IsValid(prevOwner) ? prevOwner.playerId : -1;
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
                LogStructuredEvent("TakeOwnership", $"prevOwn={prevOwnId}");
            }
        }

        private void LogStructuredEvent(string evName, string details)
        {
            if (!_enableStructuredLog) return;
            int serverMs = Networking.GetServerTimeInMilliseconds();
            int meId = Utilities.IsValid(Networking.LocalPlayer) ? Networking.LocalPlayer.playerId : -1;
            VRCPlayerApi owner = Networking.GetOwner(gameObject);
            int ownId = Utilities.IsValid(owner) ? owner.playerId : -1;
            Debug.Log($"[SSS][T={serverMs}][Me={meId}][Own={ownId}][Sess={_playbackSessionId}][Ev={evName}] {details}");
        }

        private void ApplyPerformerObjects()
        {
            if (_performerEnableObjects != null)
            {
                for (int i = 0; i < _performerEnableObjects.Length; i++)
                {
                    GameObject obj = _performerEnableObjects[i];
                    if (obj == null || IsProtectedSystemObject(obj)) continue;
                    if (obj.activeSelf != _isPerformer)
                    {
                        obj.SetActive(_isPerformer);
                    }
                }
            }

            if (_performerDisableObjects != null)
            {
                bool activeForCurrentRole = !_isPerformer;
                for (int i = 0; i < _performerDisableObjects.Length; i++)
                {
                    GameObject obj = _performerDisableObjects[i];
                    if (obj == null || IsProtectedSystemObject(obj)) continue;
                    if (obj.activeSelf != activeForCurrentRole)
                    {
                        obj.SetActive(activeForCurrentRole);
                    }
                }
            }
        }

        /// <summary>
        /// Note: Runtime/Editor parity with StageSyncSystem_Editor.IsProtectedSystemObject (verified by SSSAutomatedTestRunner).
        /// </summary>
        private bool IsProtectedSystemObject(GameObject obj)
        {
            if (obj == null) return true;
            Transform t = obj.transform;

            // 1. SSSCore自身・子階層（Bridge等）・親階層（Stage Sync Systemルート等）の保護
            if (t == transform || transform.IsChildOf(t) || t.IsChildOf(transform)) return true;

            // 2. SSSの主要コンポーネントおよび動画プレイヤーを含むオブジェクト（またはその親階層）の保護
            if (obj.GetComponentInChildren<SSSCore>(true) != null) return true;
            if (obj.GetComponentInChildren<DirectionController>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSUIController>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSPerformerUIController>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSPerformerTrigger>(true) != null) return true;
            if (obj.GetComponentInChildren<SSSPerformerProximityChecker>(true) != null) return true;
            if (obj.GetComponentInChildren<DirectionObject>(true) != null) return true;
            if (obj.GetComponentInChildren<DirectionSwitch>(true) != null) return true;
            if (obj.GetComponentInChildren<PerformerChecker>(true) != null) return true;
            if (obj.GetComponentInChildren<UIOperatorChecker>(true) != null) return true;
#if SSS_YAMAPLAYER
            if (obj.GetComponentInChildren<Controller>(true) != null) return true;
#endif
#if SSS_IWASYNC
            if (obj.GetComponentInChildren<VideoCore>(true) != null) return true;
#endif

            // 3. 動画プレイヤー・演出オブジェクトの子階層の保護
#if SSS_YAMAPLAYER
            if (YamaPlayer_controller != null && t.IsChildOf(YamaPlayer_controller.transform)) return true;
#endif
#if SSS_IWASYNC
            if (Iwasync_core != null && t.IsChildOf(Iwasync_core.transform)) return true;
#endif
            if (_directions != null)
            {
                for (int i = 0; i < _directions.Length; i++)
                {
                    if (_directions[i] != null && t.IsChildOf(_directions[i].transform)) return true;
                }
            }

            // 4. Stage Sync System の UI 階層および演者端末階層の保護
            if (transform.parent != null)
            {
                Transform uiRoot = transform.parent.Find("UI");
                if (uiRoot != null && (t == uiRoot || uiRoot.IsChildOf(t) || t.IsChildOf(uiRoot))) return true;

                Transform perfUiRoot = transform.parent.Find("Performer Portable UI");
                if (perfUiRoot != null && (t == perfUiRoot || perfUiRoot.IsChildOf(t) || t.IsChildOf(perfUiRoot))) return true;
            }
            if (_performerUIController != null)
            {
                Transform perfTransform = _performerUIController.transform;
                if (t == perfTransform || perfTransform.IsChildOf(t) || t.IsChildOf(perfTransform)) return true;
            }

            return false;
        }

        private bool ShouldPlayDirection(DirectionObject dirObj)
        {
            if (dirObj == null) return false;
            if (_isPerformer && !dirObj.playForPerformer) return false;
            return true;
        }

        private void SyncActiveDirection(bool play)
        {
            if (_directions == null) return;

            bool anyActivated = false;
            for (int i = 0; i < _directions.Length; i++)
            {
                if (_directions[i] == null) continue;
                bool shouldBeActive = play && (i == _playingObjectIndex) && ShouldPlayDirection(_directions[i]);
                if (shouldBeActive)
                {
                    DirectionSetting(_directions[i], true);
                    _activeDirectionIndex = i;
                    anyActivated = true;
                }
                else if (_directions[i].gameObject.activeSelf)
                {
                    DirectionSetting(_directions[i], false);
                }
            }

            if (!anyActivated)
            {
                _activeDirectionIndex = -1;
            }
        }

        private void StopAllDirections()
        {
            if (_directions == null) return;
            for (int i = 0; i < _directions.Length; i++)
            {
                if (_directions[i] != null)
                {
                    DirectionSetting(_directions[i], false);
                }
            }
            _activeDirectionIndex = -1;
        }

        private void DirectionSetting(DirectionObject dirObj, bool toggle)
        {
            if (dirObj == null) return;

            if (toggle)
            {
                if (!dirObj.gameObject.activeSelf)
                {
                    dirObj.gameObject.SetActive(true);
                }
                dirObj.playableDirector.time = _stageStartServerTime != 0 ? GetTargetStageVideoTime() : GetCurrentVideoTime();
                dirObj.playableDirector.Play();
            }
            else
            {
                dirObj.playableDirector.Stop();
                dirObj.playableDirector.time = 0.0f;
                if (dirObj.gameObject.activeSelf)
                {
                    dirObj.gameObject.SetActive(false);
                }
            }
        }

        #endregion

        #region Video Player Dependent Methods

        // 導入されている動画プレイヤーのみ判定する（SSS_YAMAPLAYER / SSS_IWASYNC は SSSVideoPlayerDefineManager が自動設定）
        private bool HasYamaPlayerAssigned()
        {
#if SSS_YAMAPLAYER
            return YamaPlayer_controller != null;
#else
            return false;
#endif
        }

        private bool HasIwaSyncAssigned()
        {
#if SSS_IWASYNC
            return Iwasync_core != null;
#else
            return false;
#endif
        }

        private bool IsUsingYamaPlayer()
        {
            bool hasYama = HasYamaPlayerAssigned();
            if (_videoPlayerType == VideoPlayerType.YamaPlayer && hasYama) return true;
            if (!HasIwaSyncAssigned() && hasYama) return true;
            return false;
        }

        private bool IsUsingIwaSync()
        {
            bool hasIwa = HasIwaSyncAssigned();
            if (_videoPlayerType == VideoPlayerType.IwaSync && hasIwa) return true;
            if (!HasYamaPlayerAssigned() && hasIwa) return true;
            return false;
        }

        private bool IsCurrentDirectionTrackLoaded()
        {
            if (_directions == null || _playingObjectIndex < 0 || _playingObjectIndex >= _directions.Length) return false;
            VRCUrl effectiveUrl = GetEffectiveVideoUrl(_playingObjectIndex);
            string targetUrl = effectiveUrl != null ? effectiveUrl.Get() : "";
            if (string.IsNullOrEmpty(targetUrl)) return false;

#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                return YamaPlayer_controller.Track.GetUrl() == targetUrl;
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                return Iwasync_core.url != null && Iwasync_core.url.Get() == targetUrl;
            }
#endif
            return true;
        }

        private void LoadVideoOnPlayer(int objectIndex)
        {
            DirectionObject dir = _directions[objectIndex];
            if (dir == null) return;
            VRCUrl targetUrl = GetEffectiveVideoUrl(objectIndex);

#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                if (!Networking.IsOwner(YamaPlayer_controller.gameObject))
                {
                    Networking.SetOwner(Networking.LocalPlayer, YamaPlayer_controller.gameObject);
                }

                // 既存トラック停止後に OnVideoPause で _paused = true を保持した状態で PlayTrack を1回のみシリアライズ実行する
                StopLocalVideoPlayer();
                if (YamaPlayer_controller.VideoPlayerHandle != null)
                {
                    YamaPlayer_controller.VideoPlayerHandle.UseFallbackHandle = false;
                }
                Yamadev.YamaStream.VideoPlayerType targetPlayerType = _useUnityVideoPlayerForSession
                    ? Yamadev.YamaStream.VideoPlayerType.UnityVideoPlayer
                    : Yamadev.YamaStream.VideoPlayerType.AVProVideoPlayer;
                if (YamaPlayer_controller.VideoPlayerType != targetPlayerType)
                {
                    YamaPlayer_controller.VideoPlayerType = targetPlayerType;
                }
                YamaPlayer_controller.OnVideoPause();
                Track track = Track.New(
                    targetPlayerType,
                    dir.directionName,
                    targetUrl
                );
                YamaPlayer_controller.PlayTrack(track);
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                Iwasync_core.TakeOwnership();
                _isInternalVideoStop = true;
                Iwasync_core.Stop();
                _isInternalVideoStop = false;
                if (!Iwasync_core.muted)
                {
                    Iwasync_core.muted = true;
                }
                // 通常は AVPro (_MODE_STREAM) を使用し、フォールバック/強制指定時は UnityVideoPlayer (_MODE_VIDEO) を使用する。
                // PlayURL 直後に Pause() を呼んで _paused = true を同一シリアライズで同期し、0秒地点で確実に停止させる。
                uint targetMode = _useUnityVideoPlayerForSession ? _MODE_VIDEO : _MODE_STREAM;
                Iwasync_core.PlayURL(targetMode, targetUrl);
                Iwasync_core.Pause();
                Iwasync_core.RequestSerialization();
            }
#endif
        }

        private bool IsVideoPlayerPlaying()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer()) return YamaPlayer_controller.IsPlaying;
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync()) return Iwasync_core.isPlaying;
#endif
            return false;
        }

        private bool IsVideoPlayerLoadedForStandby()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                return !YamaPlayer_controller.Stopped &&
                       !YamaPlayer_controller.IsLoading &&
                       (YamaPlayer_controller.IsPlaying || YamaPlayer_controller.Paused);
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync()) return Iwasync_core.isPlaying;
#endif
            return false;
        }

        private bool IsVideoPlayerPaused()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer()) return YamaPlayer_controller.Paused;
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync()) return Iwasync_core.paused;
#endif
            return false;
        }

        private void PauseLocalVideoPlayerAtZero()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                if (YamaPlayer_controller.VideoPlayerHandle != null)
                {
                    YamaPlayer_controller.VideoPlayerHandle.Pause();
                    YamaPlayer_controller.VideoPlayerHandle.VideoTime = 0f;
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                if (!Iwasync_core.paused)
                {
                    Iwasync_core.Pause();
                }
                if (_iwaSyncBridge != null)
                {
                    _iwaSyncBridge.SeekDirect(0f);
                }
            }
#endif
        }

        private void ResumeLocalVideoPlayer()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                if (YamaPlayer_controller.VideoPlayerHandle != null)
                {
                    YamaPlayer_controller.VideoPlayerHandle.Play();
                }
                // エラー発生後のリトライ待ち中（Stopped == true）や既にIsPlaying判定の場合でも内部の _paused を確実に解除しておく
                // （後からリトライで読み込めた際に Controller.OnVideoStart で再び Pause されるのを防止する）
                if (YamaPlayer_controller.Paused)
                {
                    YamaPlayer_controller.OnVideoPlay();
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                Iwasync_core.Play();
            }
#endif
        }

        private float ClampStageVideoTime(float targetTime)
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                float duration = YamaPlayer_controller.Duration;
                if (duration > 0f && !float.IsInfinity(duration))
                {
                    if (YamaPlayer_controller.Loop)
                    {
                        targetTime = targetTime % duration;
                    }
                    else
                    {
                        targetTime = Mathf.Clamp(targetTime, 0f, duration);
                    }
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                float duration = Iwasync_core.duration;
                if (duration > 0f && !float.IsInfinity(duration))
                {
                    if (Iwasync_core.loop)
                    {
                        targetTime = targetTime % duration;
                    }
                    else
                    {
                        targetTime = Mathf.Clamp(targetTime, 0f, duration);
                    }
                }
            }
#endif

            return targetTime;
        }

        private float GetTargetStageVideoTime()
        {
            if (!_isStagePlaying || _stageStartServerTime == 0) return GetCurrentVideoTime();

            float elapsedSeconds = ComputeServerDeltaMs(Networking.GetServerTimeInMilliseconds(), _stageStartServerTime) / 1000f;
            float targetTime;
            if (_enableAudienceStaggeredStart && HasActivePerformer())
            {
                if (_isPerformer)
                {
                    targetTime = Mathf.Max(0f, elapsedSeconds);
                }
                else
                {
                    int repMs = StageRepPerformerOffsetMs;
                    int audMs = Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
                    float audDelaySec = Mathf.Max(0f, (repMs - audMs) / 1000f);
                    targetTime = Mathf.Max(0f, elapsedSeconds - audDelaySec);
                }
            }
            else
            {
                targetTime = Mathf.Max(0f, elapsedSeconds + GetOffsetSeconds());
            }

            return ClampStageVideoTime(targetTime);
        }

        private void SeekLocalVideoToCurrentStageTime()
        {
            if (!_isStagePlaying) return;

            if (_stageStartServerTime == 0)
            {
#if SSS_YAMAPLAYER
                if (IsUsingYamaPlayer())
                {
                    YamaPlayer_controller.ForceSync();
                }
#endif
                return;
            }

            float targetTime = GetTargetStageVideoTime();

#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                if (YamaPlayer_controller.VideoPlayerHandle != null && !YamaPlayer_controller.IsLive && YamaPlayer_controller.IsPlaying)
                {
                    // 同一フレームでの VideoTime 代入と ForceSync() の二重シークによる AVPro デコーダ競合を防ぐため、
                    // _stageStartServerTime 基準の単一シークのみを高精度閾値(5ms)で実行し、AVProシーク時のデコード停止ラグ(約34ms)を先読み補正する
                    if (Mathf.Abs(YamaPlayer_controller.VideoTime - targetTime) >= _VIDEO_SEEK_THRESHOLD)
                    {
                        float compensatedTarget = targetTime > 0.001f
                            ? ClampStageVideoTime(targetTime + _AVPRO_SEEK_LAG_COMPENSATION)
                            : targetTime;
                        YamaPlayer_controller.VideoPlayerHandle.VideoTime = compensatedTarget;
                    }
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                if (Iwasync_core.isPlaying)
                {
                    float currentVideoTime = GetCurrentVideoTime();
                    // IwaSyncでは Iwasync_core.time に targetTime を代入すると _time に値が保持され、
                    // SyncTimePeriodic での経過時間計算 (Now - _clockTime) と二重加算されて約10秒のスキップが発生する。
                    // そのため、Iwasync_core.time の代入は行わず、ハードウェアプレイヤーを直接シークして _time = 0f / _clockTime = _stageStartServerTime を維持する。
                    if (Mathf.Abs(currentVideoTime - targetTime) >= _VIDEO_SEEK_THRESHOLD)
                    {
                        float compensatedTarget = targetTime > 0.001f
                            ? ClampStageVideoTime(targetTime + _AVPRO_SEEK_LAG_COMPENSATION)
                            : targetTime;
                        if (_iwaSyncBridge != null)
                        {
                            _iwaSyncBridge.SeekDirect(compensatedTarget);
                        }
                    }
                }
            }
#endif
        }

        private void PreSeekPausedPlayerForStageStart()
        {
            float preTarget = Mathf.Max(0f, GetOffsetSeconds());
            if (preTarget <= 0.001f) return;

#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer() && YamaPlayer_controller.VideoPlayerHandle != null && !YamaPlayer_controller.IsLive && IsVideoPlayerLoadedForStandby())
            {
                YamaPlayer_controller.VideoPlayerHandle.VideoTime = ClampStageVideoTime(preTarget);
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync() && Iwasync_core.isPlaying && _iwaSyncBridge != null)
            {
                _iwaSyncBridge.SeekDirect(ClampStageVideoTime(preTarget));
            }
#endif
        }

        private void SyncTimelineToTargetStageTime()
        {
            if (!_isStagePlaying || _playingObjectIndex < 0 || _playingObjectIndex >= _directions.Length) return;
            DirectionObject currentDir = _directions[_playingObjectIndex];
            if (currentDir == null || !currentDir.gameObject.activeSelf) return;

            currentDir.playableDirector.time = GetTargetStageVideoTime();
        }

        private void StopVideoOnPlayer()
        {
            _isInternalVideoStop = true;
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                if (!Networking.IsOwner(YamaPlayer_controller.gameObject))
                {
                    Networking.SetOwner(Networking.LocalPlayer, YamaPlayer_controller.gameObject);
                }
                YamaPlayer_controller.Stopped = true;
                if (!string.IsNullOrEmpty(YamaPlayer_controller.Track.GetUrl()))
                {
                    YamaPlayer_controller.OnVideoStop();
                }
                YamaPlayer_controller.RequestSerialization();
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                Iwasync_core.TakeOwnership();
                Iwasync_core.Stop();
                Iwasync_core.RequestSerialization();
            }
#endif
            _isInternalVideoStop = false;
        }

        private void StopLocalVideoPlayer()
        {
            _isInternalVideoStop = true;
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                // 非Ownerで既に新セッションの動画ロードが開始されている場合は Stop() / OnVideoStop() で新ロードを潰さない
                bool isNewYamaSessionLoading = !Networking.IsOwner(gameObject) && _isWaitingForReady &&
                    IsCurrentDirectionTrackLoaded() &&
                    (YamaPlayer_controller.IsLoading || YamaPlayer_controller.IsPlaying || (Time.time - YamaPlayer_controller.LastLoaded <= 2.0f));
                if (isNewYamaSessionLoading)
                {
                    YamaPlayer_controller.OnVideoPause();
                }
                else
                {
                    if (YamaPlayer_controller.VideoPlayerHandle != null)
                    {
                        YamaPlayer_controller.VideoPlayerHandle.Stop();
                        BaseVRCVideoPlayer basePlayer = YamaPlayer_controller.VideoPlayerHandle.GetComponent<BaseVRCVideoPlayer>();
                        if (basePlayer != null)
                        {
                            basePlayer.Stop();
                        }
                        if (YamaPlayer_controller.VideoPlayerHandle.FallbackHandle != null)
                        {
                            BaseVRCVideoPlayer fallbackBase = YamaPlayer_controller.VideoPlayerHandle.FallbackHandle.GetComponent<BaseVRCVideoPlayer>();
                            if (fallbackBase != null)
                            {
                                fallbackBase.Stop();
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(YamaPlayer_controller.Track.GetUrl()))
                    {
                        YamaPlayer_controller.OnVideoStop();
                    }
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                if (Iwasync_core.isOwner)
                {
                    Iwasync_core.Stop();
                }
                else
                {
                    // 非OwnerはIwasync_core.Stop()を呼んではいけない（ローカルの_urlがEmptyに破棄されてしまうため）
                    if (!Iwasync_core.paused)
                    {
                        Iwasync_core.Pause();
                    }
                    // VideoCore.OnDeserializationによって既に新セッションの動画ロードが始まっている場合はStopDirect()で新ロードを潰さない
                    bool isNewSessionLoading = _isWaitingForReady && IsCurrentDirectionTrackLoaded() && (Iwasync_core.isPrepared || Iwasync_core.isPlaying);
                    if (!isNewSessionLoading && _iwaSyncBridge != null)
                    {
                        _iwaSyncBridge.StopDirect();
                    }
                }
            }
#endif
            _isInternalVideoStop = false;
        }

        private float GetVideoPlayerVolume()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer()) return YamaPlayer_controller.Volume;
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync()) return Iwasync_core.volume;
#endif
            return 0f;
        }

        private void SetVideoPlayerVolume(float vol)
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                if (Mathf.Abs(YamaPlayer_controller.Volume - vol) > 0.0005f)
                {
                    YamaPlayer_controller.Volume = vol;
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                if (Mathf.Abs(Iwasync_core.volume - vol) > 0.0005f)
                {
                    Iwasync_core.volume = vol;
                }
            }
#endif
        }

        private void MuteVideoPlayerForLoading()
        {
            if (!_isMutedBySSS)
            {
                float currentVol = GetVideoPlayerVolume();
                if (currentVol > 0.0f)
                {
                    _volumeTemp = currentVol;
                }
                _isMutedBySSS = true;
            }
            SetVideoPlayerVolume(0.0f);
#if SSS_IWASYNC
            if (IsUsingIwaSync() && !Iwasync_core.muted)
            {
                Iwasync_core.muted = true;
            }
#endif
        }

        private void RestoreVideoPlayerVolume()
        {
            if (_isMutedBySSS)
            {
                _isMutedBySSS = false;
                if (_volumeTemp > 0.0f)
                {
                    SetVideoPlayerVolume(_volumeTemp);
                }
#if SSS_IWASYNC
                if (IsUsingIwaSync() && Iwasync_core.muted)
                {
                    Iwasync_core.muted = false;
                }
#endif
            }
        }

        // Danceモード相当のオフセット計算 (秒単位)
        // 演者が不在の場合: 全員 0秒 (遅延計測・オフセット補正を省略)
        // Fallback 時 (Forced Fallback 有効、1人インスタンス、または未計測): 演者 +AudienceDelays / 観客 0秒
        // Operational 時: 演者 +(BaseSystemDelay + NetworkDelay) / 観客 -NetworkDelay
        public void SetDelayEstimatorMode(int mode)
        {
            if (_isStagePlaying || _isWaitingForReady || _isLoadedStandby) return;
            int clamped = mode == 1 ? 1 : 0;
            if (_delayEstimatorMode == clamped) return;
            _delayEstimatorMode = clamped;
            UpdateNetworkDelay();
            ApplyOffset();
            if (_uiController != null)
            {
                _uiController.RefreshDelayStatusUI();
            }
        }

        private float GetOffsetSeconds()
        {
            if (!HasActivePerformer())
            {
                return 0f;
            }
            if (_useRttDelayEstimator)
            {
                if (IsCurrentlyUsingFallbackDelay() || !_hasMeasuredNetworkDelay)
                {
                    return _isPerformer ? (Mathf.Clamp(AudienceDelays, 0, 1000) / 1000f) : 0f;
                }
                if (_isPerformer)
                {
                    return ComputeClampedPerformerOffsetSecondsPure(BaseSystemDelay, _performerHumanOffsetMs, _networkDelay);
                }
                return -_networkDelay;
            }
            if (_delayEstimatorMode == 1)
            {
                if (IsCurrentlyUsingFallbackDelay() || !_shadowMethodAValid || !_shadowMethodAConfident)
                {
                    return _isPerformer ? (AudienceDelays / 1000f) : 0f;
                }
                return _isPerformer ? (BaseSystemDelay / 1000f) + _shadowMethodADelaySeconds : -_shadowMethodADelaySeconds;
            }
            if (IsCurrentlyUsingFallbackDelay() || !_hasMeasuredNetworkDelay)
            {
                return _isPerformer ? (AudienceDelays / 1000f) : 0f;
            }
            if (_isPerformer)
            {
                return (BaseSystemDelay / 1000f) + _networkDelay;
            }
            return -_networkDelay;
        }

        private float GetShadowMethodAOffsetSeconds()
        {
            if (!HasActivePerformer()) return 0f;
            if (IsCurrentlyUsingFallbackDelay() || !_shadowMethodAValid || !_shadowMethodAConfident)
            {
                return _isPerformer ? (AudienceDelays / 1000f) : 0f;
            }
            return _isPerformer ? (BaseSystemDelay / 1000f) + _shadowMethodADelaySeconds : -_shadowMethodADelaySeconds;
        }

        // ミリ秒単位のオフセット計算
        private int GetOffsetTime()
        {
            return Mathf.RoundToInt(GetOffsetSeconds() * 1000f);
        }

        private void ApplyOffset()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer())
            {
                float targetDelay = GetOffsetSeconds();
                if (_enableAudienceStaggeredStart && HasActivePerformer())
                {
                    if (_isPerformer)
                    {
                        targetDelay = 0f;
                    }
                    else if (_isStagePlaying && _stageStartServerTime != 0)
                    {
                        int repMs = StageRepPerformerOffsetMs;
                        int audMs = Mathf.RoundToInt(targetDelay * 1000f);
                        targetDelay = -Mathf.Max(0f, (repMs - audMs) / 1000f);
                    }
                    else
                    {
                        targetDelay = 0f;
                    }
                }
                if (Mathf.Abs(YamaPlayer_controller.LocalDelay - targetDelay) > 0.0005f)
                {
                    YamaPlayer_controller.LocalDelay = targetDelay;
                }
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync())
            {
                int targetOffset = GetOffsetTime();
                if (_enableAudienceStaggeredStart && HasActivePerformer())
                {
                    if (_isPerformer)
                    {
                        targetOffset = 0;
                    }
                    else if (_isStagePlaying && _stageStartServerTime != 0)
                    {
                        targetOffset = -Mathf.Max(0, StageRepPerformerOffsetMs - targetOffset);
                    }
                    else
                    {
                        targetOffset = 0;
                    }
                }
                if (Iwasync_core.offsetTime != targetOffset)
                {
                    Iwasync_core.offsetTime = targetOffset;
                }
            }
#endif
        }

        private float GetCurrentVideoTime()
        {
#if SSS_YAMAPLAYER
            if (IsUsingYamaPlayer() && YamaPlayer_controller.IsPlaying)
            {
                return YamaPlayer_controller.VideoTime;
            }
#endif
#if SSS_IWASYNC
            if (IsUsingIwaSync() && Iwasync_core.isPlaying)
            {
                return Iwasync_core.time;
            }
#endif
            return 0f;
        }

        #endregion
    }
}