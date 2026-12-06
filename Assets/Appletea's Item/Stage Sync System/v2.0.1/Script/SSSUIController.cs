using System;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.SDK3.UdonNetworkCalling;
using VRC.Udon.Common.Interfaces;
using UdonSharp;

namespace AppleteaSystems.StageSyncSystem
{
    public enum DirectionSortMode
    {
        Hierarchy = 0,
        ByNameAsc = 1,
        Manual = 2,
        ByNameDesc = 3,
        ByGameObjectNameAsc = 4,
        ByGameObjectNameDesc = 5
    }

    [DisallowMultipleComponent]
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class SSSUIController : UdonSharpBehaviour
    {
        [Header("Core Reference")]
        [SerializeField]
        [Tooltip("連携先のSSSCore")]
        SSSCore _sssCore;

        [SerializeField, HideInInspector]
        SSSPerformerUIController _performerUIController;

        [Header("Playlist Switches")]
        [SerializeField]
        [Tooltip("演出再生用UIボタン配列 (Editor拡張により自動設定)")]
        Button[] _directionSWs;

        [Header("Status UI - Loaded Player Count")]
        [SerializeField]
        [Tooltip("[読み込めた人数]/[全体の人数] を表示するText")]
        Text _loadedPlayerCountText;

        [SerializeField]
        [Tooltip("未読み込み時（初期待機状態）の表示テキスト")]
        string _initialLoadedCountText = "0/0";

        [SerializeField]
        [Tooltip("全員読み込めた場合の文字色 (カラーコード指定)")]
        string _loadedAllColorCode = "#4D4D4D";

        [SerializeField]
        [Tooltip("一部読み込めていない場合の文字色 (カラーコード指定)")]
        string _loadedPartialColorCode = "#E67E22";

        [SerializeField]
        [Tooltip("設定した閾値を下回っている場合の文字色 (カラーコード指定)")]
        string _loadedBelowThresholdColorCode = "#E74C3C";

        [Header("Status UI - Performer Status")]
        [SerializeField]
        [Tooltip("演者の読み込み状態を表示するText")]
        Text _performerStatusText;

        [SerializeField]
        [Tooltip("演者が読み込めた場合に有効化するオブジェクト（青ランプ等）")]
        GameObject _performerLoadedObject;

        [SerializeField]
        [Tooltip("演者が読み込み失敗した場合に有効化するオブジェクト（警告ランプ等）")]
        GameObject _performerErrorObject;

        [SerializeField]
        string _performerStandbyText = "Standby";

        [SerializeField]
        string _performerNoPerformerText = "No Performer";

        [SerializeField]
        string _performerLoadingText = "Loading...";

        [SerializeField]
        string _performerLoadedText = "Loaded";

        [SerializeField]
        string _performerErrorText = "Error";

        [Header("Status UI - Delay Calculation Status")]
        [SerializeField]
        [Tooltip("遅延計算のステータスを表示するText")]
        Text _delayStatusText;

        [SerializeField]
        string _delayOperationalText = "Operational";

        [SerializeField]
        string _delayFallbackText = "Fallback";

        [Header("Direction Sort UI")]
        [SerializeField]
        [Tooltip("Hierarchy順ソートのラジオボタンToggle")]
        Toggle _sortHierarchyToggle;

        [SerializeField]
        [Tooltip("演出名（昇順）ソートのラジオボタンToggle")]
        Toggle _sortByNameToggle;

        [SerializeField]
        [Tooltip("手動（Manual）ソートのラジオボタンToggle")]
        Toggle _sortManualToggle;

        [SerializeField]
        [Tooltip("演出名（降順）ソートのラジオボタンToggle（任意）")]
        Toggle _sortByNameDescToggle;

        [SerializeField]
        [Tooltip("GameObject名（昇順）ソートのラジオボタンToggle（任意）")]
        Toggle _sortByGameObjectNameAscToggle;

        [SerializeField]
        [Tooltip("GameObject名（降順）ソートのラジオボタンToggle（任意）")]
        Toggle _sortByGameObjectNameDescToggle;

        [SerializeField]
        [Tooltip("ランタイム手動並び替え（D&D・▲/▼）ドロワーコントローラ")]
        SSSRuntimeManualSorter _runtimeManualSorter;

        [Header("Error Detection (Force Launch) UI")]
        [SerializeField]
        [Tooltip("全員読み込めていない（閾値未達）場合の上演停止を無効化するToggle")]
        Toggle _ignoreThresholdToggle;

        [SerializeField]
        [Tooltip("演者が読み込めていない場合の上演停止を無効化するToggle")]
        Toggle _ignorePerformerErrorToggle;

        [SerializeField]
        [Tooltip("Force Launchの有効期間設定フォームのGameObject")]
        GameObject _forceLaunchDurationForm;

        [SerializeField]
        [Tooltip("「次の1回だけ有効」のラジオボタンToggle")]
        Toggle _durationOnceToggle;

        [SerializeField]
        [Tooltip("「常時無効化」のラジオボタンToggle")]
        Toggle _durationAlwaysToggle;

        [Header("Delay Calculation Settings UI")]
        [SerializeField]
        [Tooltip("デフォルトの遅延計算を使用するラジオボタンToggle")]
        Toggle _delayDefaultToggle;

        [SerializeField]
        [Tooltip("Fallbackの定数を使用するラジオボタンToggle")]
        Toggle _delayFallbackToggle;

        [Header("Playback Controls UI (Main UI)")]
        [SerializeField]
        [Tooltip("メインUI下部の再生状態テキスト")]
        Text _playbackStateText;

        [SerializeField]
        [Tooltip("メインUI下部の再生/ForcePlayボタン")]
        Button _playButton;

        [SerializeField]
        [Tooltip("メインUI下部の再生ボタンラベル")]
        Text _playButtonText;

        [SerializeField]
        [Tooltip("メインUI下部の停止ボタン")]
        Button _stopButton;

        [SerializeField]
        [Tooltip("メインUI下部の停止ボタンラベル")]
        Text _stopButtonText;

        [Header("Beacon Assignment UI (Settings > Delay Calculation)")]
        [SerializeField]
        Button[] _beaconSlotButtons;

        [Header("Video Fallback & Runtime URL Override UI (Optional)")]
        [SerializeField]
        Toggle _autoUnityFallbackToggle;

        [SerializeField]
        Toggle _forceUnityVideoPlayerToggle;

        [SerializeField]
        Button _urlOverrideToggleButton;

        [SerializeField]
        GameObject _urlOverridePanel;

        [SerializeField]
        Button _urlOverridePrevButton;

        [SerializeField]
        Button _urlOverrideNextButton;

        [SerializeField]
        Text _urlOverrideTargetText;

        [SerializeField]
        VRCUrlInputField _urlOverrideInputField;

        [SerializeField]
        Button _urlOverrideResetButton;

        [SerializeField]
        Button _urlOverrideCloseButton;

        [SerializeField]
        Text _urlOverrideStatusBadgeText;

        [SerializeField]
        Text[] _beaconSlotValueTexts;

        [SerializeField]
        Image[] _beaconSlotBgImages;

        [SerializeField]
        Button[] _beaconClearButtons;

        [SerializeField]
        Text _beaconPickerHeaderText;

        [SerializeField]
        Text _beaconPageText;

        [SerializeField]
        Button _beaconAssignSelfButton;

        [SerializeField]
        Button _beaconResetAllButton;

        [SerializeField]
        Button _beaconRefreshButton;

        [SerializeField]
        Button _beaconPrevPageButton;

        [SerializeField]
        Button _beaconNextPageButton;

        [SerializeField]
        Button[] _beaconPlayerButtons;

        [SerializeField]
        Text[] _beaconPlayerButtonTexts;

        // Status constants
        public const int LOAD_COLOR_DEFAULT = 0;
        public const int LOAD_COLOR_WARNING = 1;
        public const int LOAD_COLOR_ERROR = 2;

        public const int PERFORMER_STATUS_STANDBY = 0;
        public const int PERFORMER_STATUS_NONE = 1;
        public const int PERFORMER_STATUS_LOADING = 2;
        public const int PERFORMER_STATUS_LOADED = 3;
        public const int PERFORMER_STATUS_ERROR = 4;

        // Synced UI & Settings State
        [UdonSynced]
        int _syncedReadyCount = 0;

        [UdonSynced]
        int _syncedTotalCount = 0;

        [UdonSynced]
        int _syncedLoadColorState = LOAD_COLOR_DEFAULT;

        [UdonSynced]
        int _syncedPerformerStatus = PERFORMER_STATUS_STANDBY;

        [UdonSynced]
        int _syncedSortMode = (int)DirectionSortMode.Hierarchy;

        [UdonSynced]
        string _syncedManualOrderPacked = "";

        [UdonSynced]
        bool _syncedIgnoreThreshold = false;

        [UdonSynced]
        bool _syncedIgnorePerformerError = false;

        [UdonSynced]
        bool _syncedForceLaunchAlways = false;

        [UdonSynced]
        bool _syncedForceFallbackDelay = false;

        [UdonSynced]
        bool _syncedIsFallbackDelay = false;

        [UdonSynced]
        int _syncedBeaconId0 = -1;

        [UdonSynced]
        int _syncedBeaconId1 = -1;

        [UdonSynced]
        int _syncedBeaconId2 = -1;

        [UdonSynced]
        bool _syncedAutoUnityFallback = true;

        [UdonSynced]
        bool _syncedForceUnityVideoPlayer = false;

        // Local state
        bool _isUpdatingUI = false;
        bool _initialized = false;
        bool _canOperateUI = true;
        bool _isSettingsLocked = false;
        int _lockedSortMode = (int)DirectionSortMode.Hierarchy;
        string _lockedManualOrderPacked = "";
        bool _lockedIgnoreThreshold = false;
        bool _lockedIgnorePerformerError = false;
        bool _lockedForceLaunchAlways = false;
        bool _lockedForceFallbackDelay = false;
        bool _lockedAutoUnityFallback = true;
        bool _lockedForceUnityVideoPlayer = false;
        int _lockedBeaconId0 = -1;
        int _lockedBeaconId1 = -1;
        int _lockedBeaconId2 = -1;
        int _urlOverrideTargetIndex = 0;
        bool _pendingManualDrawerOpen = false;
        bool _hasPendingManualDrawerUpdate = false;
        int _selectedBeaconSlot = 0;
        int _beaconPlayerPage = 0;
        int[] _cachedPlayerIds = new int[0];
        string[] _cachedPlayerNames = new string[0];
        Color _fallbackDefaultTextColor = new Color(0.3019608f, 0.3019608f, 0.3019608f, 1f);
        Color _colorAccentPurple = new Color(0.31764707f, 0.1882353f, 0.81960785f, 1f);
        Color _colorReadyGreen = new Color(0.180f, 0.620f, 0.357f, 1f);
        Color _colorPartialOrange = new Color(0.9019608f, 0.49411765f, 0.13333334f, 1f);
        Color _colorErrorRed = new Color(0.90588236f, 0.29803923f, 0.23529412f, 1f);
        Color _colorDisabledGray = new Color(0.302f, 0.302f, 0.302f, 0.65f);
        int[] _currentSortedIndices;
        int[] _manualOrderIndices;
        int[] _manualOrderBuffer;

        #region Accessors

        public SSSCore SSSCore
        {
            get => _sssCore;
            set => _sssCore = value;
        }

        public SSSPerformerUIController PerformerUIController
        {
            get => _performerUIController;
            set => _performerUIController = value;
        }

        public SSSRuntimeManualSorter RuntimeManualSorter
        {
            get => _runtimeManualSorter;
            set => _runtimeManualSorter = value;
        }

        public Button[] DirectionSWs
        {
            get => _directionSWs;
            set => _directionSWs = value;
        }

        public int SyncedReadyCount => _syncedReadyCount;
        public int SyncedTotalCount => _syncedTotalCount;
        public int SyncedPerformerStatus => _syncedPerformerStatus;
        public bool HasPerformerInStatus => _syncedPerformerStatus != PERFORMER_STATUS_NONE;
        public bool IsPerformerReadyInStatus => _syncedPerformerStatus == PERFORMER_STATUS_LOADED;
        public bool IsPerformerErrorInStatus => _syncedPerformerStatus == PERFORMER_STATUS_ERROR;
        public Color StatusBelowThresholdColor => ParseHexColor(_loadedBelowThresholdColorCode, _colorErrorRed);
        public Color StatusPartialColor => ParseHexColor(_loadedPartialColorCode, _colorPartialOrange);
        public Color StatusReadyColor => _colorReadyGreen;
        public bool IgnoreThresholdError => _syncedIgnoreThreshold;
        public bool IgnorePerformerError => _syncedIgnorePerformerError;
        public bool ForceLaunchAlways => _syncedForceLaunchAlways;
        public bool UseFallbackDelay => _syncedForceFallbackDelay;
        public DirectionSortMode CurrentSortMode => (DirectionSortMode)_syncedSortMode;
        public bool IsManualSortMode => _syncedSortMode == (int)DirectionSortMode.Manual;
        public bool IsSettingsLocked => _isSettingsLocked || (_sssCore != null && _sssCore.IsLoadingOrPlaying);

        #endregion

        void Start()
        {
            InitializeIfNeeded();
            ApplyAllToUIAndCore();
            SendCustomEventDelayedFrames(nameof(OnDelayCalculationTabOpenedDelayed), 1);
        }

        private void InitializeIfNeeded()
        {
            if (_initialized) return;
            _initialized = true;

            if (_sssCore == null && transform.parent != null)
            {
                _sssCore = transform.parent.GetComponentInChildren<SSSCore>(true);
            }

            if (_sssCore != null && _sssCore.UIController == null)
            {
                _sssCore.UIController = this;
            }

            if (_performerUIController == null && transform.parent != null)
            {
                _performerUIController = transform.parent.GetComponentInChildren<SSSPerformerUIController>(true);
            }
            if (_performerUIController != null && _performerUIController.MainUIController == null)
            {
                _performerUIController.MainUIController = this;
            }

            if (_runtimeManualSorter == null)
            {
                _runtimeManualSorter = GetComponentInChildren<SSSRuntimeManualSorter>(true);
                if (_runtimeManualSorter == null && transform.parent != null)
                {
                    _runtimeManualSorter = transform.parent.GetComponentInChildren<SSSRuntimeManualSorter>(true);
                }
            }

            if (_loadedPlayerCountText != null)
            {
                _fallbackDefaultTextColor = _loadedPlayerCountText.color;
            }

            // 有効期間フォーム自体は常に表示状態（SetActive(true)）を維持し、Toggle.interactableのみで操作制限を行う
            if (_forceLaunchDurationForm != null && !_forceLaunchDurationForm.activeSelf)
            {
                _forceLaunchDurationForm.SetActive(true);
            }

            if (_urlOverridePanel != null && _urlOverridePanel.activeSelf)
            {
                _urlOverridePanel.SetActive(false);
            }

            // Force Launch用の2つのToggleは独立したON/OFFスイッチとして動作させるためToggleGroupから切り離す
            if (_ignoreThresholdToggle != null && _ignoreThresholdToggle.group != null)
            {
                _ignoreThresholdToggle.group = null;
            }
            if (_ignorePerformerErrorToggle != null && _ignorePerformerErrorToggle.group != null)
            {
                _ignorePerformerErrorToggle.group = null;
            }
            if (_autoUnityFallbackToggle != null && _autoUnityFallbackToggle.group != null)
            {
                _autoUnityFallbackToggle.group = null;
            }
            if (_forceUnityVideoPlayerToggle != null && _forceUnityVideoPlayerToggle.group != null)
            {
                _forceUnityVideoPlayerToggle.group = null;
            }

            // ラジオボタン群のToggleGroupは全解除不可（allowSwitchOff = false）を保証
            if (_durationOnceToggle != null && _durationOnceToggle.group != null)
            {
                _durationOnceToggle.group.allowSwitchOff = false;
            }
            if (_sortHierarchyToggle != null && _sortHierarchyToggle.group != null)
            {
                _sortHierarchyToggle.group.allowSwitchOff = false;
            }
            if (_delayDefaultToggle != null && _delayDefaultToggle.group != null)
            {
                _delayDefaultToggle.group.allowSwitchOff = false;
            }

            InitializeSortArrays();
        }

        private void InitializeSortArrays()
        {
            int count = GetDirectionCount();
            if (count <= 0)
            {
                _currentSortedIndices = new int[0];
                _manualOrderIndices = new int[0];
                _manualOrderBuffer = new int[0];
                return;
            }

            if (_manualOrderBuffer == null || _manualOrderBuffer.Length != count)
            {
                _manualOrderBuffer = new int[count];
            }

            if (_manualOrderIndices == null || _manualOrderIndices.Length != count)
            {
                _manualOrderIndices = new int[count];
                for (int i = 0; i < count; i++)
                {
                    _manualOrderIndices[i] = i;
                }
                if (!string.IsNullOrEmpty(_syncedManualOrderPacked) && TryUnpackOrderString(_syncedManualOrderPacked, _manualOrderBuffer))
                {
                    for (int i = 0; i < count; i++)
                    {
                        _manualOrderIndices[i] = _manualOrderBuffer[i];
                    }
                }
                else
                {
                    _syncedManualOrderPacked = PackOrderToString(_manualOrderIndices);
                }
            }

            if (_currentSortedIndices == null || _currentSortedIndices.Length != count)
            {
                _currentSortedIndices = new int[count];
                for (int i = 0; i < count; i++)
                {
                    _currentSortedIndices[i] = i;
                }
            }
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (Utilities.IsValid(player) && !player.isLocal && Networking.IsOwner(gameObject))
            {
                RequestSerialization();
            }
            RefreshBeaconAssignmentUI();
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            RefreshBeaconAssignmentUI();
        }

        public override void OnDeserialization()
        {
            InitializeIfNeeded();

            // 演出の読み込み中・上演中は設定項目の変更をロックし、同時に入った設定変更操作を無効化して読み込みルーチンを優先する
            if (IsSettingsLocked)
            {
                _syncedSortMode = _lockedSortMode;
                _syncedManualOrderPacked = _lockedManualOrderPacked;
                _syncedIgnoreThreshold = _lockedIgnoreThreshold;
                _syncedIgnorePerformerError = _lockedIgnorePerformerError;
                _syncedForceLaunchAlways = _lockedForceLaunchAlways;
                _syncedForceFallbackDelay = _lockedForceFallbackDelay;
                _syncedAutoUnityFallback = _lockedAutoUnityFallback;
                _syncedForceUnityVideoPlayer = _lockedForceUnityVideoPlayer;
                _syncedBeaconId0 = _lockedBeaconId0;
                _syncedBeaconId1 = _lockedBeaconId1;
                _syncedBeaconId2 = _lockedBeaconId2;
            }

            if (!string.IsNullOrEmpty(_syncedManualOrderPacked) && TryUnpackOrderString(_syncedManualOrderPacked, _manualOrderBuffer))
            {
                for (int i = 0; i < _manualOrderIndices.Length; i++)
                {
                    _manualOrderIndices[i] = _manualOrderBuffer[i];
                }
            }

            ApplyAllToUIAndCore();
        }

        public void SetOperatorInteractable(bool canOperate)
        {
            _canOperateUI = canOperate;
            RefreshSettingsInteractableState();
            RefreshPlaybackControlsUI();
        }

        public void SetSettingsLocked(bool locked)
        {
            InitializeIfNeeded();
            if (locked && !_isSettingsLocked)
            {
                _lockedSortMode = _syncedSortMode;
                _lockedManualOrderPacked = _syncedManualOrderPacked;
                _lockedIgnoreThreshold = _syncedIgnoreThreshold;
                _lockedIgnorePerformerError = _syncedIgnorePerformerError;
                _lockedForceLaunchAlways = _syncedForceLaunchAlways;
                _lockedForceFallbackDelay = _syncedForceFallbackDelay;
                _lockedAutoUnityFallback = _syncedAutoUnityFallback;
                _lockedForceUnityVideoPlayer = _syncedForceUnityVideoPlayer;
                _lockedBeaconId0 = _syncedBeaconId0;
                _lockedBeaconId1 = _syncedBeaconId1;
                _lockedBeaconId2 = _syncedBeaconId2;
            }
            _isSettingsLocked = locked;
            RefreshSettingsInteractableState();
            RefreshPlaybackControlsUI();
        }

        public void RefreshSettingsInteractableState()
        {
            bool canEditSettings = _canOperateUI && !IsSettingsLocked;

            if (_sortHierarchyToggle != null) _sortHierarchyToggle.interactable = canEditSettings;
            if (_sortByNameToggle != null) _sortByNameToggle.interactable = canEditSettings;
            if (_sortManualToggle != null) _sortManualToggle.interactable = canEditSettings;
            if (_sortByNameDescToggle != null) _sortByNameDescToggle.interactable = canEditSettings;
            if (_sortByGameObjectNameAscToggle != null) _sortByGameObjectNameAscToggle.interactable = canEditSettings;
            if (_sortByGameObjectNameDescToggle != null) _sortByGameObjectNameDescToggle.interactable = canEditSettings;

            if (_runtimeManualSorter != null)
            {
                _runtimeManualSorter.SetInteractable(canEditSettings);
            }

            if (_ignoreThresholdToggle != null) _ignoreThresholdToggle.interactable = canEditSettings;
            if (_ignorePerformerErrorToggle != null) _ignorePerformerErrorToggle.interactable = canEditSettings;

            bool isDurationEnabled = canEditSettings && (_syncedIgnoreThreshold || _syncedIgnorePerformerError);
            if (_durationOnceToggle != null) _durationOnceToggle.interactable = isDurationEnabled;
            if (_durationAlwaysToggle != null) _durationAlwaysToggle.interactable = isDurationEnabled;

            if (_delayDefaultToggle != null) _delayDefaultToggle.interactable = canEditSettings;
            if (_delayFallbackToggle != null) _delayFallbackToggle.interactable = canEditSettings;

            if (_autoUnityFallbackToggle != null) _autoUnityFallbackToggle.interactable = canEditSettings;
            if (_forceUnityVideoPlayerToggle != null) _forceUnityVideoPlayerToggle.interactable = canEditSettings;

            RefreshBeaconAssignmentUI();
            RefreshUrlOverrideUI();

            if (_performerUIController != null)
            {
                _performerUIController.SyncForceLaunchFromMainUI(_syncedIgnoreThreshold, _syncedIgnorePerformerError, IsSettingsLocked);
            }
        }

        #region Playlist Switch Handling (Migrated from DirectionController)

        public void OnButtonClicked()
        {
            InitializeIfNeeded();
            int sender = FindSender();
            if (sender < 0 || _sssCore == null) return;

            _urlOverrideTargetIndex = sender;
            RefreshUrlOverrideUI();
            _sssCore.StartHandling(sender);
        }

        private int FindSender()
        {
            if (_directionSWs != null)
            {
                for (int i = 0; i < _directionSWs.Length; i++)
                {
                    if (_directionSWs[i] != null && !_directionSWs[i].enabled)
                    {
                        return i;
                    }
                }
            }
            return -1;
        }

        #endregion

        #region Status Updates from SSSCore

        public void ResetStatusToStandby(bool hasActivePerformer)
        {
            InitializeIfNeeded();
            TakeOwnership();

            _syncedReadyCount = 0;
            _syncedTotalCount = 0;
            _syncedLoadColorState = LOAD_COLOR_DEFAULT;
            _syncedPerformerStatus = hasActivePerformer ? PERFORMER_STATUS_STANDBY : PERFORMER_STATUS_NONE;
            _syncedIsFallbackDelay = _syncedForceFallbackDelay || (_sssCore != null && _sssCore.IsCurrentlyUsingFallbackDelay());

            RefreshStatusUI();
            RequestSerialization();
        }

        public void UpdateStandbyPerformerStatus(bool hasActivePerformer)
        {
            InitializeIfNeeded();
            if (_syncedTotalCount > 0 && (_syncedPerformerStatus == PERFORMER_STATUS_LOADING || _syncedPerformerStatus == PERFORMER_STATUS_LOADED || _syncedPerformerStatus == PERFORMER_STATUS_ERROR))
            {
                RefreshDelayStatusUI();
                return;
            }

            _syncedPerformerStatus = hasActivePerformer ? PERFORMER_STATUS_STANDBY : PERFORMER_STATUS_NONE;
            _syncedIsFallbackDelay = _syncedForceFallbackDelay || (_sssCore != null && _sssCore.IsCurrentlyUsingFallbackDelay());
            RefreshStatusUI();
        }

        public void UpdateLoadProgress(
            int readyCount,
            int totalExpected,
            int failedCount,
            float errorAbortThresholdPercent,
            bool hasPerformer,
            bool allPerformersReady,
            bool anyPerformerFailed)
        {
            InitializeIfNeeded();
            TakeOwnership();

            _syncedReadyCount = readyCount;
            _syncedTotalCount = totalExpected;

            // 人数・エラー率に応じたテキスト色判定
            if (totalExpected <= 0 || readyCount >= totalExpected)
            {
                _syncedLoadColorState = LOAD_COLOR_DEFAULT;
            }
            else
            {
                float failureRate = (float)failedCount / totalExpected;
                float thresholdRatio = Mathf.Clamp01(errorAbortThresholdPercent / 100f);
                if (failedCount > 0 && failureRate >= thresholdRatio)
                {
                    _syncedLoadColorState = LOAD_COLOR_ERROR;
                }
                else
                {
                    _syncedLoadColorState = LOAD_COLOR_WARNING;
                }
            }

            // Performer Status 判定
            if (!hasPerformer)
            {
                _syncedPerformerStatus = PERFORMER_STATUS_NONE;
            }
            else if (anyPerformerFailed)
            {
                _syncedPerformerStatus = PERFORMER_STATUS_ERROR;
            }
            else if (allPerformersReady)
            {
                _syncedPerformerStatus = PERFORMER_STATUS_LOADED;
            }
            else
            {
                _syncedPerformerStatus = PERFORMER_STATUS_LOADING;
            }

            _syncedIsFallbackDelay = _syncedForceFallbackDelay || (_sssCore != null && _sssCore.IsCurrentlyUsingFallbackDelay());

            RefreshStatusUI();
            RequestSerialization();
        }

        public string GetLoadedCountDisplayText()
        {
            if (_syncedTotalCount <= 0) return _initialLoadedCountText;
            return $"{_syncedReadyCount}/{_syncedTotalCount}";
        }

        public Color GetLoadedCountDisplayColor()
        {
            Color defaultColor = ParseHexColor(_loadedAllColorCode, _fallbackDefaultTextColor);
            if (_syncedLoadColorState == LOAD_COLOR_ERROR)
            {
                return ParseHexColor(_loadedBelowThresholdColorCode, new Color(0.905f, 0.298f, 0.235f, 1f));
            }
            if (_syncedLoadColorState == LOAD_COLOR_WARNING)
            {
                return ParseHexColor(_loadedPartialColorCode, new Color(0.901f, 0.494f, 0.133f, 1f));
            }
            return defaultColor;
        }

        public string GetPerformerStatusDisplayText()
        {
            switch (_syncedPerformerStatus)
            {
                case PERFORMER_STATUS_NONE:
                    return _performerNoPerformerText;
                case PERFORMER_STATUS_LOADING:
                    return _performerLoadingText;
                case PERFORMER_STATUS_LOADED:
                    return _performerLoadedText;
                case PERFORMER_STATUS_ERROR:
                    return _performerErrorText;
                default:
                    return _performerStandbyText;
            }
        }

        public bool GetShowPerformerReadyLamp()
        {
            return _syncedPerformerStatus == PERFORMER_STATUS_LOADED;
        }

        public bool GetShowPerformerErrorLamp()
        {
            return _syncedPerformerStatus == PERFORMER_STATUS_ERROR;
        }

        public string GetDelayStatusDisplayText()
        {
            bool isFallback = _syncedForceFallbackDelay || _syncedIsFallbackDelay;
            if (_sssCore != null)
            {
                isFallback = _syncedForceFallbackDelay || _sssCore.IsCurrentlyUsingFallbackDelay();
                _syncedIsFallbackDelay = isFallback;
            }
            return isFallback ? _delayFallbackText : _delayOperationalText;
        }

        public void RefreshStatusUI()
        {
            InitializeIfNeeded();

            // 1. [読み込めた人数]/[全体の人数] と文字色
            if (_loadedPlayerCountText != null)
            {
                _loadedPlayerCountText.text = GetLoadedCountDisplayText();
                _loadedPlayerCountText.color = GetLoadedCountDisplayColor();
            }

            // 2. Performer Status テキスト＆ランプオブジェクトのトグル
            if (_performerStatusText != null)
            {
                _performerStatusText.text = GetPerformerStatusDisplayText();
            }

            bool showBlueLamp = GetShowPerformerReadyLamp();
            bool showErrorLamp = GetShowPerformerErrorLamp();

            if (_performerLoadedObject != null && _performerLoadedObject.activeSelf != showBlueLamp)
            {
                _performerLoadedObject.SetActive(showBlueLamp);
            }
            if (_performerErrorObject != null && _performerErrorObject.activeSelf != showErrorLamp)
            {
                _performerErrorObject.SetActive(showErrorLamp);
            }

            // 3. 遅延計算ステータス (Operational / Fallback)
            RefreshDelayStatusUI();

            // 4. 演者端末UIへもステータス・ロード進捗を同期反映
            if (_performerUIController != null)
            {
                _performerUIController.OnLoadProgressUpdated(_syncedReadyCount, _syncedTotalCount);
                _performerUIController.RefreshStatusFromMainUI();
            }
        }

        public void RefreshDelayStatusUI()
        {
            string delayText = GetDelayStatusDisplayText();
            if (_delayStatusText != null)
            {
                _delayStatusText.text = delayText;
            }

            if (_performerUIController != null)
            {
                _performerUIController.RefreshStatusFromMainUI();
            }
        }

        #endregion

        #region Direction Sort Control

        public void OnSortToggleChanged()
        {
            if (_isUpdatingUI) return;
            InitializeIfNeeded();

            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                RefreshSettingsInteractableState();
                return;
            }

            int newSortMode = _syncedSortMode;
            if (_sortHierarchyToggle != null && _sortHierarchyToggle.isOn)
            {
                newSortMode = (int)DirectionSortMode.Hierarchy;
            }
            else if (_sortByNameToggle != null && _sortByNameToggle.isOn)
            {
                newSortMode = (int)DirectionSortMode.ByNameAsc;
            }
            else if (_sortManualToggle != null && _sortManualToggle.isOn)
            {
                newSortMode = (int)DirectionSortMode.Manual;
            }
            else if (_sortByNameDescToggle != null && _sortByNameDescToggle.isOn)
            {
                newSortMode = (int)DirectionSortMode.ByNameDesc;
            }
            else if (_sortByGameObjectNameAscToggle != null && _sortByGameObjectNameAscToggle.isOn)
            {
                newSortMode = (int)DirectionSortMode.ByGameObjectNameAsc;
            }
            else if (_sortByGameObjectNameDescToggle != null && _sortByGameObjectNameDescToggle.isOn)
            {
                newSortMode = (int)DirectionSortMode.ByGameObjectNameDesc;
            }

            if (newSortMode == _syncedSortMode) return;

            TakeOwnership();
            if (newSortMode == (int)DirectionSortMode.Manual)
            {
                InheritCurrentOrderIntoManualOrder();
                _syncedSortMode = newSortMode;
                ApplySortOrderToPlaylist();
                RequestSerialization();
                SendCustomNetworkEvent(
                    NetworkEventTarget.All,
                    nameof(NetSyncManualOrder),
                    _syncedManualOrderPacked
                );
            }
            else
            {
                _syncedSortMode = newSortMode;
                ApplySortOrderToPlaylist();
                RequestSerialization();
            }
        }

        public void OnSortHierarchySelected()
        {
            if (_isUpdatingUI) return;
            if (_sortHierarchyToggle != null && !_sortHierarchyToggle.isOn) return;
            SetSortMode(DirectionSortMode.Hierarchy);
        }

        public void OnSortByNameSelected()
        {
            if (_isUpdatingUI) return;
            if (_sortByNameToggle != null && !_sortByNameToggle.isOn) return;
            SetSortMode(DirectionSortMode.ByNameAsc);
        }

        public void OnSortManualSelected()
        {
            if (_isUpdatingUI) return;
            if (_sortManualToggle != null && !_sortManualToggle.isOn) return;
            SetSortMode(DirectionSortMode.Manual);
        }

        public void SetSortMode(DirectionSortMode mode)
        {
            InitializeIfNeeded();
            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                RefreshSettingsInteractableState();
                return;
            }
            if (_syncedSortMode == (int)mode) return;

            TakeOwnership();
            if (mode == DirectionSortMode.Manual)
            {
                InheritCurrentOrderIntoManualOrder();
                _syncedSortMode = (int)mode;
                ApplySortOrderToPlaylist();
                SyncUITogglesFromState();
                RequestSerialization();
                SendCustomNetworkEvent(
                    NetworkEventTarget.All,
                    nameof(NetSyncManualOrder),
                    _syncedManualOrderPacked
                );
            }
            else
            {
                _syncedSortMode = (int)mode;
                ApplySortOrderToPlaylist();
                SyncUITogglesFromState();
                RequestSerialization();
            }
        }

        private void InheritCurrentOrderIntoManualOrder()
        {
            InitializeSortArrays();
            if (_currentSortedIndices != null && _manualOrderIndices != null &&
                _currentSortedIndices.Length == _manualOrderIndices.Length)
            {
                for (int i = 0; i < _manualOrderIndices.Length; i++)
                {
                    _manualOrderIndices[i] = _currentSortedIndices[i];
                }
            }
            _syncedManualOrderPacked = PackOrderToString(_manualOrderIndices);
        }

        public void ApplySortOrderToPlaylist()
        {
            InitializeIfNeeded();
            int count = GetDirectionCount();
            if (count <= 0 || _directionSWs == null) return;

            InitializeSortArrays();
            DirectionObject[] dirs = _sssCore != null ? _sssCore.Directions : null;

            if (_syncedSortMode == (int)DirectionSortMode.Manual)
            {
                for (int i = 0; i < count; i++)
                {
                    _currentSortedIndices[i] = _manualOrderIndices[i];
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    _currentSortedIndices[i] = i;
                }

                // Insertion Sort (UdonSharp対応・アロケーションフリー)
                for (int i = 1; i < count; i++)
                {
                    int keyIdx = _currentSortedIndices[i];
                    int j = i - 1;
                    while (j >= 0 && CompareDirections(dirs, _currentSortedIndices[j], keyIdx, _syncedSortMode) > 0)
                    {
                        _currentSortedIndices[j + 1] = _currentSortedIndices[j];
                        j--;
                    }
                    _currentSortedIndices[j + 1] = keyIdx;
                }
            }

            // UIボタンの親Transform (DirectionSW) のSiblingIndexを並び替えてリスト表示順を更新
            // ※Index 0 は非アクティブのテンプレート DirectionSW のため +1 から配置
            for (int order = 0; order < count; order++)
            {
                int dirIdx = _currentSortedIndices[order];
                if (dirIdx >= 0 && dirIdx < _directionSWs.Length && _directionSWs[dirIdx] != null)
                {
                    Transform itemTransform = _directionSWs[dirIdx].transform.parent;
                    if (itemTransform != null)
                    {
                        itemTransform.SetSiblingIndex(order + 1);
                    }
                }
            }

            if (_performerUIController != null)
            {
                _performerUIController.ApplySortOrderFromMainUI(_currentSortedIndices, count);
            }

            UpdateManualSortDrawerState();
        }

        private void UpdateManualSortDrawerState()
        {
            if (_runtimeManualSorter == null) return;

            bool canEditSettings = _canOperateUI && !IsSettingsLocked;
            _runtimeManualSorter.SetInteractable(canEditSettings);

            _pendingManualDrawerOpen = (_syncedSortMode == (int)DirectionSortMode.Manual);
            if (!_hasPendingManualDrawerUpdate)
            {
                _hasPendingManualDrawerUpdate = true;
                SendCustomEventDelayedFrames(nameof(ApplyPendingManualSortDrawerState), 1);
            }
        }

        public void ApplyPendingManualSortDrawerState()
        {
            _hasPendingManualDrawerUpdate = false;
            if (_runtimeManualSorter == null) return;

            if (_pendingManualDrawerOpen)
            {
                OpenOrSyncManualSortDrawer();
            }
            else
            {
                _runtimeManualSorter.CloseDrawer();
                if (_runtimeManualSorter.gameObject.activeSelf)
                {
                    _runtimeManualSorter.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// 初期状態で非アクティブな UdonBehaviour は未初期化のためメソッド呼び出しが無視される場合がある。
        /// 先に呼び出し側から GameObject をアクティブ化して初期化させてから Open/Sync を行う。
        /// </summary>
        private void OpenOrSyncManualSortDrawer()
        {
            if (_runtimeManualSorter == null) return;

            if (!_runtimeManualSorter.gameObject.activeSelf)
            {
                _runtimeManualSorter.gameObject.SetActive(true);
                _runtimeManualSorter.OpenDrawerWithOrder(_manualOrderIndices);
                _runtimeManualSorter.SetInteractable(_canOperateUI && !IsSettingsLocked);
            }
            else
            {
                _runtimeManualSorter.SyncOrderFromNetwork(_manualOrderIndices);
            }
        }

        public void ApplyManualOrderLocal(int[] order)
        {
            InitializeIfNeeded();
            if (order == null || _directionSWs == null) return;

            InitializeSortArrays();
            int count = Mathf.Min(order.Length, _currentSortedIndices.Length);
            for (int slot = 0; slot < count; slot++)
            {
                int objIdx = order[slot];
                _manualOrderIndices[slot] = objIdx;
                _currentSortedIndices[slot] = objIdx;

                if (objIdx >= 0 && objIdx < _directionSWs.Length && _directionSWs[objIdx] != null)
                {
                    Transform itemTransform = _directionSWs[objIdx].transform.parent;
                    if (itemTransform != null)
                    {
                        itemTransform.SetSiblingIndex(slot + 1);
                    }
                }
            }

            if (_performerUIController != null)
            {
                _performerUIController.OnPlaylistOrderChanged(_currentSortedIndices);
            }
        }

        public void CommitManualOrderAndSync(int[] newOrder)
        {
            InitializeIfNeeded();
            if (newOrder == null || IsSettingsLocked) return;

            TakeOwnership();
            _syncedSortMode = (int)DirectionSortMode.Manual;
            ApplyManualOrderLocal(newOrder);
            _syncedManualOrderPacked = PackOrderToString(_manualOrderIndices);
            RequestSerialization();

            SendCustomNetworkEvent(
                NetworkEventTarget.All,
                nameof(NetSyncManualOrder),
                _syncedManualOrderPacked
            );
        }

        [NetworkCallable(100)]
        public void NetSyncManualOrder(string packedOrder)
        {
            InitializeIfNeeded();
            if (IsSettingsLocked) return;
            if (!TryUnpackOrderString(packedOrder, _manualOrderBuffer)) return;

            _syncedSortMode = (int)DirectionSortMode.Manual;
            _syncedManualOrderPacked = packedOrder;

            SetSortModeToManualVisualOnly();
            ApplyManualOrderLocal(_manualOrderBuffer);
            OpenOrSyncManualSortDrawer();
        }

        public void SetSortModeToManualVisualOnly()
        {
            _syncedSortMode = (int)DirectionSortMode.Manual;
            SyncUITogglesFromState();
        }

        private string PackOrderToString(int[] order)
        {
            if (order == null || order.Length == 0) return "";
            string result = order[0].ToString();
            for (int i = 1; i < order.Length; i++)
            {
                result = result + "," + order[i];
            }
            return result;
        }

        private bool TryUnpackOrderString(string packed, int[] outBuffer)
        {
            if (string.IsNullOrEmpty(packed) || outBuffer == null || outBuffer.Length == 0) return false;
            string[] tokens = packed.Split(',');
            if (tokens.Length != outBuffer.Length) return false;

            int count = outBuffer.Length;
            for (int i = 0; i < count; i++)
            {
                if (!int.TryParse(tokens[i], out int idx)) return false;
                if (idx < 0 || idx >= count) return false;

                // 重複インデックス防止チェック
                for (int j = 0; j < i; j++)
                {
                    if (outBuffer[j] == idx) return false;
                }

                outBuffer[i] = idx;
            }
            return true;
        }

        public int GetFirstSortedDirectionIndex()
        {
            InitializeIfNeeded();
            if (_currentSortedIndices != null && _currentSortedIndices.Length > 0)
            {
                return _currentSortedIndices[0];
            }
            return 0;
        }

        public int GetNextSortedDirectionIndex(int currentIndex)
        {
            InitializeIfNeeded();
            if (_currentSortedIndices == null || _currentSortedIndices.Length <= 0) return 0;

            for (int i = 0; i < _currentSortedIndices.Length; i++)
            {
                if (_currentSortedIndices[i] == currentIndex)
                {
                    int nextPos = (i + 1) % _currentSortedIndices.Length;
                    return _currentSortedIndices[nextPos];
                }
            }

            return _currentSortedIndices[0];
        }

        private int CompareDirections(DirectionObject[] dirs, int indexA, int indexB, int sortMode)
        {
            if (indexA == indexB) return 0;
            if (dirs == null || indexA < 0 || indexA >= dirs.Length || indexB < 0 || indexB >= dirs.Length)
            {
                return indexA.CompareTo(indexB);
            }

            DirectionObject a = dirs[indexA];
            DirectionObject b = dirs[indexB];
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            if (sortMode == (int)DirectionSortMode.ByNameAsc)
            {
                int cmp = string.CompareOrdinal(a.directionName, b.directionName);
                return cmp != 0 ? cmp : CompareTransformHierarchy(a.transform, b.transform);
            }
            if (sortMode == (int)DirectionSortMode.ByNameDesc)
            {
                int cmp = string.CompareOrdinal(b.directionName, a.directionName);
                return cmp != 0 ? cmp : CompareTransformHierarchy(b.transform, a.transform);
            }
            if (sortMode == (int)DirectionSortMode.ByGameObjectNameAsc)
            {
                int cmp = string.CompareOrdinal(a.gameObject.name, b.gameObject.name);
                return cmp != 0 ? cmp : CompareTransformHierarchy(a.transform, b.transform);
            }
            if (sortMode == (int)DirectionSortMode.ByGameObjectNameDesc)
            {
                int cmp = string.CompareOrdinal(b.gameObject.name, a.gameObject.name);
                return cmp != 0 ? cmp : CompareTransformHierarchy(b.transform, a.transform);
            }

            // Default: Hierarchy Order
            return CompareTransformHierarchy(a.transform, b.transform);
        }

        /// <summary>
        /// Note: Runtime/Editor parity with StageSyncSystem_Editor.CompareTransformHierarchy (verified by SSSAutomatedTestRunner).
        /// </summary>
        private int CompareTransformHierarchy(Transform a, Transform b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            int depthA = GetTransformDepth(a);
            int depthB = GetTransformDepth(b);
            int minDepth = depthA < depthB ? depthA : depthB;

            for (int level = 0; level < minDepth; level++)
            {
                Transform ancA = GetAncestorAtDepth(a, depthA, level);
                Transform ancB = GetAncestorAtDepth(b, depthB, level);
                if (ancA != ancB)
                {
                    return ancA.GetSiblingIndex().CompareTo(ancB.GetSiblingIndex());
                }
            }

            return depthA.CompareTo(depthB);
        }

        private int GetTransformDepth(Transform t)
        {
            int depth = 0;
            Transform cur = t;
            while (cur != null)
            {
                depth++;
                cur = cur.parent;
            }
            return depth;
        }

        private Transform GetAncestorAtDepth(Transform t, int totalDepth, int targetLevel)
        {
            int stepsUp = totalDepth - 1 - targetLevel;
            Transform cur = t;
            for (int i = 0; i < stepsUp && cur != null; i++)
            {
                cur = cur.parent;
            }
            return cur;
        }

        private int GetDirectionCount()
        {
            if (_sssCore != null && _sssCore.Directions != null)
            {
                return _sssCore.Directions.Length;
            }
            if (_directionSWs != null)
            {
                return _directionSWs.Length;
            }
            return 0;
        }

        #endregion

        #region Error Detection (Force Launch) Control

        public void OnForceLaunchToggleChanged()
        {
            if (_isUpdatingUI) return;
            InitializeIfNeeded();

            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                ApplyForceLaunchStateToCoreAndUI();
                return;
            }

            bool ignoreThreshold = _ignoreThresholdToggle != null && _ignoreThresholdToggle.isOn;
            bool ignorePerformer = _ignorePerformerErrorToggle != null && _ignorePerformerErrorToggle.isOn;

            if (_syncedIgnoreThreshold == ignoreThreshold && _syncedIgnorePerformerError == ignorePerformer) return;

            TakeOwnership();
            _syncedIgnoreThreshold = ignoreThreshold;
            _syncedIgnorePerformerError = ignorePerformer;

            ApplyForceLaunchStateToCoreAndUI();
            RequestSerialization();
        }

        public void RequestSetForceLaunchFromPerformer(bool ignoreThreshold, bool ignorePerformer)
        {
            InitializeIfNeeded();
            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                ApplyForceLaunchStateToCoreAndUI();
                return;
            }

            if (Networking.IsOwner(gameObject))
            {
                ApplyForceLaunchFromPerformerRequest(ignoreThreshold, ignorePerformer);
            }
            else
            {
                SendCustomNetworkEvent(
                    NetworkEventTarget.Owner,
                    nameof(NetSetForceLaunchFromPerformer),
                    ignoreThreshold,
                    ignorePerformer
                );
            }
        }

        [NetworkCallable(100)]
        public void NetSetForceLaunchFromPerformer(bool ignoreThreshold, bool ignorePerformer)
        {
            if (!Networking.IsOwner(gameObject)) return;
            ApplyForceLaunchFromPerformerRequest(ignoreThreshold, ignorePerformer);
        }

        public void ApplyForceLaunchFromPerformerRequest(bool ignoreThreshold, bool ignorePerformer)
        {
            InitializeIfNeeded();
            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                ApplyForceLaunchStateToCoreAndUI();
                return;
            }

            if (_syncedIgnoreThreshold == ignoreThreshold && _syncedIgnorePerformerError == ignorePerformer)
            {
                SyncUITogglesFromState();
                ApplyForceLaunchStateToCoreAndUI();
                return;
            }

            TakeOwnership();
            _syncedIgnoreThreshold = ignoreThreshold;
            _syncedIgnorePerformerError = ignorePerformer;

            SyncUITogglesFromState();
            ApplyForceLaunchStateToCoreAndUI();
            RequestSerialization();
        }

        public void OnForceLaunchDurationToggleChanged()
        {
            if (_isUpdatingUI) return;
            InitializeIfNeeded();

            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                ApplyForceLaunchStateToCoreAndUI();
                return;
            }

            bool always = _durationAlwaysToggle != null && _durationAlwaysToggle.isOn;
            if (_durationOnceToggle != null && _durationOnceToggle.isOn)
            {
                always = false;
            }

            if (_syncedForceLaunchAlways == always) return;

            TakeOwnership();
            _syncedForceLaunchAlways = always;
            ApplyForceLaunchStateToCoreAndUI();
            RequestSerialization();
        }

        /// <summary>
        /// 次回上演の開始判定完了時に SSSCore から呼び出され、
        /// 「次の1回のみ」が選択されている場合は Force Launch スイッチを自動的に OFF に戻す。
        /// </summary>
        public void ConsumeForceLaunchIfOnce()
        {
            InitializeIfNeeded();
            if (!_syncedIgnoreThreshold && !_syncedIgnorePerformerError) return;
            if (_syncedForceLaunchAlways) return;

            TakeOwnership();
            _syncedIgnoreThreshold = false;
            _syncedIgnorePerformerError = false;
            _lockedIgnoreThreshold = false;
            _lockedIgnorePerformerError = false;

            ApplyForceLaunchStateToCoreAndUI();
            SyncUITogglesFromState();
            RequestSerialization();
        }

        private void ApplyForceLaunchStateToCoreAndUI()
        {
            if (_sssCore != null)
            {
                _sssCore.ApplyForceLaunchSettingsFromUI(_syncedIgnoreThreshold, _syncedIgnorePerformerError);
            }

            UpdateSlideSwitchVisual(_ignoreThresholdToggle, _syncedIgnoreThreshold);
            UpdateSlideSwitchVisual(_ignorePerformerErrorToggle, _syncedIgnorePerformerError);

            // 有効期間フォームの操作有効/無効は Toggle.interactable のみで制御（レイアウト崩れ防止のため SetActive は変更しない）
            RefreshSettingsInteractableState();

            if (_performerUIController != null)
            {
                _performerUIController.RefreshTriggerStatusVisual();
            }
        }

        public void UpdateSlideSwitchVisual(Toggle toggle, bool isOn)
        {
            if (toggle == null) return;

            Transform slideBg = toggle.transform.Find("Toggle");
            if (slideBg == null) return;

            Image bgImage = slideBg.GetComponent<Image>();
            if (bgImage != null)
            {
                bgImage.color = isOn
                    ? new Color(0.31764707f, 0.1882353f, 0.81960785f, 1f)
                    : new Color(0.8f, 0.8f, 0.8f, 1f);
            }

            Transform knob = slideBg.Find("Button");
            if (knob != null)
            {
                RectTransform knobRect = knob.GetComponent<RectTransform>();
                if (knobRect != null)
                {
                    Vector2 pos = knobRect.anchoredPosition;
                    pos.x = isOn ? 23.8f : -23.8f;
                    knobRect.anchoredPosition = pos;
                }

                Image knobImage = knob.GetComponent<Image>();
                if (knobImage != null)
                {
                    knobImage.color = isOn
                        ? new Color(1f, 1f, 1f, 1f)
                        : new Color(0.34117648f, 0.34117648f, 0.34117648f, 1f);
                }
            }
        }

        #endregion

        #region Delay Calculation Settings Control

        public void OnDelayCalculationToggleChanged()
        {
            if (_isUpdatingUI) return;
            InitializeIfNeeded();

            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                RefreshSettingsInteractableState();
                return;
            }

            bool useFallback = _delayFallbackToggle != null && _delayFallbackToggle.isOn;
            if (_delayDefaultToggle != null && _delayDefaultToggle.isOn)
            {
                useFallback = false;
            }

            if (_syncedForceFallbackDelay == useFallback) return;

            TakeOwnership();
            _syncedForceFallbackDelay = useFallback;
            ApplyDelayCalculationSettingToCoreAndUI();
            RequestSerialization();
        }

        private void ApplyDelayCalculationSettingToCoreAndUI()
        {
            if (_sssCore != null)
            {
                _sssCore.UseFallbackDelay = _syncedForceFallbackDelay;
            }
            RefreshDelayStatusUI();
        }

        #endregion

        #region Playback Controls (Main UI Play / ForcePlay / Stop)

        public void OnPlayButtonClicked()
        {
            if (!_canOperateUI || _sssCore == null) return;
            _sssCore.RequestPlayOrForceLaunch();
        }

        public void OnStopButtonClicked()
        {
            if (!_canOperateUI || _sssCore == null) return;
            _sssCore.RequestStopFromUI();
        }

        public void RefreshPlaybackControlsUI()
        {
            InitializeIfNeeded();

            bool isWaiting = _sssCore != null && _sssCore.IsWaitingForReady;
            bool isLoadedStandby = _sssCore != null && _sssCore.IsLoadedStandby;
            bool isPlaying = _sssCore != null && _sssCore.IsStagePlaying && !isWaiting && !isLoadedStandby;

            string dirName = "---";
            if (_sssCore != null && _sssCore.Directions != null)
            {
                int idx = _sssCore.PlayingObjectIndex;
                if (idx >= 0 && idx < _sssCore.Directions.Length && _sssCore.Directions[idx] != null)
                {
                    dirName = _sssCore.Directions[idx].directionName;
                }
            }

            if (_playbackStateText != null)
            {
                string playerTag = (_sssCore != null && _sssCore.IsUsingUnityVideoPlayerFallback) ? " [UnityPlayer]" : "";
                if (isWaiting)
                {
                    _playbackStateText.text = $"Loading : {dirName} ({_syncedReadyCount}/{_syncedTotalCount}){playerTag}";
                }
                else if (isLoadedStandby)
                {
                    _playbackStateText.text = $"Ready to Play : {dirName}{playerTag}";
                }
                else if (isPlaying)
                {
                    _playbackStateText.text = $"Playing : {dirName}{playerTag}";
                }
                else
                {
                    _playbackStateText.text = "Idle — Select a direction to load";
                }
            }

            if (_playButton != null)
            {
                bool playEnabled = _canOperateUI && (isWaiting || isLoadedStandby);
                _playButton.interactable = playEnabled;
                Image playImg = _playButton.GetComponent<Image>();
                if (playImg != null)
                {
                    if (isLoadedStandby)
                    {
                        playImg.color = _colorReadyGreen;
                    }
                    else if (isWaiting)
                    {
                        playImg.color = _colorPartialOrange;
                    }
                    else
                    {
                        playImg.color = _colorDisabledGray;
                    }
                }
            }

            if (_playButtonText != null)
            {
                if (isWaiting) _playButtonText.text = "FORCE PLAY";
                else if (isPlaying) _playButtonText.text = "PLAYING";
                else _playButtonText.text = "PLAY";
            }

            if (_stopButton != null)
            {
                bool stopEnabled = _canOperateUI && (isWaiting || isLoadedStandby || isPlaying);
                _stopButton.interactable = stopEnabled;
                Image stopImg = _stopButton.GetComponent<Image>();
                if (stopImg != null)
                {
                    stopImg.color = stopEnabled
                        ? new Color(0.851f, 0.267f, 0.267f, 1f) // #D94444
                        : _colorDisabledGray;
                }
            }

            if (_stopButtonText != null)
            {
                _stopButtonText.text = isWaiting ? "CANCEL" : "STOP";
            }
        }

        #endregion

        #region Beacon Assignment (3-Beacon Designation & Slot 0 Forced Performer)

        public void OnSelectBeaconSlot0() { SelectBeaconSlot(0); }
        public void OnSelectBeaconSlot1() { SelectBeaconSlot(1); }
        public void OnSelectBeaconSlot2() { SelectBeaconSlot(2); }

        private void SelectBeaconSlot(int slot)
        {
            if (slot < 0 || slot > 2) return;
            _selectedBeaconSlot = slot;
            RefreshBeaconAssignmentUI();
        }

        public void OnClearBeaconSlot0() { ClearBeaconSlot(0); }
        public void OnClearBeaconSlot1() { ClearBeaconSlot(1); }
        public void OnClearBeaconSlot2() { ClearBeaconSlot(2); }

        private void ClearBeaconSlot(int slot)
        {
            if (IsSettingsLocked || !_canOperateUI) return;
            TakeOwnership();
            if (slot == 0) _syncedBeaconId0 = -1;
            else if (slot == 1) _syncedBeaconId1 = -1;
            else if (slot == 2) _syncedBeaconId2 = -1;

            ApplyBeaconAssignmentToCore();
            RequestSerialization();
            RefreshBeaconAssignmentUI();
        }

        public void OnBeaconAssignSelfClicked()
        {
            if (IsSettingsLocked || !_canOperateUI) return;
            if (!Utilities.IsValid(Networking.LocalPlayer)) return;
            AssignPlayerToSelectedSlot(Networking.LocalPlayer.playerId);
        }

        public void OnBeaconResetAllClicked()
        {
            if (IsSettingsLocked || !_canOperateUI) return;
            TakeOwnership();
            _syncedBeaconId0 = -1;
            _syncedBeaconId1 = -1;
            _syncedBeaconId2 = -1;
            ApplyBeaconAssignmentToCore();
            RequestSerialization();
            RefreshBeaconAssignmentUI();
        }

        public void OnBeaconRefreshClicked()
        {
            RefreshBeaconAssignmentUI();
        }

        public void OnBeaconPrevPageClicked()
        {
            if (_beaconPlayerPage > 0)
            {
                _beaconPlayerPage--;
                RefreshBeaconAssignmentUI();
            }
        }

        public void OnBeaconNextPageClicked()
        {
            int pageSize = _beaconPlayerButtons != null && _beaconPlayerButtons.Length > 0 ? _beaconPlayerButtons.Length : 8;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)_cachedPlayerIds.Length / pageSize));
            if (_beaconPlayerPage + 1 < totalPages)
            {
                _beaconPlayerPage++;
                RefreshBeaconAssignmentUI();
            }
        }

        public void OnBeaconPlayerButtonClicked()
        {
            if (IsSettingsLocked || !_canOperateUI) return;
            int row = FindBeaconPlayerSender();
            if (row < 0) return;

            int pageSize = _beaconPlayerButtons != null && _beaconPlayerButtons.Length > 0 ? _beaconPlayerButtons.Length : 8;
            int dataIdx = (_beaconPlayerPage * pageSize) + row;
            if (dataIdx < 0 || dataIdx >= _cachedPlayerIds.Length) return;

            AssignPlayerToSelectedSlot(_cachedPlayerIds[dataIdx]);
        }

        private int FindBeaconPlayerSender()
        {
            if (_beaconPlayerButtons == null) return -1;
            for (int i = 0; i < _beaconPlayerButtons.Length; i++)
            {
                if (_beaconPlayerButtons[i] != null && !_beaconPlayerButtons[i].enabled)
                {
                    return i;
                }
            }
            return -1;
        }

        private void AssignPlayerToSelectedSlot(int playerId)
        {
            TakeOwnership();
            if (_syncedBeaconId0 == playerId) _syncedBeaconId0 = -1;
            if (_syncedBeaconId1 == playerId) _syncedBeaconId1 = -1;
            if (_syncedBeaconId2 == playerId) _syncedBeaconId2 = -1;

            if (_selectedBeaconSlot == 0) _syncedBeaconId0 = playerId;
            else if (_selectedBeaconSlot == 1) _syncedBeaconId1 = playerId;
            else if (_selectedBeaconSlot == 2) _syncedBeaconId2 = playerId;

            ApplyBeaconAssignmentToCore();
            RequestSerialization();
            RefreshBeaconAssignmentUI();
        }

        private void ApplyBeaconAssignmentToCore()
        {
            if (_sssCore != null)
            {
                _sssCore.SetDesignatedBeacons(_syncedBeaconId0, _syncedBeaconId1, _syncedBeaconId2);
            }
        }

        public void OnDelayCalculationTabChanged()
        {
            SendCustomEventDelayedFrames(nameof(OnDelayCalculationTabOpenedDelayed), 1);
        }

        public void OnDelayCalculationTabOpenedDelayed()
        {
            InitializeIfNeeded();
            EnsureBeaconAssignmentLayoutVisible();
            RefreshBeaconAssignmentUI();
        }

        private void EnsureBeaconAssignmentLayoutVisible()
        {
            if (_beaconSlotButtons == null || _beaconSlotButtons.Length == 0) return;

            Button firstSlot = null;
            for (int s = 0; s < _beaconSlotButtons.Length; s++)
            {
                if (_beaconSlotButtons[s] != null)
                {
                    firstSlot = _beaconSlotButtons[s];
                    break;
                }
            }
            if (firstSlot == null) return;

            Transform slotParent = firstSlot.transform.parent;
            Transform sectionTrans = slotParent != null ? slotParent.parent : null;
            if (sectionTrans != null && !sectionTrans.gameObject.activeInHierarchy &&
                slotParent != null && !slotParent.gameObject.activeInHierarchy)
            {
                return;
            }

            if (slotParent != null && !slotParent.gameObject.activeSelf)
            {
                slotParent.gameObject.SetActive(true);
            }

            for (int s = 0; s < _beaconSlotButtons.Length; s++)
            {
                if (_beaconSlotButtons[s] != null && !_beaconSlotButtons[s].gameObject.activeSelf)
                {
                    _beaconSlotButtons[s].gameObject.SetActive(true);
                }
            }

            RectTransform slotParentRect = slotParent != null ? slotParent.GetComponent<RectTransform>() : null;
            if (slotParentRect != null && (slotParentRect.rect.height < 1f || slotParentRect.sizeDelta.y < 1f))
            {
                if (slotParentRect.sizeDelta.y < 1f)
                {
                    slotParentRect.sizeDelta = new Vector2(slotParentRect.sizeDelta.x >= 1f ? slotParentRect.sizeDelta.x : 880f, 200f);
                }
            }

            for (int s = 0; s < _beaconSlotButtons.Length; s++)
            {
                if (_beaconSlotButtons[s] == null) continue;
                RectTransform cardRect = _beaconSlotButtons[s].GetComponent<RectTransform>();
                if (cardRect != null && (cardRect.rect.height < 1f || cardRect.rect.width < 1f))
                {
                    if (cardRect.sizeDelta.y < 1f)
                    {
                        cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x >= 1f ? cardRect.sizeDelta.x : 880f, 60f);
                    }
                }
            }

            RectTransform sectionRect = sectionTrans != null ? sectionTrans.GetComponent<RectTransform>() : null;
            RectTransform delayCalcRect = (sectionTrans != null && sectionTrans.parent != null) ? sectionTrans.parent.GetComponent<RectTransform>() : null;
            if (slotParentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(slotParentRect);
            if (sectionRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(sectionRect);
            if (delayCalcRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(delayCalcRect);
            if (slotParentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(slotParentRect);
        }

        public void RefreshBeaconAssignmentUI()
        {
            InitializeIfNeeded();

            // プレイヤーリストが非表示の間は全プレイヤー走査・ソート・文字列生成をスキップし、開始時等の不要なスパイクを防ぐ
            bool isBeaconUIVisible = (_beaconPickerHeaderText != null && _beaconPickerHeaderText.gameObject.activeInHierarchy) ||
                                     (_beaconPageText != null && _beaconPageText.gameObject.activeInHierarchy) ||
                                     (_beaconSlotButtons != null && _beaconSlotButtons.Length > 0 && _beaconSlotButtons[0] != null && _beaconSlotButtons[0].gameObject.activeInHierarchy);
            if (!isBeaconUIVisible) return;

            int count = VRCPlayerApi.GetPlayerCount();
            if (count > 0)
            {
                VRCPlayerApi[] rawPlayers = new VRCPlayerApi[count];
                VRCPlayerApi.GetPlayers(rawPlayers);

                int validCount = 0;
                for (int i = 0; i < rawPlayers.Length; i++)
                {
                    if (Utilities.IsValid(rawPlayers[i])) validCount++;
                }

                _cachedPlayerIds = new int[validCount];
                _cachedPlayerNames = new string[validCount];
                int idx = 0;
                for (int i = 0; i < rawPlayers.Length; i++)
                {
                    if (!Utilities.IsValid(rawPlayers[i])) continue;
                    _cachedPlayerIds[idx] = rawPlayers[i].playerId;
                    _cachedPlayerNames[idx] = rawPlayers[i].displayName;
                    idx++;
                }

                // playerId 昇順ソート
                for (int i = 1; i < _cachedPlayerIds.Length; i++)
                {
                    int keyId = _cachedPlayerIds[i];
                    string keyName = _cachedPlayerNames[i];
                    int j = i - 1;
                    while (j >= 0 && _cachedPlayerIds[j] > keyId)
                    {
                        _cachedPlayerIds[j + 1] = _cachedPlayerIds[j];
                        _cachedPlayerNames[j + 1] = _cachedPlayerNames[j];
                        j--;
                    }
                    _cachedPlayerIds[j + 1] = keyId;
                    _cachedPlayerNames[j + 1] = keyName;
                }
            }
            else
            {
                _cachedPlayerIds = new int[0];
                _cachedPlayerNames = new string[0];
            }

            bool canEdit = _canOperateUI && !IsSettingsLocked;
            int[] slotIds = new int[] { _syncedBeaconId0, _syncedBeaconId1, _syncedBeaconId2 };

            for (int s = 0; s < 3; s++)
            {
                int assignedId = slotIds[s];
                string valText = "Auto";
                if (assignedId >= 0)
                {
                    string foundName = FindCachedPlayerName(assignedId);
                    valText = !string.IsNullOrEmpty(foundName) ? $"{foundName} (#{assignedId})" : $"Auto (Left #{assignedId})";
                }

                if (_beaconSlotValueTexts != null && s < _beaconSlotValueTexts.Length && _beaconSlotValueTexts[s] != null)
                {
                    _beaconSlotValueTexts[s].text = valText;
                }
                if (_beaconSlotBgImages != null && s < _beaconSlotBgImages.Length && _beaconSlotBgImages[s] != null)
                {
                    _beaconSlotBgImages[s].color = (_selectedBeaconSlot == s)
                        ? _colorAccentPurple
                        : new Color(0.24f, 0.24f, 0.27f, 1f);
                }
                if (_beaconSlotButtons != null && s < _beaconSlotButtons.Length && _beaconSlotButtons[s] != null)
                {
                    if (!_beaconSlotButtons[s].gameObject.activeSelf)
                    {
                        _beaconSlotButtons[s].gameObject.SetActive(true);
                    }
                    _beaconSlotButtons[s].interactable = _canOperateUI;
                }
                if (_beaconClearButtons != null && s < _beaconClearButtons.Length && _beaconClearButtons[s] != null)
                {
                    _beaconClearButtons[s].interactable = canEdit && assignedId >= 0;
                }
            }

            if (_beaconPickerHeaderText != null)
            {
                _beaconPickerHeaderText.text = _selectedBeaconSlot == 0
                    ? "Assigning -> Slot 1 (Performer Beacon)"
                    : $"Assigning -> Slot {_selectedBeaconSlot + 1} (Beacon {_selectedBeaconSlot + 1})";
            }

            if (_beaconAssignSelfButton != null) _beaconAssignSelfButton.interactable = canEdit;
            if (_beaconResetAllButton != null) _beaconResetAllButton.interactable = canEdit;
            if (_beaconRefreshButton != null) _beaconRefreshButton.interactable = _canOperateUI;

            int pageSize = _beaconPlayerButtons != null && _beaconPlayerButtons.Length > 0 ? _beaconPlayerButtons.Length : 8;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)_cachedPlayerIds.Length / pageSize));
            if (_beaconPlayerPage >= totalPages) _beaconPlayerPage = totalPages - 1;
            if (_beaconPlayerPage < 0) _beaconPlayerPage = 0;

            if (_beaconPageText != null)
            {
                _beaconPageText.text = $"Page {_beaconPlayerPage + 1}/{totalPages} ({_cachedPlayerIds.Length}P)";
            }
            if (_beaconPrevPageButton != null) _beaconPrevPageButton.interactable = _canOperateUI && _beaconPlayerPage > 0;
            if (_beaconNextPageButton != null) _beaconNextPageButton.interactable = _canOperateUI && (_beaconPlayerPage + 1 < totalPages);

            if (_beaconPlayerButtons != null)
            {
                for (int r = 0; r < _beaconPlayerButtons.Length; r++)
                {
                    Button rowBtn = _beaconPlayerButtons[r];
                    if (rowBtn == null) continue;

                    int dataIdx = (_beaconPlayerPage * pageSize) + r;
                    bool hasPlayer = dataIdx >= 0 && dataIdx < _cachedPlayerIds.Length;
                    rowBtn.gameObject.SetActive(hasPlayer);

                    if (hasPlayer)
                    {
                        RectTransform rowRect = rowBtn.GetComponent<RectTransform>();
                        if (rowRect != null && rowRect.sizeDelta.y < 1f)
                        {
                            rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, 48f);
                        }
                        int pid = _cachedPlayerIds[dataIdx];
                        string pName = _cachedPlayerNames[dataIdx];
                        string badge = "";
                        if (pid == _syncedBeaconId0) badge = " [Slot 1: Perf]";
                        else if (pid == _syncedBeaconId1) badge = " [Slot 2]";
                        else if (pid == _syncedBeaconId2) badge = " [Slot 3]";

                        if (_beaconPlayerButtonTexts != null && r < _beaconPlayerButtonTexts.Length && _beaconPlayerButtonTexts[r] != null)
                        {
                            _beaconPlayerButtonTexts[r].text = $"#{pid}  {pName}{badge}";
                        }
                        rowBtn.interactable = canEdit;
                    }
                }
            }
        }

        private string FindCachedPlayerName(int playerId)
        {
            if (_cachedPlayerIds == null || _cachedPlayerNames == null) return "";
            for (int i = 0; i < _cachedPlayerIds.Length; i++)
            {
                if (_cachedPlayerIds[i] == playerId) return _cachedPlayerNames[i];
            }
            return "";
        }

        #endregion

        #region Internal UI Sync & Helpers

        private void ApplyAllToUIAndCore()
        {
            SyncUITogglesFromState();
            ApplyForceLaunchStateToCoreAndUI();
            ApplyVideoFallbackStateToCoreAndUI();
            ApplyDelayCalculationSettingToCoreAndUI();
            ApplyBeaconAssignmentToCore();
            ApplySortOrderToPlaylist();
            RefreshStatusUI();
            RefreshPlaybackControlsUI();
            RefreshBeaconAssignmentUI();
            RefreshUrlOverrideUI();
        }

        public void OnVideoFallbackToggleChanged()
        {
            if (_isUpdatingUI) return;
            InitializeIfNeeded();

            bool autoFallback = _autoUnityFallbackToggle != null ? _autoUnityFallbackToggle.isOn : _syncedAutoUnityFallback;
            bool forceUnity = _forceUnityVideoPlayerToggle != null ? _forceUnityVideoPlayerToggle.isOn : _syncedForceUnityVideoPlayer;

            if (IsSettingsLocked)
            {
                SyncUITogglesFromState();
                ApplyVideoFallbackStateToCoreAndUI();
                return;
            }

            TakeOwnership();
            _syncedAutoUnityFallback = autoFallback;
            _syncedForceUnityVideoPlayer = forceUnity;

            SyncUITogglesFromState();
            ApplyVideoFallbackStateToCoreAndUI();
            RequestSerialization();
        }

        private void ApplyVideoFallbackStateToCoreAndUI()
        {
            if (_sssCore != null)
            {
                _sssCore.ApplyVideoFallbackSettingsFromUI(_syncedAutoUnityFallback, _syncedForceUnityVideoPlayer);
            }

            UpdateSlideSwitchVisual(_autoUnityFallbackToggle, _syncedAutoUnityFallback);
            UpdateSlideSwitchVisual(_forceUnityVideoPlayerToggle, _syncedForceUnityVideoPlayer);
        }

        public void OnUrlOverrideToggleClicked()
        {
            InitializeIfNeeded();
            if (_urlOverridePanel != null)
            {
                _urlOverridePanel.SetActive(!_urlOverridePanel.activeSelf);
            }
            RefreshUrlOverrideUI();
        }

        public void OnUrlOverrideCloseClicked()
        {
            InitializeIfNeeded();
            if (_urlOverridePanel != null)
            {
                _urlOverridePanel.SetActive(false);
            }
        }

        public void OnUrlOverridePrevTargetClicked()
        {
            InitializeIfNeeded();
            int count = GetDirectionCount();
            if (count <= 0) return;
            _urlOverrideTargetIndex = (_urlOverrideTargetIndex - 1 + count) % count;
            RefreshUrlOverrideUI();
        }

        public void OnUrlOverrideNextTargetClicked()
        {
            InitializeIfNeeded();
            int count = GetDirectionCount();
            if (count <= 0) return;
            _urlOverrideTargetIndex = (_urlOverrideTargetIndex + 1) % count;
            RefreshUrlOverrideUI();
        }

        public void OnUrlOverrideInputEndEdit()
        {
            if (_isUpdatingUI) return;
            InitializeIfNeeded();
            if (!_canOperateUI || _sssCore == null || _sssCore.IsStagePlaying || _urlOverrideInputField == null) return;

            VRCUrl customUrl = _urlOverrideInputField.GetUrl();
            if (!VRCUrl.IsNullOrEmpty(customUrl))
            {
                _sssCore.SetOverrideVideoUrl(_urlOverrideTargetIndex, customUrl);
            }
            RefreshUrlOverrideUI();
        }

        public void OnUrlOverrideResetClicked()
        {
            InitializeIfNeeded();
            if (!_canOperateUI || _sssCore == null || _sssCore.IsStagePlaying) return;
            _sssCore.ClearOverrideVideoUrl(_urlOverrideTargetIndex);
            RefreshUrlOverrideUI();
        }

        public void RefreshUrlOverrideUI()
        {
            InitializeIfNeeded();
            int count = GetDirectionCount();
            if (count > 0)
            {
                _urlOverrideTargetIndex = Mathf.Clamp(_urlOverrideTargetIndex, 0, count - 1);
            }
            else
            {
                _urlOverrideTargetIndex = 0;
            }

            bool hasCustom = _sssCore != null && count > 0 && _sssCore.HasOverrideVideoUrl(_urlOverrideTargetIndex);
            bool canEdit = _canOperateUI && (_sssCore == null || !_sssCore.IsStagePlaying);

            if (_urlOverrideTargetText != null)
            {
                if (count > 0 && _sssCore != null && _sssCore.Directions != null && _sssCore.Directions[_urlOverrideTargetIndex] != null)
                {
                    string dirName = _sssCore.Directions[_urlOverrideTargetIndex].directionName;
                    _urlOverrideTargetText.text = _urlOverrideStatusBadgeText != null
                        ? dirName
                        : (hasCustom ? $"{dirName} [Custom]" : $"{dirName} [Default]");
                }
                else
                {
                    _urlOverrideTargetText.text = "---";
                }
            }

            if (_urlOverrideStatusBadgeText != null)
            {
                _urlOverrideStatusBadgeText.text = hasCustom ? "CUSTOM" : "DEFAULT";
            }

            if (_urlOverrideInputField != null)
            {
                _isUpdatingUI = true;
                VRCUrl displayUrl = (hasCustom && _sssCore != null)
                    ? _sssCore.GetEffectiveVideoUrl(_urlOverrideTargetIndex)
                    : VRCUrl.Empty;
                _urlOverrideInputField.SetUrl(displayUrl);
                _isUpdatingUI = false;
                _urlOverrideInputField.interactable = canEdit && count > 0;
            }
            if (_urlOverrideResetButton != null)
            {
                _urlOverrideResetButton.interactable = canEdit && hasCustom;
            }
            if (_urlOverridePrevButton != null)
            {
                _urlOverridePrevButton.interactable = count > 1;
            }
            if (_urlOverrideNextButton != null)
            {
                _urlOverrideNextButton.interactable = count > 1;
            }
        }

        private void SyncUITogglesFromState()
        {
            _isUpdatingUI = true;

            // Sort Toggles (ToggleGroup(allowSwitchOff = false)対策として先にON側をtrueにしてからOFF側をfalseにする)
            if (_syncedSortMode == (int)DirectionSortMode.Hierarchy && _sortHierarchyToggle != null) _sortHierarchyToggle.isOn = true;
            else if (_syncedSortMode == (int)DirectionSortMode.ByNameAsc && _sortByNameToggle != null) _sortByNameToggle.isOn = true;
            else if (_syncedSortMode == (int)DirectionSortMode.Manual && _sortManualToggle != null) _sortManualToggle.isOn = true;
            else if (_syncedSortMode == (int)DirectionSortMode.ByNameDesc && _sortByNameDescToggle != null) _sortByNameDescToggle.isOn = true;
            else if (_syncedSortMode == (int)DirectionSortMode.ByGameObjectNameAsc && _sortByGameObjectNameAscToggle != null) _sortByGameObjectNameAscToggle.isOn = true;
            else if (_syncedSortMode == (int)DirectionSortMode.ByGameObjectNameDesc && _sortByGameObjectNameDescToggle != null) _sortByGameObjectNameDescToggle.isOn = true;

            if (_sortHierarchyToggle != null && _syncedSortMode != (int)DirectionSortMode.Hierarchy) _sortHierarchyToggle.isOn = false;
            if (_sortByNameToggle != null && _syncedSortMode != (int)DirectionSortMode.ByNameAsc) _sortByNameToggle.isOn = false;
            if (_sortManualToggle != null && _syncedSortMode != (int)DirectionSortMode.Manual) _sortManualToggle.isOn = false;
            if (_sortByNameDescToggle != null && _syncedSortMode != (int)DirectionSortMode.ByNameDesc) _sortByNameDescToggle.isOn = false;
            if (_sortByGameObjectNameAscToggle != null && _syncedSortMode != (int)DirectionSortMode.ByGameObjectNameAsc) _sortByGameObjectNameAscToggle.isOn = false;
            if (_sortByGameObjectNameDescToggle != null && _syncedSortMode != (int)DirectionSortMode.ByGameObjectNameDesc) _sortByGameObjectNameDescToggle.isOn = false;

            // Force Launch Toggles
            if (_ignoreThresholdToggle != null)
                _ignoreThresholdToggle.isOn = _syncedIgnoreThreshold;
            if (_ignorePerformerErrorToggle != null)
                _ignorePerformerErrorToggle.isOn = _syncedIgnorePerformerError;

            if (_autoUnityFallbackToggle != null)
                _autoUnityFallbackToggle.isOn = _syncedAutoUnityFallback;
            if (_forceUnityVideoPlayerToggle != null)
                _forceUnityVideoPlayerToggle.isOn = _syncedForceUnityVideoPlayer;

            if (_syncedForceLaunchAlways)
            {
                if (_durationAlwaysToggle != null) _durationAlwaysToggle.isOn = true;
                if (_durationOnceToggle != null) _durationOnceToggle.isOn = false;
            }
            else
            {
                if (_durationOnceToggle != null) _durationOnceToggle.isOn = true;
                if (_durationAlwaysToggle != null) _durationAlwaysToggle.isOn = false;
            }

            // Delay Calculation Toggles
            if (_syncedForceFallbackDelay)
            {
                if (_delayFallbackToggle != null) _delayFallbackToggle.isOn = true;
                if (_delayDefaultToggle != null) _delayDefaultToggle.isOn = false;
            }
            else
            {
                if (_delayDefaultToggle != null) _delayDefaultToggle.isOn = true;
                if (_delayFallbackToggle != null) _delayFallbackToggle.isOn = false;
            }

            _isUpdatingUI = false;
        }

        private void TakeOwnership()
        {
            if (Utilities.IsValid(Networking.LocalPlayer) && !Networking.IsOwner(Networking.LocalPlayer, gameObject))
            {
                Networking.SetOwner(Networking.LocalPlayer, gameObject);
            }
        }

        private Color ParseHexColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;

            string clean = hex.Trim();
            if (clean.StartsWith("#"))
            {
                clean = clean.Substring(1);
            }

            if (clean.Length != 6 && clean.Length != 8) return fallback;

            int r = ParseHexByte(clean, 0);
            int g = ParseHexByte(clean, 2);
            int b = ParseHexByte(clean, 4);
            int a = clean.Length == 8 ? ParseHexByte(clean, 6) : 255;

            if (r < 0 || g < 0 || b < 0 || a < 0) return fallback;

            return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
        }

        private int ParseHexByte(string str, int startIndex)
        {
            int hi = HexCharToValue(str[startIndex]);
            int lo = HexCharToValue(str[startIndex + 1]);
            if (hi < 0 || lo < 0) return -1;
            return (hi << 4) | lo;
        }

        private int HexCharToValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        #endregion
    }
}
