using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public static class DirectionListSync
    {
        private const string _directionSWRootPath = "UI/Canvas/Panel/Playlist Menu/Scroll View/Scroll View/Viewport/Content";
        private const string _performerSWRootPath = "Performer Portable UI/Canvas/Panel/StandbyPanel/Scroll View/Viewport/Content";
        private const string _directionSW_BaseName = "DirectionSW";

        public static void GetSyncedDirectionList(SerializedObject sssCoreSO, out List<DirectionObject> directionList)
        {
            directionList = new List<DirectionObject>();
            DirectionObject[] foundObjects = UnityEngine.Object.FindObjectsByType<DirectionObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            HashSet<DirectionObject> foundSet = new HashSet<DirectionObject>(foundObjects);
            HashSet<DirectionObject> addedSet = new HashSet<DirectionObject>();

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

        public static int CompareByDirectionNameAsc(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            int cmp = string.Compare(x.directionName, y.directionName, StringComparison.Ordinal);
            return cmp != 0 ? cmp : CompareByHierarchyOrder(x, y);
        }

        public static int CompareByDirectionNameDesc(DirectionObject x, DirectionObject y) => -CompareByDirectionNameAsc(x, y);

        public static int CompareByGameObjectNameAsc(DirectionObject x, DirectionObject y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return 1;
            if (y == null) return -1;
            int cmp = string.Compare(x.gameObject.name, y.gameObject.name, StringComparison.Ordinal);
            return cmp != 0 ? cmp : CompareByHierarchyOrder(x, y);
        }

        public static int CompareByGameObjectNameDesc(DirectionObject x, DirectionObject y) => -CompareByGameObjectNameAsc(x, y);

        public static int CompareByHierarchyOrder(DirectionObject x, DirectionObject y)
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

        public static void ApplyDirectionOrder(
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

            if (performerUIController == null) performerUIController = DirectionControllerEditor.GetPerformerUIController(dirController);
            if (performerUIController != null && performerUIControllerSO == null) performerUIControllerSO = new SerializedObject(performerUIController);

            Transform directorSWRoot = SerializedAssignUtility.ResolveDirectionSWRoot(dirController.transform, uiControllerSO, _directionSWRootPath);
            if (directorSWRoot != null)
            {
                if (uiController != null)
                {
                    VRC.Udon.UdonBehaviour uiUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(uiController);
                    Transform baseBtnTransform = directorSWRoot.Find($"{_directionSW_BaseName}/Button");
                    if (uiUdon != null && baseBtnTransform != null)
                    {
                        Button baseBtn = baseBtnTransform.GetComponent<Button>();
                        if (baseBtn != null) UiEventWiringUtility.ConfigureDirectionSWTemplateButton(baseBtn, uiUdon, "OnButtonClicked");
                    }
                }

                List<GameObject> directionSWList = SyncDirectionSW(directorSWRoot, _directionSW_BaseName, directionList);
                SettingDirection_UIController(uiControllerSO, directionSWList);
            }

            ManualSortWiring.SetupRuntimeManualSorter(dirController, sssCore, uiController, uiControllerSO, directionList);

            Transform performerSWRoot = SerializedAssignUtility.ResolveDirectionSWRoot(dirController.transform, performerUIControllerSO, _performerSWRootPath);
            if (performerSWRoot != null)
            {
                if (performerUIController != null)
                {
                    VRC.Udon.UdonBehaviour perfUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(performerUIController);
                    Transform perfBaseBtnTransform = performerSWRoot.Find($"{_directionSW_BaseName}/Button");
                    if (perfUdon != null && perfBaseBtnTransform != null)
                    {
                        Button perfBaseBtn = perfBaseBtnTransform.GetComponent<Button>();
                        if (perfBaseBtn != null) UiEventWiringUtility.ConfigureDirectionSWTemplateButton(perfBaseBtn, perfUdon, "OnButtonClicked");
                    }
                }

                List<GameObject> performerSWList = SyncDirectionSW(performerSWRoot, _directionSW_BaseName, directionList);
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

        public static List<GameObject> SyncDirectionSW(Transform DirectorSWRoot, string directionSW_BaseName, List<DirectionObject> directionList)
        {
            List<GameObject> tempList = new List<GameObject>();
            if (DirectorSWRoot == null || directionList == null) return tempList;

            Transform baseTransform = DirectorSWRoot.Find(directionSW_BaseName);
            GameObject directionSW_Base = baseTransform != null ? baseTransform.gameObject : null;
            if (directionSW_Base != null && directionSW_Base.activeSelf)
            {
                directionSW_Base.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(directionSW_Base);
                EditorUtility.SetDirty(directionSW_Base);
            }

            List<GameObject> existing = new List<GameObject>();
            for (int i = 0; i < DirectorSWRoot.childCount; i++)
            {
                Transform child = DirectorSWRoot.GetChild(i);
                if (child.name == directionSW_BaseName) continue;
                existing.Add(child.gameObject);
            }

            for (int i = 0; i < directionList.Count; i++)
            {
                if (directionList[i] == null) continue;

                GameObject itemGO = null;
                if (i < existing.Count && existing[i] != null)
                {
                    itemGO = existing[i];
                }
                else if (!StageSyncBuildProcess.IsBuildTime && directionSW_Base != null)
                {
                    // Button の永続 Udon イベント設定を保持するため、シーン上のテンプレートから複製する
                    itemGO = UnityEngine.Object.Instantiate(directionSW_Base, DirectorSWRoot, false);
                }
                if (itemGO == null) continue;

                itemGO.SetActive(true);
                PrefabUtility.RecordPrefabInstancePropertyModifications(itemGO);
                EditorUtility.SetDirty(itemGO);
                Transform btnTrans = itemGO.transform.Find("Button");
                Button itemBtn = btnTrans != null ? btnTrans.GetComponent<Button>() : itemGO.GetComponentInChildren<Button>(true);
                Transform titleTrans = itemGO.transform.Find("Button/Text");
                Text title = titleTrans != null
                    ? titleTrans.GetComponent<Text>()
                    : (itemBtn != null ? itemBtn.GetComponentInChildren<Text>(true) : itemGO.GetComponentInChildren<Text>(true));
                if (title != null)
                {
                    string displayTitle = !string.IsNullOrEmpty(directionList[i].directionName)
                        ? directionList[i].directionName
                        : directionList[i].gameObject.name;
                    title.text = displayTitle;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(title);
                    EditorUtility.SetDirty(title);
                }
                tempList.Add(itemGO);
            }

            for (int i = existing.Count - 1; i >= directionList.Count; i--)
            {
                GameObject excess = existing[i];
                if (excess == null) continue;
                if (!StageSyncBuildProcess.IsBuildTime && !PrefabUtility.IsPartOfPrefabInstance(excess))
                {
                    UnityEngine.Object.DestroyImmediate(excess);
                }
                else
                {
                    Text excessTitle = excess.GetComponentInChildren<Text>(true);
                    if (excessTitle != null && !string.IsNullOrEmpty(excessTitle.text))
                    {
                        excessTitle.text = string.Empty;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(excessTitle);
                        EditorUtility.SetDirty(excessTitle);
                    }
                    excess.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(excess);
                    EditorUtility.SetDirty(excess);
                }
            }
            EditorUtility.SetDirty(DirectorSWRoot);

            return tempList;
        }

        public static void SettingDirection_UIController(SerializedObject targetUIControllerSO, in List<GameObject> directionSWList)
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

        public static void SettingDirection_Core(SerializedObject Core, in List<DirectionObject> directionList)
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
                Directions.GetArrayElementAtIndex(i).objectReferenceValue = directionList[i];
            }
            Core.ApplyModifiedProperties();
        }
    }
}
