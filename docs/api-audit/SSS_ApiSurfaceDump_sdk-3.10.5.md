# SDK API Surface Dump (No.21 Stage A & B)

- **Generated (UTC)**: `2026-12-08 06:38:24Z`
- **Unity**: `2022.3.22f1`
- **Filter**: `Public | Instance | Static | DeclaredOnly` (deterministic sort)

## `VRC.SDK3.Network.Stats`

- **Assembly**: `VRCSDK3`
- **BaseType**: `System.Object`

| Member | Kind | Scope | Signature | Audit Note |
| :--- | :--- | :--- | :--- | :--- |
| `BytesInAverage` | `Property` | `static` | `Single BytesInAverage` | **[UNDOCUMENTED CANDIDATE]** |
| `BytesInMax` | `Property` | `static` | `Int32 BytesInMax` | **[UNDOCUMENTED CANDIDATE]** |
| `BytesOutAverage` | `Property` | `static` | `Single BytesOutAverage` | **[UNDOCUMENTED CANDIDATE]** |
| `BytesOutMax` | `Property` | `static` | `Int32 BytesOutMax` | **[UNDOCUMENTED CANDIDATE]** |
| `BytesPerSecondAverage` | `Method` | `static` | `Single BytesPerSecondAverage(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `BytesPerSecondAverage` | `Method` | `static` | `Single BytesPerSecondAverage(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `FinalDelay` | `Method` | `static` | `Single FinalDelay(GameObject gameObject)` | Official |
| `FinalDelay` | `Method` | `static` | `Single FinalDelay(VRCPlayerApi player)` | Official |
| `Group` | `Method` | `static` | `Int32 Group(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `Group` | `Method` | `static` | `Int32 Group(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `GroupDelay` | `Method` | `static` | `Single GroupDelay(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `GroupDelay` | `Method` | `static` | `Single GroupDelay(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `HitchesPerNetworkTick` | `Property` | `static` | `Single HitchesPerNetworkTick` | **[UNDOCUMENTED CANDIDATE]** |
| `LastReceiveTime` | `Method` | `static` | `Single LastReceiveTime(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `LastReceiveTime` | `Method` | `static` | `Single LastReceiveTime(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `LastSendTime` | `Method` | `static` | `Single LastSendTime(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `LastSendTime` | `Method` | `static` | `Single LastSendTime(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `ReceiveInterval` | `Method` | `static` | `Single ReceiveInterval(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `ReceiveInterval` | `Method` | `static` | `Single ReceiveInterval(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `ReliableEventsInOutboundQueue` | `Method` | `static` | `Int32 ReliableEventsInOutboundQueue(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `ReliableEventsInOutboundQueue` | `Method` | `static` | `Int32 ReliableEventsInOutboundQueue(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `RoundTripTime` | `Property` | `static` | `Int32 RoundTripTime` | **[UNDOCUMENTED CANDIDATE]** |
| `RoundTripVariance` | `Property` | `static` | `Single RoundTripVariance` | Official |
| `Size` | `Method` | `static` | `Int32 Size(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `Size` | `Method` | `static` | `Int32 Size(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `Sleeping` | `Method` | `static` | `Boolean Sleeping(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `Sleeping` | `Method` | `static` | `Boolean Sleeping(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `Suffering` | `Property` | `static` | `Single Suffering` | Official |
| `ThroughputPercentage` | `Property` | `static` | `Single ThroughputPercentage` | **[UNDOCUMENTED CANDIDATE]** |
| `TimeInRoom` | `Property` | `static` | `Single TimeInRoom` | **[UNDOCUMENTED CANDIDATE]** |
| `TotalBytes` | `Method` | `static` | `Int32 TotalBytes(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `TotalBytes` | `Method` | `static` | `Int32 TotalBytes(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `UpdateInterval` | `Method` | `static` | `Single UpdateInterval(GameObject gameObject)` | **[UNDOCUMENTED CANDIDATE]** |
| `UpdateInterval` | `Method` | `static` | `Single UpdateInterval(VRCPlayerApi player)` | **[UNDOCUMENTED CANDIDATE]** |
| `_BytesInAverage` | `Field` | `static` | `Func`1 _BytesInAverage` | **[UNDOCUMENTED CANDIDATE]** |
| `_BytesInMax` | `Field` | `static` | `Func`1 _BytesInMax` | **[UNDOCUMENTED CANDIDATE]** |
| `_BytesOutAverage` | `Field` | `static` | `Func`1 _BytesOutAverage` | **[UNDOCUMENTED CANDIDATE]** |
| `_BytesOutMax` | `Field` | `static` | `Func`1 _BytesOutMax` | **[UNDOCUMENTED CANDIDATE]** |
| `_BytesPerSecondAverage` | `Field` | `static` | `Func`2 _BytesPerSecondAverage` | **[UNDOCUMENTED CANDIDATE]** |
| `_FinalDelay` | `Field` | `static` | `Func`2 _FinalDelay` | **[UNDOCUMENTED CANDIDATE]** |
| `_Group` | `Field` | `static` | `Func`2 _Group` | **[UNDOCUMENTED CANDIDATE]** |
| `_GroupDelay` | `Field` | `static` | `Func`2 _GroupDelay` | **[UNDOCUMENTED CANDIDATE]** |
| `_HitchesPerNetworkTick` | `Field` | `static` | `Func`1 _HitchesPerNetworkTick` | **[UNDOCUMENTED CANDIDATE]** |
| `_LastReceiveTime` | `Field` | `static` | `Func`2 _LastReceiveTime` | **[UNDOCUMENTED CANDIDATE]** |
| `_LastSendTime` | `Field` | `static` | `Func`2 _LastSendTime` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerBytesPerSecondAverage` | `Field` | `static` | `Func`2 _PlayerBytesPerSecondAverage` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerFinalDelay` | `Field` | `static` | `Func`2 _PlayerFinalDelay` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerGroup` | `Field` | `static` | `Func`2 _PlayerGroup` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerGroupDelay` | `Field` | `static` | `Func`2 _PlayerGroupDelay` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerLastReceiveTime` | `Field` | `static` | `Func`2 _PlayerLastReceiveTime` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerLastSendTime` | `Field` | `static` | `Func`2 _PlayerLastSendTime` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerReceiveInterval` | `Field` | `static` | `Func`2 _PlayerReceiveInterval` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerReliableEventsInOutboundQueue` | `Field` | `static` | `Func`2 _PlayerReliableEventsInOutboundQueue` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerSize` | `Field` | `static` | `Func`2 _PlayerSize` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerSleeping` | `Field` | `static` | `Func`2 _PlayerSleeping` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerTotalBytes` | `Field` | `static` | `Func`2 _PlayerTotalBytes` | **[UNDOCUMENTED CANDIDATE]** |
| `_PlayerUpdateInterval` | `Field` | `static` | `Func`2 _PlayerUpdateInterval` | **[UNDOCUMENTED CANDIDATE]** |
| `_ReceiveInterval` | `Field` | `static` | `Func`2 _ReceiveInterval` | **[UNDOCUMENTED CANDIDATE]** |
| `_ReliableEventsInOutboundQueue` | `Field` | `static` | `Func`2 _ReliableEventsInOutboundQueue` | **[UNDOCUMENTED CANDIDATE]** |
| `_RoundTripTime` | `Field` | `static` | `Func`1 _RoundTripTime` | **[UNDOCUMENTED CANDIDATE]** |
| `_RoundTripVariance` | `Field` | `static` | `Func`1 _RoundTripVariance` | **[UNDOCUMENTED CANDIDATE]** |
| `_Size` | `Field` | `static` | `Func`2 _Size` | **[UNDOCUMENTED CANDIDATE]** |
| `_Sleeping` | `Field` | `static` | `Func`2 _Sleeping` | **[UNDOCUMENTED CANDIDATE]** |
| `_Suffering` | `Field` | `static` | `Func`1 _Suffering` | **[UNDOCUMENTED CANDIDATE]** |
| `_ThroughputPercentage` | `Field` | `static` | `Func`1 _ThroughputPercentage` | **[UNDOCUMENTED CANDIDATE]** |
| `_TimeInRoom` | `Field` | `static` | `Func`1 _TimeInRoom` | **[UNDOCUMENTED CANDIDATE]** |
| `_TotalBytes` | `Field` | `static` | `Func`2 _TotalBytes` | **[UNDOCUMENTED CANDIDATE]** |
| `_UpdateInterval` | `Field` | `static` | `Func`2 _UpdateInterval` | **[UNDOCUMENTED CANDIDATE]** |

## `VRC.SDKBase.Networking`

- **Assembly**: `VRCSDKBase`
- **BaseType**: `System.Object`

| Member | Kind | Scope | Signature | Audit Note |
| :--- | :--- | :--- | :--- | :--- |
| `CalculateServerDeltaTime` | `Method` | `static` | `Double CalculateServerDeltaTime(Double timeInSeconds, Double previousTimeInSeconds)` |  |
| `DecodeParameters` | `Method` | `static` | `Object[] DecodeParameters(Byte[] encodedData)` |  |
| `Destroy` | `Method` | `static` | `Void Destroy(GameObject obj)` |  |
| `EncodeParameters` | `Method` | `static` | `Byte[] EncodeParameters(Object[] parameters)` |  |
| `FindComponentInPlayerObjects` | `Method` | `static` | `Component FindComponentInPlayerObjects(VRCPlayerApi target, Component referenceComponent)` |  |
| `GetEventDispatcher` | `Method` | `static` | `VRC_EventDispatcher GetEventDispatcher()` |  |
| `GetNetworkDateTime` | `Method` | `static` | `DateTime GetNetworkDateTime()` |  |
| `GetOwner` | `Method` | `static` | `VRCPlayerApi GetOwner(GameObject obj)` |  |
| `GetPlayerDataStorageLimit` | `Method` | `static` | `Int32 GetPlayerDataStorageLimit()` |  |
| `GetPlayerDataStorageUsage` | `Method` | `static` | `Int32 GetPlayerDataStorageUsage(VRCPlayerApi target)` |  |
| `GetPlayerObjectStorageLimit` | `Method` | `static` | `Int32 GetPlayerObjectStorageLimit()` |  |
| `GetPlayerObjectStorageUsage` | `Method` | `static` | `Int32 GetPlayerObjectStorageUsage(VRCPlayerApi target)` |  |
| `GetPlayerObjects` | `Method` | `static` | `GameObject[] GetPlayerObjects(VRCPlayerApi target)` |  |
| `GetServerTimeInMilliseconds` | `Method` | `static` | `Int32 GetServerTimeInMilliseconds()` |  |
| `GetServerTimeInSeconds` | `Method` | `static` | `Double GetServerTimeInSeconds()` |  |
| `GetUniqueName` | `Method` | `static` | `String GetUniqueName(GameObject obj)` |  |
| `GoToRoom` | `Method` | `static` | `Boolean GoToRoom(String roomID)` |  |
| `InstanceOwner` | `Property` | `static` | `VRCPlayerApi InstanceOwner` |  |
| `Instantiate` | `Method` | `static` | `GameObject Instantiate(VrcBroadcastType broadcast, String prefabPathOrDynamicPrefabName, Vector3 position, Quaternion rotation)` |  |
| `IsClogged` | `Property` | `static` | `Boolean IsClogged` |  |
| `IsInstanceOwner` | `Property` | `static` | `Boolean IsInstanceOwner` |  |
| `IsMaster` | `Property` | `static` | `Boolean IsMaster` |  |
| `IsNetworkSettled` | `Property` | `static` | `Boolean IsNetworkSettled` |  |
| `IsObjectReady` | `Method` | `static` | `Boolean IsObjectReady(GameObject obj)` |  |
| `IsOwner` | `Method` | `static` | `Boolean IsOwner(GameObject obj)` |  |
| `IsOwner` | `Method` | `static` | `Boolean IsOwner(VRCPlayerApi player, GameObject obj)` |  |
| `LocalPlayer` | `Property` | `static` | `VRCPlayerApi LocalPlayer` |  |
| `Master` | `Property` | `static` | `VRCPlayerApi Master` |  |
| `RPC` | `Method` | `static` | `Void RPC(Destination targetClients, GameObject targetObject, String methodName, Object[] parameters)` |  |
| `RPC` | `Method` | `static` | `Void RPC(VRCPlayerApi targetPlayer, GameObject targetObject, String methodName, Object[] parameters)` |  |
| `RequestStorageUsageUpdate` | `Method` | `static` | `Void RequestStorageUsageUpdate()` |  |
| `SafeStartCoroutine` | `Method` | `static` | `Coroutine SafeStartCoroutine(IEnumerator target)` |  |
| `SceneEventHandler` | `Property` | `static` | `VRC_EventHandler SceneEventHandler` |  |
| `SetOwner` | `Method` | `static` | `Void SetOwner(VRCPlayerApi player, GameObject obj)` |  |
| `SimulationTime` | `Method` | `static` | `Single SimulationTime(GameObject target)` |  |
| `SimulationTime` | `Method` | `static` | `Single SimulationTime(VRCPlayerApi target)` |  |
| `SyncType` | `NestedType` | `instance` | `SyncType` |  |
| `_CalculateServerDeltaTime` | `Field` | `static` | `Func`3 _CalculateServerDeltaTime` |  |
| `_Destroy` | `Field` | `static` | `Action`1 _Destroy` |  |
| `_FindComponentInPlayerObjects` | `Field` | `static` | `Func`3 _FindComponentInPlayerObjects` |  |
| `_GetEventDispatcher` | `Field` | `static` | `Func`1 _GetEventDispatcher` |  |
| `_GetInstanceOwner` | `Field` | `static` | `Func`1 _GetInstanceOwner` |  |
| `_GetMaster` | `Field` | `static` | `Func`1 _GetMaster` |  |
| `_GetNetworkDateTime` | `Field` | `static` | `Func`1 _GetNetworkDateTime` |  |
| `_GetOwner` | `Field` | `static` | `Func`2 _GetOwner` |  |
| `_GetPlayerDataStorageLimit` | `Field` | `static` | `Func`1 _GetPlayerDataStorageLimit` |  |
| `_GetPlayerDataStorageUsage` | `Field` | `static` | `Func`2 _GetPlayerDataStorageUsage` |  |
| `_GetPlayerObjectStorageLimit` | `Field` | `static` | `Func`1 _GetPlayerObjectStorageLimit` |  |
| `_GetPlayerObjectStorageUsage` | `Field` | `static` | `Func`2 _GetPlayerObjectStorageUsage` |  |
| `_GetPlayerPersistence` | `Field` | `static` | `Func`2 _GetPlayerPersistence` |  |
| `_GetServerTimeInMilliseconds` | `Field` | `static` | `Func`1 _GetServerTimeInMilliseconds` |  |
| `_GetServerTimeInSeconds` | `Field` | `static` | `Func`1 _GetServerTimeInSeconds` |  |
| `_GetSimulationTime` | `Field` | `static` | `Func`2 _GetSimulationTime` |  |
| `_GetUniqueName` | `Field` | `static` | `Func`2 _GetUniqueName` |  |
| `_GoToRoom` | `Field` | `static` | `Func`2 _GoToRoom` |  |
| `_Instantiate` | `Field` | `static` | `Func`5 _Instantiate` |  |
| `_IsInstanceOwner` | `Field` | `static` | `Func`1 _IsInstanceOwner` |  |
| `_IsMaster` | `Field` | `static` | `Func`1 _IsMaster` |  |
| `_IsNetworkSettled` | `Field` | `static` | `Func`1 _IsNetworkSettled` |  |
| `_IsObjectReady` | `Field` | `static` | `Func`2 _IsObjectReady` |  |
| `_IsOwner` | `Field` | `static` | `Func`3 _IsOwner` |  |
| `_IsSuffering` | `Field` | `static` | `Func`1 _IsSuffering` |  |
| `_LocalPlayer` | `Field` | `static` | `Func`1 _LocalPlayer` |  |
| `_ParameterDecoder` | `Field` | `static` | `Func`2 _ParameterDecoder` |  |
| `_ParameterEncoder` | `Field` | `static` | `Func`2 _ParameterEncoder` |  |
| `_RPC` | `Field` | `static` | `Action`4 _RPC` |  |
| `_RPCtoPlayer` | `Field` | `static` | `Action`4 _RPCtoPlayer` |  |
| `_RequestStorageUsageUpdate` | `Field` | `static` | `Action _RequestStorageUsageUpdate` |  |
| `_SafeStartCoroutine` | `Field` | `static` | `Func`2 _SafeStartCoroutine` |  |
| `_SceneEventHandler` | `Field` | `static` | `Func`1 _SceneEventHandler` |  |
| `_SetOwner` | `Field` | `static` | `Action`2 _SetOwner` |  |

## `VRC.SDKBase.VRCPlayerApi`

- **Assembly**: `VRCSDKBase`
- **BaseType**: `System.Object`

| Member | Kind | Scope | Signature | Audit Note |
| :--- | :--- | :--- | :--- | :--- |
| `.ctor` | `Constructor` | `instance` | `.ctor` |  |
| `Action`5` | `NestedType` | `instance` | `Action`5` |  |
| `AddToList` | `Method` | `instance` | `Void AddToList()` |  |
| `AllPlayers` | `Property` | `static` | `List`1 AllPlayers` |  |
| `BoolDelegate` | `NestedType` | `instance` | `BoolDelegate` |  |
| `ClaimNetworkControl` | `Field` | `static` | `ClaimNetworkControlDelegate ClaimNetworkControl` |  |
| `ClaimNetworkControlDelegate` | `NestedType` | `instance` | `ClaimNetworkControlDelegate` |  |
| `ClearInvisible` | `Method` | `instance` | `Void ClearInvisible()` |  |
| `ClearPlayerTags` | `Method` | `instance` | `Void ClearPlayerTags()` |  |
| `ClearSilence` | `Method` | `instance` | `Void ClearSilence()` |  |
| `CombatGetCurrentHitpoints` | `Method` | `instance` | `Single CombatGetCurrentHitpoints()` |  |
| `CombatGetDestructible` | `Method` | `instance` | `IVRC_Destructible CombatGetDestructible()` |  |
| `CombatSetCurrentHitpoints` | `Method` | `instance` | `Void CombatSetCurrentHitpoints(Single hp)` |  |
| `CombatSetDamageGraphic` | `Method` | `instance` | `Void CombatSetDamageGraphic(GameObject prefab)` |  |
| `CombatSetMaxHitpoints` | `Method` | `instance` | `Void CombatSetMaxHitpoints(Single maxHp)` |  |
| `CombatSetRespawn` | `Method` | `instance` | `Void CombatSetRespawn(Boolean respawnOnDeath, Single respawnTimer, Transform respawnLocation)` |  |
| `CombatSetup` | `Method` | `instance` | `Void CombatSetup()` |  |
| `EnablePickups` | `Method` | `instance` | `Void EnablePickups(Boolean enable)` |  |
| `FindComponentInPlayerObjects` | `Method` | `instance` | `Component FindComponentInPlayerObjects(Component referenceComponent)` |  |
| `GetAvailableLanguages` | `Method` | `static` | `String[] GetAvailableLanguages()` |  |
| `GetAvatarEyeHeightAsMeters` | `Method` | `instance` | `Single GetAvatarEyeHeightAsMeters()` |  |
| `GetAvatarEyeHeightMaximumAsMeters` | `Method` | `instance` | `Single GetAvatarEyeHeightMaximumAsMeters()` |  |
| `GetAvatarEyeHeightMinimumAsMeters` | `Method` | `instance` | `Single GetAvatarEyeHeightMinimumAsMeters()` |  |
| `GetBonePosition` | `Method` | `instance` | `Vector3 GetBonePosition(HumanBodyBones tt)` |  |
| `GetBoneRotation` | `Method` | `instance` | `Quaternion GetBoneRotation(HumanBodyBones tt)` |  |
| `GetBoneTransform` | `Method` | `instance` | `Transform GetBoneTransform(HumanBodyBones tt)` |  |
| `GetCurrentLanguage` | `Method` | `static` | `String GetCurrentLanguage()` |  |
| `GetDrone` | `Method` | `instance` | `VRCDroneApi GetDrone()` |  |
| `GetDroneDelegate` | `NestedType` | `instance` | `GetDroneDelegate` |  |
| `GetGravityStrength` | `Method` | `instance` | `Single GetGravityStrength()` |  |
| `GetJumpImpulse` | `Method` | `instance` | `Single GetJumpImpulse()` |  |
| `GetLookRay` | `Field` | `static` | `GetLookRayDelegate GetLookRay` |  |
| `GetLookRayDelegate` | `NestedType` | `instance` | `GetLookRayDelegate` |  |
| `GetManualAvatarScalingAllowed` | `Method` | `instance` | `Boolean GetManualAvatarScalingAllowed()` |  |
| `GetPickupInHand` | `Method` | `instance` | `VRC_Pickup GetPickupInHand(PickupHand hand)` |  |
| `GetPlayerByGameObject` | `Method` | `static` | `VRCPlayerApi GetPlayerByGameObject(GameObject playerGameObject)` |  |
| `GetPlayerById` | `Method` | `static` | `VRCPlayerApi GetPlayerById(Int32 playerId)` |  |
| `GetPlayerCount` | `Method` | `static` | `Int32 GetPlayerCount()` |  |
| `GetPlayerId` | `Method` | `static` | `Int32 GetPlayerId(VRCPlayerApi player)` |  |
| `GetPlayerObjects` | `Method` | `instance` | `GameObject[] GetPlayerObjects()` |  |
| `GetPlayerTag` | `Method` | `instance` | `String GetPlayerTag(String tagName)` |  |
| `GetPlayers` | `Method` | `static` | `VRCPlayerApi[] GetPlayers()` |  |
| `GetPlayers` | `Method` | `static` | `VRCPlayerApi[] GetPlayers(VRCPlayerApi[] players)` |  |
| `GetPlayersWithTag` | `Method` | `instance` | `List`1 GetPlayersWithTag(String tagName, String tagValue)` |  |
| `GetPosition` | `Method` | `instance` | `Vector3 GetPosition()` |  |
| `GetRotation` | `Method` | `instance` | `Quaternion GetRotation()` |  |
| `GetRunSpeed` | `Method` | `instance` | `Single GetRunSpeed()` |  |
| `GetStrafeSpeed` | `Method` | `instance` | `Single GetStrafeSpeed()` |  |
| `GetTrackingData` | `Method` | `instance` | `TrackingData GetTrackingData(TrackingDataType tt)` |  |
| `GetVelocity` | `Method` | `instance` | `Vector3 GetVelocity()` |  |
| `GetVoiceDistanceFar` | `Method` | `instance` | `Single GetVoiceDistanceFar()` |  |
| `GetVoiceDistanceNear` | `Method` | `instance` | `Single GetVoiceDistanceNear()` |  |
| `GetVoiceGain` | `Method` | `instance` | `Single GetVoiceGain()` |  |
| `GetVoiceLowpass` | `Method` | `instance` | `Boolean GetVoiceLowpass()` |  |
| `GetVoiceVolumetricRadius` | `Method` | `instance` | `Single GetVoiceVolumetricRadius()` |  |
| `GetWalkSpeed` | `Method` | `instance` | `Single GetWalkSpeed()` |  |
| `Immobilize` | `Method` | `instance` | `Void Immobilize(Boolean immobile)` |  |
| `IsGrounded` | `Field` | `static` | `BoolDelegate IsGrounded` |  |
| `IsOwner` | `Method` | `instance` | `Boolean IsOwner(GameObject obj)` |  |
| `IsPlayerGrounded` | `Method` | `instance` | `Boolean IsPlayerGrounded()` |  |
| `IsUserInVR` | `Method` | `instance` | `Boolean IsUserInVR()` |  |
| `IsValid` | `Method` | `instance` | `Boolean IsValid()` |  |
| `PlayHapticEventInHand` | `Method` | `instance` | `Void PlayHapticEventInHand(PickupHand hand, Single duration, Single amplitude, Single frequency)` |  |
| `PopAnimations` | `Method` | `instance` | `Void PopAnimations()` |  |
| `PushAnimations` | `Method` | `instance` | `Void PushAnimations(RuntimeAnimatorController animations)` |  |
| `RemoveFromList` | `Method` | `instance` | `Void RemoveFromList()` |  |
| `Respawn` | `Method` | `instance` | `Void Respawn()` |  |
| `Respawn` | `Method` | `instance` | `Void Respawn(Int32 spawnsIndex)` |  |
| `RestoreNamePlateColor` | `Method` | `instance` | `Void RestoreNamePlateColor()` |  |
| `RestoreNamePlateVisibility` | `Method` | `instance` | `Void RestoreNamePlateVisibility()` |  |
| `SetAnimatorBool` | `Field` | `static` | `SetAnimatorBoolDelegate SetAnimatorBool` |  |
| `SetAnimatorBoolDelegate` | `NestedType` | `instance` | `SetAnimatorBoolDelegate` |  |
| `SetAvatarAudioCustomCurve` | `Method` | `instance` | `Void SetAvatarAudioCustomCurve(Boolean allow)` |  |
| `SetAvatarAudioFarRadius` | `Method` | `instance` | `Void SetAvatarAudioFarRadius(Single distance)` |  |
| `SetAvatarAudioForceSpatial` | `Method` | `instance` | `Void SetAvatarAudioForceSpatial(Boolean force)` |  |
| `SetAvatarAudioGain` | `Method` | `instance` | `Void SetAvatarAudioGain(Single gain)` |  |
| `SetAvatarAudioNearRadius` | `Method` | `instance` | `Void SetAvatarAudioNearRadius(Single distance)` |  |
| `SetAvatarAudioVolumetricRadius` | `Method` | `instance` | `Void SetAvatarAudioVolumetricRadius(Single radius)` |  |
| `SetAvatarEyeHeightByMeters` | `Method` | `instance` | `Void SetAvatarEyeHeightByMeters(Single scaleMeters)` |  |
| `SetAvatarEyeHeightByMultiplier` | `Method` | `instance` | `Void SetAvatarEyeHeightByMultiplier(Single scaleMultiplier)` |  |
| `SetAvatarEyeHeightMaximumByMeters` | `Method` | `instance` | `Void SetAvatarEyeHeightMaximumByMeters(Single scaleMeters)` |  |
| `SetAvatarEyeHeightMinimumByMeters` | `Method` | `instance` | `Void SetAvatarEyeHeightMinimumByMeters(Single scaleMeters)` |  |
| `SetGravityStrength` | `Method` | `instance` | `Void SetGravityStrength(Single strength)` |  |
| `SetInvisibleToTagged` | `Method` | `instance` | `Void SetInvisibleToTagged(Boolean invisible, String tagName, String tagValue)` |  |
| `SetInvisibleToUntagged` | `Method` | `instance` | `Void SetInvisibleToUntagged(Boolean invisible, String tagName, String tagValue)` |  |
| `SetJumpImpulse` | `Method` | `instance` | `Void SetJumpImpulse(Single impulse)` |  |
| `SetManualAvatarScalingAllowed` | `Method` | `instance` | `Void SetManualAvatarScalingAllowed(Boolean enabled)` |  |
| `SetNamePlateColor` | `Method` | `instance` | `Void SetNamePlateColor(Color col)` |  |
| `SetNamePlateVisibility` | `Method` | `instance` | `Void SetNamePlateVisibility(Boolean flag)` |  |
| `SetPickupInHand` | `Method` | `instance` | `Void SetPickupInHand(VRC_Pickup pickup, PickupHand hand)` |  |
| `SetPlayerTag` | `Method` | `instance` | `Void SetPlayerTag(String tagName, String tagValue)` |  |
| `SetRunSpeed` | `Method` | `instance` | `Void SetRunSpeed(Single speed)` |  |
| `SetSilencedToTagged` | `Method` | `instance` | `Void SetSilencedToTagged(Int32 level, String tagName, String tagValue)` |  |
| `SetSilencedToUntagged` | `Method` | `instance` | `Void SetSilencedToUntagged(Int32 level, String tagName, String tagValue)` |  |
| `SetStrafeSpeed` | `Method` | `instance` | `Void SetStrafeSpeed(Single speed)` |  |
| `SetVelocity` | `Method` | `instance` | `Void SetVelocity(Vector3 velocity)` |  |
| `SetVoiceDistanceFar` | `Method` | `instance` | `Void SetVoiceDistanceFar(Single far)` |  |
| `SetVoiceDistanceNear` | `Method` | `instance` | `Void SetVoiceDistanceNear(Single near)` |  |
| `SetVoiceGain` | `Method` | `instance` | `Void SetVoiceGain(Single gain)` |  |
| `SetVoiceLowpass` | `Method` | `instance` | `Void SetVoiceLowpass(Boolean enabled)` |  |
| `SetVoiceVolumetricRadius` | `Method` | `instance` | `Void SetVoiceVolumetricRadius(Single radius)` |  |
| `SetWalkSpeed` | `Method` | `instance` | `Void SetWalkSpeed(Single speed)` |  |
| `TakeOwnership` | `Method` | `instance` | `Void TakeOwnership(GameObject obj)` |  |
| `TeleportTo` | `Method` | `instance` | `Void TeleportTo(Vector3 teleportPos, Quaternion teleportRot)` |  |
| `TeleportTo` | `Method` | `instance` | `Void TeleportTo(Vector3 teleportPos, Quaternion teleportRot, SpawnOrientation teleportOrientation)` |  |
| `TeleportTo` | `Method` | `instance` | `Void TeleportTo(Vector3 teleportPos, Quaternion teleportRot, SpawnOrientation teleportOrientation, Boolean lerpOnRemote)` |  |
| `TrackingData` | `NestedType` | `instance` | `TrackingData` |  |
| `TrackingDataType` | `NestedType` | `instance` | `TrackingDataType` |  |
| `UseAttachedStation` | `Method` | `instance` | `Void UseAttachedStation()` |  |
| `UseLegacyLocomotion` | `Method` | `instance` | `Void UseLegacyLocomotion()` |  |
| `_ClearInvisible` | `Field` | `static` | `Action`1 _ClearInvisible` |  |
| `_ClearPlayerTags` | `Field` | `static` | `Action`1 _ClearPlayerTags` |  |
| `_ClearSilence` | `Field` | `static` | `Action`1 _ClearSilence` |  |
| `_CombatGetCurrentHitpoints` | `Field` | `static` | `Func`2 _CombatGetCurrentHitpoints` |  |
| `_CombatGetDestructible` | `Field` | `static` | `Func`2 _CombatGetDestructible` |  |
| `_CombatSetCurrentHitpoints` | `Field` | `static` | `Action`2 _CombatSetCurrentHitpoints` |  |
| `_CombatSetDamageGraphic` | `Field` | `static` | `Action`2 _CombatSetDamageGraphic` |  |
| `_CombatSetMaxHitpoints` | `Field` | `static` | `Action`2 _CombatSetMaxHitpoints` |  |
| `_CombatSetRespawn` | `Field` | `static` | `Action`4 _CombatSetRespawn` |  |
| `_CombatSetup` | `Field` | `static` | `Action`1 _CombatSetup` |  |
| `_EnablePickups` | `Field` | `static` | `Action`2 _EnablePickups` |  |
| `_GetAvailableLanguages` | `Field` | `static` | `Func`1 _GetAvailableLanguages` |  |
| `_GetAvatarEyeHeightAsMeters` | `Field` | `static` | `Func`2 _GetAvatarEyeHeightAsMeters` |  |
| `_GetAvatarEyeHeightMaximumAsMeters` | `Field` | `static` | `Func`2 _GetAvatarEyeHeightMaximumAsMeters` |  |
| `_GetAvatarEyeHeightMinimumAsMeters` | `Field` | `static` | `Func`2 _GetAvatarEyeHeightMinimumAsMeters` |  |
| `_GetBonePosition` | `Field` | `static` | `Func`3 _GetBonePosition` |  |
| `_GetBoneRotation` | `Field` | `static` | `Func`3 _GetBoneRotation` |  |
| `_GetBoneTransform` | `Field` | `static` | `Func`3 _GetBoneTransform` |  |
| `_GetCurrentLanguage` | `Field` | `static` | `Func`1 _GetCurrentLanguage` |  |
| `_GetDroneApi` | `Field` | `static` | `GetDroneDelegate _GetDroneApi` |  |
| `_GetGravityStrength` | `Field` | `static` | `Func`2 _GetGravityStrength` |  |
| `_GetJumpImpulse` | `Field` | `static` | `Func`2 _GetJumpImpulse` |  |
| `_GetManualAvatarScalingAllowed` | `Field` | `static` | `Func`2 _GetManualAvatarScalingAllowed` |  |
| `_GetPickupInHand` | `Field` | `static` | `Func`3 _GetPickupInHand` |  |
| `_GetPlayerByGameObject` | `Field` | `static` | `Func`2 _GetPlayerByGameObject` |  |
| `_GetPlayerById` | `Field` | `static` | `Func`2 _GetPlayerById` |  |
| `_GetPlayerId` | `Field` | `static` | `Func`2 _GetPlayerId` |  |
| `_GetPlayerTag` | `Field` | `static` | `Func`3 _GetPlayerTag` |  |
| `_GetPlayersWithTag` | `Field` | `static` | `Func`3 _GetPlayersWithTag` |  |
| `_GetPosition` | `Field` | `static` | `Func`2 _GetPosition` |  |
| `_GetRotation` | `Field` | `static` | `Func`2 _GetRotation` |  |
| `_GetRunSpeed` | `Field` | `static` | `Func`2 _GetRunSpeed` |  |
| `_GetStrafeSpeed` | `Field` | `static` | `Func`2 _GetStrafeSpeed` |  |
| `_GetTrackingData` | `Field` | `static` | `Func`3 _GetTrackingData` |  |
| `_GetVelocity` | `Field` | `static` | `Func`2 _GetVelocity` |  |
| `_GetVoiceDistanceFar` | `Field` | `static` | `Func`2 _GetVoiceDistanceFar` |  |
| `_GetVoiceDistanceNear` | `Field` | `static` | `Func`2 _GetVoiceDistanceNear` |  |
| `_GetVoiceGain` | `Field` | `static` | `Func`2 _GetVoiceGain` |  |
| `_GetVoiceLowpass` | `Field` | `static` | `Func`2 _GetVoiceLowpass` |  |
| `_GetVoiceVolumetricRadius` | `Field` | `static` | `Func`2 _GetVoiceVolumetricRadius` |  |
| `_GetWalkSpeed` | `Field` | `static` | `Func`2 _GetWalkSpeed` |  |
| `_Immobilize` | `Field` | `static` | `Action`2 _Immobilize` |  |
| `_IsOwner` | `Field` | `static` | `Func`3 _IsOwner` |  |
| `_IsUserInVR` | `Field` | `static` | `Func`2 _IsUserInVR` |  |
| `_PlayHapticEventInHand` | `Field` | `static` | `Action`5 _PlayHapticEventInHand` |  |
| `_PopAnimations` | `Field` | `static` | `Action`1 _PopAnimations` |  |
| `_PushAnimations` | `Field` | `static` | `Action`2 _PushAnimations` |  |
| `_Respawn` | `Field` | `static` | `Action`1 _Respawn` |  |
| `_RespawnWithIndex` | `Field` | `static` | `Action`2 _RespawnWithIndex` |  |
| `_RestoreNamePlateColor` | `Field` | `static` | `Action`1 _RestoreNamePlateColor` |  |
| `_RestoreNamePlateVisibility` | `Field` | `static` | `Action`1 _RestoreNamePlateVisibility` |  |
| `_SetAvatarAudioCustomCurve` | `Field` | `static` | `Action`2 _SetAvatarAudioCustomCurve` |  |
| `_SetAvatarAudioFarRadius` | `Field` | `static` | `Action`2 _SetAvatarAudioFarRadius` |  |
| `_SetAvatarAudioForceSpatial` | `Field` | `static` | `Action`2 _SetAvatarAudioForceSpatial` |  |
| `_SetAvatarAudioGain` | `Field` | `static` | `Action`2 _SetAvatarAudioGain` |  |
| `_SetAvatarAudioNearRadius` | `Field` | `static` | `Action`2 _SetAvatarAudioNearRadius` |  |
| `_SetAvatarAudioVolumetricRadius` | `Field` | `static` | `Action`2 _SetAvatarAudioVolumetricRadius` |  |
| `_SetAvatarEyeHeightByMeters` | `Field` | `static` | `Action`2 _SetAvatarEyeHeightByMeters` |  |
| `_SetAvatarEyeHeightByMultiplier` | `Field` | `static` | `Action`2 _SetAvatarEyeHeightByMultiplier` |  |
| `_SetAvatarEyeHeightMaximumByMeters` | `Field` | `static` | `Action`2 _SetAvatarEyeHeightMaximumByMeters` |  |
| `_SetAvatarEyeHeightMinimumByMeters` | `Field` | `static` | `Action`2 _SetAvatarEyeHeightMinimumByMeters` |  |
| `_SetGravityStrength` | `Field` | `static` | `Action`2 _SetGravityStrength` |  |
| `_SetInvisibleToTagged` | `Field` | `static` | `Action`4 _SetInvisibleToTagged` |  |
| `_SetInvisibleToUntagged` | `Field` | `static` | `Action`4 _SetInvisibleToUntagged` |  |
| `_SetJumpImpulse` | `Field` | `static` | `Action`2 _SetJumpImpulse` |  |
| `_SetManualAvatarScalingAllowed` | `Field` | `static` | `Action`2 _SetManualAvatarScalingAllowed` |  |
| `_SetNamePlateColor` | `Field` | `static` | `Action`2 _SetNamePlateColor` |  |
| `_SetNamePlateVisibility` | `Field` | `static` | `Action`2 _SetNamePlateVisibility` |  |
| `_SetPlayerTag` | `Field` | `static` | `Action`3 _SetPlayerTag` |  |
| `_SetRunSpeed` | `Field` | `static` | `Action`2 _SetRunSpeed` |  |
| `_SetSilencedToTagged` | `Field` | `static` | `Action`4 _SetSilencedToTagged` |  |
| `_SetSilencedToUntagged` | `Field` | `static` | `Action`4 _SetSilencedToUntagged` |  |
| `_SetStrafeSpeed` | `Field` | `static` | `Action`2 _SetStrafeSpeed` |  |
| `_SetVelocity` | `Field` | `static` | `Action`2 _SetVelocity` |  |
| `_SetVoiceDistanceFar` | `Field` | `static` | `Action`2 _SetVoiceDistanceFar` |  |
| `_SetVoiceDistanceNear` | `Field` | `static` | `Action`2 _SetVoiceDistanceNear` |  |
| `_SetVoiceGain` | `Field` | `static` | `Action`2 _SetVoiceGain` |  |
| `_SetVoiceLowpass` | `Field` | `static` | `Action`2 _SetVoiceLowpass` |  |
| `_SetVoiceVolumetricRadius` | `Field` | `static` | `Action`2 _SetVoiceVolumetricRadius` |  |
| `_SetWalkSpeed` | `Field` | `static` | `Action`2 _SetWalkSpeed` |  |
| `_TakeOwnership` | `Field` | `static` | `Action`2 _TakeOwnership` |  |
| `_TeleportTo` | `Field` | `static` | `Action`3 _TeleportTo` |  |
| `_TeleportToOrientation` | `Field` | `static` | `Action`4 _TeleportToOrientation` |  |
| `_TeleportToOrientationLerp` | `Field` | `static` | `Action`5 _TeleportToOrientationLerp` |  |
| `_UseAttachedStation` | `Field` | `static` | `Action`1 _UseAttachedStation` |  |
| `_UseLegacyLocomotion` | `Field` | `static` | `Action`1 _UseLegacyLocomotion` |  |
| `_isInstanceOwnerDelegate` | `Field` | `static` | `Func`2 _isInstanceOwnerDelegate` |  |
| `_isMasterDelegate` | `Field` | `static` | `Func`2 _isMasterDelegate` |  |
| `_isModeratorDelegate` | `Field` | `static` | `Func`2 _isModeratorDelegate` |  |
| `_isSuperDelegate` | `Field` | `static` | `Func`2 _isSuperDelegate` |  |
| `_isSuspendedDelegate` | `Field` | `static` | `Func`2 _isSuspendedDelegate` |  |
| `_isVRCPlusDelegate` | `Field` | `static` | `Func`2 _isVRCPlusDelegate` |  |
| `displayName` | `Field` | `instance` | `String displayName` |  |
| `gameObject` | `Field` | `instance` | `GameObject gameObject` |  |
| `isInstanceOwner` | `Property` | `instance` | `Boolean isInstanceOwner` |  |
| `isLocal` | `Field` | `instance` | `Boolean isLocal` |  |
| `isMaster` | `Property` | `instance` | `Boolean isMaster` |  |
| `isModerator` | `Property` | `instance` | `Boolean isModerator` |  |
| `isSuper` | `Property` | `instance` | `Boolean isSuper` |  |
| `isSuspended` | `Property` | `instance` | `Boolean isSuspended` |  |
| `isVRCPlus` | `Property` | `instance` | `Boolean isVRCPlus` |  |
| `playerId` | `Property` | `instance` | `Int32 playerId` |  |
| `sPlayers` | `Field` | `static` | `List`1 sPlayers` |  |

## `VRC.SDK3.Video.Components.Base.BaseVRCVideoPlayer`

- **Assembly**: `VRCSDK3`
- **BaseType**: `UnityEngine.MonoBehaviour`

| Member | Kind | Scope | Signature | Audit Note |
| :--- | :--- | :--- | :--- | :--- |
| `EnableAutomaticResync` | `Field` | `instance` | `Boolean EnableAutomaticResync` |  |
| `GetDuration` | `Method` | `instance` | `Single GetDuration()` |  |
| `GetTime` | `Method` | `instance` | `Single GetTime()` |  |
| `InitializeBase` | `Property` | `static` | `Action`1 InitializeBase` |  |
| `IsPlaying` | `Property` | `instance` | `Boolean IsPlaying` |  |
| `IsReady` | `Property` | `instance` | `Boolean IsReady` |  |
| `LoadURL` | `Method` | `instance` | `Void LoadURL(VRCUrl url)` |  |
| `Loop` | `Property` | `instance` | `Boolean Loop` |  |
| `OnVideoEnd` | `Method` | `instance` | `Void OnVideoEnd()` |  |
| `OnVideoError` | `Method` | `instance` | `Void OnVideoError(VideoError videoError)` |  |
| `OnVideoLoop` | `Method` | `instance` | `Void OnVideoLoop()` |  |
| `OnVideoReady` | `Method` | `instance` | `Void OnVideoReady()` |  |
| `OnVideoStart` | `Method` | `instance` | `Void OnVideoStart()` |  |
| `Pause` | `Method` | `instance` | `Void Pause()` |  |
| `Play` | `Method` | `instance` | `Void Play()` |  |
| `PlayURL` | `Method` | `instance` | `Void PlayURL(VRCUrl url)` |  |
| `SetIndexMarker` | `Method` | `instance` | `Void SetIndexMarker()` |  |
| `SetIndexMarker` | `Method` | `instance` | `Void SetIndexMarker(Single desiredTime)` |  |
| `SetTime` | `Method` | `instance` | `Void SetTime(Single value)` |  |
| `Stop` | `Method` | `instance` | `Void Stop()` |  |
| `SyncIndexPosition` | `Property` | `instance` | `Single SyncIndexPosition` |  |
| `SyncIndexTimeSet` | `Property` | `instance` | `Single SyncIndexTimeSet` |  |
| `VideoHeight` | `Property` | `instance` | `Int32 VideoHeight` |  |
| `VideoWidth` | `Property` | `instance` | `Int32 VideoWidth` |  |

