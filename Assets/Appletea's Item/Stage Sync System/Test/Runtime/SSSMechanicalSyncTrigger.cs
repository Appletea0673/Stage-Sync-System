using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Exp-1 機械的トリガー測定用の演者ローカル自動動作コンポーネント。
    /// 指定された演出データ（DirectionObject または URL キーワード）が再生中のときのみ、
    /// 演者本人のアバターを動画時刻の 1.0 秒境界に同期して機械的に動かす。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SSSMechanicalSyncTrigger : UdonSharpBehaviour
    {
        [SerializeField] private SSSCore _sssCore;
        [SerializeField] private DirectionObject _targetDirection;
        [SerializeField] private bool _allowUrlKeywordFallback = true;
        [SerializeField] private string _targetUrlKeyword = "sss_sync_test";
        [Tooltip("0 = TargetTime (ServerTime+Offset, SeekErr=0 for Exp-1), 1 = VideoTime (GetTime, E2E for Exp-4)")]
        [SerializeField] private int _timeSourceMode = 0;
        [Tooltip("0 = HorizontalStep (TeleportTo), 1 = JumpImpulse (SetVelocity)")]
        [SerializeField] private int _triggerMode = 0;
        [SerializeField] private float _intervalSeconds = 1.0f;
        [SerializeField] private float _stepHalfDistanceMeters = 0.5f;
        [SerializeField] private bool _teleportLerpOnRemote = true;
        [SerializeField] private float _jumpImpulseVelocity = 3.2f;
        [SerializeField] private bool _enableTrigger = true;

        private bool _wasSessionActive = false;
        private int _lastFiredBucket = -1;
        private bool _stepSignPositive = true;
        private Vector3 _anchorPosition = Vector3.zero;
        private Quaternion _anchorRotation = Quaternion.identity;

        public int TimeSourceMode => _timeSourceMode;

        public void SetTimeSourceMode(int mode)
        {
            if (_wasSessionActive) return;
            _timeSourceMode = mode == 1 ? 1 : 0;
        }

        public bool IsCalibrationDirectionPlaying()
        {
            return IsTargetDirectionActive();
        }

        public bool ShouldFireForVideoTimePure(float videoTime, float intervalSeconds, int lastFiredBucket)
        {
            if (videoTime < 0f || intervalSeconds <= 0.05f) return false;
            int bucket = Mathf.FloorToInt(videoTime / intervalSeconds);
            return bucket > lastFiredBucket;
        }

        public bool MatchesTargetUrlPure(string effectiveUrl, string keyword)
        {
            if (string.IsNullOrEmpty(effectiveUrl) || string.IsNullOrEmpty(keyword)) return false;
            return effectiveUrl.ToLower().Contains(keyword.ToLower());
        }

        private bool IsTargetDirectionActive()
        {
            if (_sssCore == null) return false;
            int idx = _sssCore.PlayingObjectIndex;
            DirectionObject[] dirs = _sssCore.Directions;
            if (dirs == null || idx < 0 || idx >= dirs.Length) return false;

            if (_targetDirection != null && dirs[idx] == _targetDirection)
            {
                return true;
            }

            if (_allowUrlKeywordFallback && !string.IsNullOrEmpty(_targetUrlKeyword))
            {
                VRCUrl effectiveUrl = _sssCore.GetEffectiveVideoUrl(idx);
                if (effectiveUrl != null && MatchesTargetUrlPure(effectiveUrl.Get(), _targetUrlKeyword))
                {
                    return true;
                }
            }

            return false;
        }

        void Update()
        {
            if (!_enableTrigger || _sssCore == null) return;

            bool active = _sssCore.IsPerformer
                && _sssCore.IsStagePlaying
                && !_sssCore.IsWaitingForReady
                && !_sssCore.IsLoadedStandby
                && IsTargetDirectionActive();

            if (!active)
            {
                if (_wasSessionActive)
                {
                    _wasSessionActive = false;
                    _lastFiredBucket = -1;
                }
                return;
            }

            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (!Utilities.IsValid(localPlayer)) return;

            if (!_wasSessionActive)
            {
                _wasSessionActive = true;
                _lastFiredBucket = -1;
                _stepSignPositive = true;
                _anchorPosition = localPlayer.GetPosition();
                _anchorRotation = localPlayer.GetRotation();
            }

            float refTime = (_timeSourceMode == 0) ? _sssCore.DebugTargetStageVideoTime : _sssCore.DebugCurrentVideoTime;
            if (_intervalSeconds <= 0.05f) return;

            int bucket = Mathf.FloorToInt(refTime / _intervalSeconds);
            // ループ再生やシークバック時はバケットをリセット
            if (bucket < _lastFiredBucket)
            {
                _lastFiredBucket = bucket - 1;
            }

            if (!ShouldFireForVideoTimePure(refTime, _intervalSeconds, _lastFiredBucket))
            {
                return;
            }

            _lastFiredBucket = bucket;

            if (_triggerMode == 0)
            {
                float offset = _stepSignPositive ? _stepHalfDistanceMeters : -_stepHalfDistanceMeters;
                _stepSignPositive = !_stepSignPositive;
                Vector3 right = _anchorRotation * Vector3.right;
                Vector3 targetPos = _anchorPosition + (right * offset);
                localPlayer.TeleportTo(targetPos, _anchorRotation, VRC_SceneDescriptor.SpawnOrientation.Default, _teleportLerpOnRemote);
            }
            else
            {
                Vector3 vel = localPlayer.GetVelocity();
                vel.y = _jumpImpulseVelocity;
                localPlayer.SetVelocity(vel);
            }
        }
    }
}
