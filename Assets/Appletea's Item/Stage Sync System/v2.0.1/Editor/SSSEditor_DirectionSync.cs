using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using UdonSharp;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public partial class StageSyncSystem_Editor
    {
        internal static void GetSyncedDirectionList(SerializedObject sssCoreSO, out List<DirectionObject> directionList)
        {
            directionList = new List<DirectionObject>();

            DirectionObject[] foundObjects = FindObjectsByType<DirectionObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            HashSet<DirectionObject> foundSet = new HashSet<DirectionObject>(foundObjects);
            HashSet<DirectionObject> addedSet = new HashSet<DirectionObject>();

            // 1. 既存の保存順序を優先して引き継ぐ
            if (sssCoreSO != null)
            {
                sssCoreSO.Update();
                SerializedProperty dirProp = sssCoreSO.FindProperty("_directions");
                if (dirProp != null)
                {
                    for (int i = 0; i < dirProp.arraySize; i++)
                    {
                        DirectionObject existing = dirProp.GetArrayElementAtIndex(i).objectReferenceValue as DirectionObject;
                        if (existing != null && foundSet.Contains(existing) && !addedSet.Contains(existing))
                        {
                            directionList.Add(existing);
                            addedSet.Add(existing);
                        }
                    }
                }
            }

            // 2. 新規追加された DirectionObject を収集（初回や複数同時追加時はHierarchy順で末尾に追加）
            List<DirectionObject> newObjects = new List<DirectionObject>();
            for (int i = 0; i < foundObjects.Length; i++)
            {
                DirectionObject candidate = foundObjects[i];
                if (candidate != null && !addedSet.Contains(candidate))
                {
                    newObjects.Add(candidate);
                    addedSet.Add(candidate);
                }
            }

            if (newObjects.Count > 0)
            {
                newObjects.Sort(CompareByHierarchyOrder);
                directionList.AddRange(newObjects);
            }
        }

        internal static int CompareByDirectionNameAsc(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            int cmp = string.Compare(x.directionName, y.directionName, StringComparison.Ordinal);
            return cmp != 0 ? cmp : CompareByHierarchyOrder(x, y);
        }

        internal static int CompareByDirectionNameDesc(DirectionObject x, DirectionObject y)
        {
            return -CompareByDirectionNameAsc(x, y);
        }

        internal static int CompareByGameObjectNameAsc(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            int cmp = string.Compare(x.gameObject.name, y.gameObject.name, StringComparison.Ordinal);
            return cmp != 0 ? cmp : CompareByHierarchyOrder(x, y);
        }

        internal static int CompareByGameObjectNameDesc(DirectionObject x, DirectionObject y)
        {
            return -CompareByGameObjectNameAsc(x, y);
        }

        internal static int CompareByHierarchyOrder(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            return CompareTransformHierarchy(x.transform, y.transform);
        }

        private static int CompareTransformHierarchy(Transform a, Transform b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            List<Transform> pathA = GetTransformPath(a);
            List<Transform> pathB = GetTransformPath(b);

            int minDepth = Mathf.Min(pathA.Count, pathB.Count);
            for (int i = 0; i < minDepth; i++)
            {
                if (pathA[i] != pathB[i])
                {
                    return pathA[i].GetSiblingIndex().CompareTo(pathB[i].GetSiblingIndex());
                }
            }

            return pathA.Count.CompareTo(pathB.Count);
        }

        private static List<Transform> GetTransformPath(Transform t)
        {
            List<Transform> path = new List<Transform>();
            Transform current = t;
            while (current != null)
            {
                path.Add(current);
                current = current.parent;
            }
            path.Reverse();
            return path;
        }

        internal static void ApplyDirectionOrder(
            DirectionController dirController,
            SerializedObject dirControllerSO,
            SSSCore sssCore,
            SerializedObject sssCoreSO,
            SSSUIController uiController,
            SerializedObject uiControllerSO,
            List<DirectionObject> directionList,
            SSSPerformerUIController performerUIController = null,
            SerializedObject performerUIControllerSO = null)
        {
            if (dirController == null || sssCore == null || directionList == null) return;

            if (performerUIController == null)
            {
                performerUIController = GetPerformerUIController(dirController);
            }
            if (performerUIController != null && performerUIControllerSO == null)
            {
                performerUIControllerSO = new SerializedObject(performerUIController);
            }

            List<GameObject> directionSWList = new List<GameObject>();
            Transform directorSWRoot = ResolveDirectionSWRoot(dirController.transform, uiControllerSO, _directionSWRootPath);
            if (directorSWRoot != null)
            {
                if (uiController != null)
                {
                    VRC.Udon.UdonBehaviour uiUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiController);
                    Transform baseBtnTransform = directorSWRoot.Find($"{_directionSW_BaseName}/Button");
                    if (uiUdon != null && baseBtnTransform != null)
                    {
                        Button baseBtn = baseBtnTransform.GetComponent<Button>();
                        if (baseBtn != null)
                        {
                            ConfigureDirectionSWTemplateButton(baseBtn, uiUdon, "OnButtonClicked");
                        }
                    }
                }

                directionSWList = SyncDirectionSW(directorSWRoot, _directionSW_BaseName, directionList);
                SettingDirection_UIController(uiControllerSO, directionSWList);
            }

            // ランタイム手動並び替えドロワー (ManualSortDrawer) の構築とアイテム生成・結線
            SetupRuntimeManualSorter(dirController, sssCore, uiController, uiControllerSO, directionList);

            // 演者用操作端末 (Performer Portable UI) 側の演出予約ボタン群も同期生成・結線
            List<GameObject> performerSWList = new List<GameObject>();
            Transform performerSWRoot = ResolveDirectionSWRoot(dirController.transform, performerUIControllerSO, _performerSWRootPath);
            if (performerSWRoot != null)
            {
                if (performerUIController != null)
                {
                    VRC.Udon.UdonBehaviour perfUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(performerUIController);
                    Transform perfBaseBtnTransform = performerSWRoot.Find($"{_directionSW_BaseName}/Button");
                    if (perfUdon != null && perfBaseBtnTransform != null)
                    {
                        Button perfBaseBtn = perfBaseBtnTransform.GetComponent<Button>();
                        if (perfBaseBtn != null)
                        {
                            ConfigureDirectionSWTemplateButton(perfBaseBtn, perfUdon, "OnButtonClicked");
                        }
                    }
                }

                performerSWList = SyncDirectionSW(performerSWRoot, _directionSW_BaseName, directionList);
                SettingDirection_UIController(performerUIControllerSO, performerSWList);
            }
            SettingDirection_Core(sssCoreSO, directionList);

            UdonSharpEditorUtility.CopyProxyToUdon(dirController);
            UdonSharpEditorUtility.CopyProxyToUdon(sssCore);
            EditorUtility.SetDirty(dirController);
            EditorUtility.SetDirty(sssCore);

            if (uiController != null)
            {
                UdonSharpEditorUtility.CopyProxyToUdon(uiController);
                EditorUtility.SetDirty(uiController);
            }

            if (performerUIController != null)
            {
                UdonSharpEditorUtility.CopyProxyToUdon(performerUIController);
                EditorUtility.SetDirty(performerUIController);
            }
        }


        internal static void DeleteDirectionSW(Transform DirectorSWRoot, string directionSW_BaseName)
        {
            if (DirectorSWRoot == null || IsBuildTime) return;
            for (int i = DirectorSWRoot.childCount - 1; 0 <= i; i--)
            {
                Transform item = DirectorSWRoot.GetChild(i);
                if (item.name == directionSW_BaseName)
                    continue;
                if (!PrefabUtility.IsPartOfPrefabInstance(item.gameObject))
                {
                    DestroyImmediate(item.gameObject);
                }
                else
                {
                    item.gameObject.SetActive(false);
                }
            }
        }

        internal static List<GameObject> GenerateDirectionSW(Transform DirectorSWRoot, string directionSW_BaseName, List<DirectionObject> directionList)
        {
            return SyncDirectionSW(DirectorSWRoot, directionSW_BaseName, directionList);
        }


        internal static void SettingDirection_UIController(SerializedObject targetUIControllerSO, in List<GameObject> directionSWList)
        {
            if (targetUIControllerSO == null || directionSWList == null) return;
            targetUIControllerSO.Update();
            SerializedProperty DirectionSWs = targetUIControllerSO.FindProperty("_directionSWs");
            if (DirectionSWs == null) return;

            DirectionSWs.arraySize = directionSWList.Count;

            for (int i = 0; i < directionSWList.Count; i++)
            {
                SerializedProperty element = DirectionSWs.GetArrayElementAtIndex(i);
                Transform btnTrans = directionSWList[i] != null ? directionSWList[i].transform.Find("Button") : null;
                element.objectReferenceValue = btnTrans != null
                    ? btnTrans.GetComponent<Button>()
                    : (directionSWList[i] != null ? directionSWList[i].GetComponentInChildren<Button>(true) : null);
            }
            targetUIControllerSO.ApplyModifiedProperties();
        }

        internal static void SettingDirection_Core(SerializedObject Core, in List<DirectionObject> directionList)
        {
            if (Core == null) return;
            Core.Update();
            SerializedProperty Directions = Core.FindProperty("_directions");

            if (directionList == null)
            {
                Directions.arraySize = 0;
                Core.ApplyModifiedProperties();
                return;
            }
            Directions.arraySize = directionList.Count;

            for (int i = 0; i < directionList.Count; i++)
            {
                SerializedProperty element = Directions.GetArrayElementAtIndex(i);
                element.objectReferenceValue = directionList[i];
            }
            Core.ApplyModifiedProperties();
        }

    }
}
