using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.SDKBase;
using UdonSharpEditor;

namespace AppleteaSystems.StageSyncSystem
{
    public static class ManualSortWiring
    {
        public static void SetupRuntimeManualSorter(
            DirectionController dirController,
            SSSCore sssCore,
            SSSUIController uiController,
            SerializedObject uiControllerSO,
            List<DirectionObject> directionList)
        {
            if (dirController == null || sssCore == null || uiController == null || directionList == null) return;
            if (EditorUtility.IsPersistent(dirController.gameObject)) return;
            if (!ProgramAssetUtility.IsProgramAssetReady(typeof(SSSRuntimeManualSorter), "SSSRuntimeManualSorter") ||
                !ProgramAssetUtility.IsProgramAssetReady(typeof(SSSManualSortItem), "SSSManualSortItem"))
            {
                return;
            }

            SSSRuntimeManualSorter sorter = uiControllerSO != null
                ? uiControllerSO.FindProperty("_runtimeManualSorter")?.objectReferenceValue as SSSRuntimeManualSorter
                : null;
            if (sorter == null) sorter = dirController.GetComponentInChildren<SSSRuntimeManualSorter>(true);
            if (sorter == null)
            {
                Transform directionSortRoot = dirController.transform.Find("UI/Canvas/Panel/Settings Menu/Direction Sort");
                Transform drawerTrans = directionSortRoot != null ? directionSortRoot.Find("ManualSortDrawer") : null;
                if (drawerTrans != null)
                {
                    sorter = drawerTrans.GetComponent<SSSRuntimeManualSorter>();
                    if (sorter == null && !StageSyncBuildProcess.IsBuildTime)
                    {
                        sorter = drawerTrans.gameObject.AddUdonSharpComponent<SSSRuntimeManualSorter>();
                        VRC.Udon.UdonBehaviour sorterBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(sorter);
                        if (sorterBacking != null) sorterBacking.SyncMethod = Networking.SyncType.None;
                    }
                }
            }
            if (sorter == null) return;
            GameObject drawerGO = sorter.gameObject;

            SerializedObject sorterSO = new SerializedObject(sorter);
            sorterSO.Update();

            Transform scrollTrans = drawerGO.transform.Find("SortScrollView");
            Transform vpTrans = scrollTrans != null ? scrollTrans.Find("Viewport") : null;
            Transform contentTrans = vpTrans != null ? vpTrans.Find("Content") : null;
            Transform phTrans = contentTrans != null ? contentTrans.Find("PlaceholderBar") : null;
            Transform overlayTrans = scrollTrans != null ? scrollTrans.Find("DragInputOverlaySlider") : null;
            Transform sbTrans = scrollTrans != null ? scrollTrans.Find("VerticalScrollbar") : null;

            RectTransform vpRect = SerializedAssignUtility.ResolveRef(sorterSO, "_sortViewportRect", vpTrans != null ? vpTrans.GetComponent<RectTransform>() : null);
            RectTransform contentRect = SerializedAssignUtility.ResolveRef(sorterSO, "_sortContentRect", contentTrans != null ? contentTrans.GetComponent<RectTransform>() : null);
            RectTransform phRect = SerializedAssignUtility.ResolveRef(sorterSO, "_placeholderBarRect", phTrans != null ? phTrans.GetComponent<RectTransform>() : null);
            Slider overlaySlider = SerializedAssignUtility.ResolveRef(sorterSO, "_dragOverlaySlider", overlayTrans != null ? overlayTrans.GetComponent<Slider>() : null);
            Scrollbar verticalScrollbar = SerializedAssignUtility.ResolveRef(sorterSO, "_verticalScrollbar", sbTrans != null ? sbTrans.GetComponent<Scrollbar>() : null);
            EventTrigger overlayTrigger = overlaySlider != null ? overlaySlider.GetComponent<EventTrigger>() : null;

            if (contentRect == null)
            {
                sorterSO.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("[Stage Sync System] 'ManualSortDrawer/SortScrollView/Viewport/Content' が見つかりません。", drawerGO);
                return;
            }
            contentTrans = contentRect.transform;
            if (phRect != null) phTrans = phRect.transform;

            const float itemHeight = 68f;
            const float itemSpacing = 8f;
            const float stride = itemHeight + itemSpacing;
            int count = directionList.Count;
            contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, count > 0 ? (count * itemHeight) + (Mathf.Max(0, count - 1) * itemSpacing) : 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(contentRect);
            EditorUtility.SetDirty(contentRect);

            List<GameObject> existingSortItems = new List<GameObject>();
            for (int i = 0; i < contentTrans.childCount; i++)
            {
                Transform child = contentTrans.GetChild(i);
                if (phTrans == null || child != phTrans) existingSortItems.Add(child.gameObject);
            }
            if (!StageSyncBuildProcess.IsBuildTime)
            {
                for (int i = existingSortItems.Count - 1; i >= count; i--)
                {
                    if (!PrefabUtility.IsPartOfPrefabInstance(existingSortItems[i])) Object.DestroyImmediate(existingSortItems[i]);
                    else
                    {
                        existingSortItems[i].SetActive(false);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(existingSortItems[i]);
                        EditorUtility.SetDirty(existingSortItems[i]);
                    }
                    existingSortItems.RemoveAt(i);
                }
            }

            if (existingSortItems.Count == 0 && count > 0)
            {
                sorterSO.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("[Stage Sync System] ManualSortDrawer の Content 内にテンプレート SortItem_0 が見つかりません。Stage Sync System Prefab 内のテンプレートを使用してください。", drawerGO);
                return;
            }

            List<SSSManualSortItem> generatedItems = new List<SSSManualSortItem>(count);
            for (int i = 0; i < count; i++)
            {
                DirectionObject dirObj = directionList[i];
                string dirTitle = dirObj != null ? dirObj.directionName : $"Direction {i + 1}";

                GameObject itemGO = null;
                if (i < existingSortItems.Count && existingSortItems[i] != null) itemGO = existingSortItems[i];
                else if (!StageSyncBuildProcess.IsBuildTime && existingSortItems.Count > 0 && existingSortItems[0] != null)
                {
                    itemGO = Object.Instantiate(existingSortItems[0], contentTrans, false);
                    itemGO.name = $"SortItem_{i}";
                }
                if (itemGO == null) continue;

                itemGO.SetActive(true);
                PrefabUtility.RecordPrefabInstancePropertyModifications(itemGO);
                EditorUtility.SetDirty(itemGO);
                RectTransform itemRect = itemGO.GetComponent<RectTransform>();
                if (itemRect != null)
                {
                    itemRect.anchoredPosition = new Vector2(itemRect.anchoredPosition.x, -i * stride);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(itemRect);
                    EditorUtility.SetDirty(itemRect);
                }

                SSSManualSortItem sortItem = itemGO.GetComponent<SSSManualSortItem>();
                if (sortItem == null)
                {
                    if (StageSyncBuildProcess.IsBuildTime) continue;
                    sortItem = itemGO.AddUdonSharpComponent<SSSManualSortItem>();
                }
                VRC.Udon.UdonBehaviour itemUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(sortItem);
                if (itemUdon != null) itemUdon.SyncMethod = Networking.SyncType.None;

                SerializedObject itemSO = new SerializedObject(sortItem);
                itemSO.Update();
                itemSO.FindProperty("_sorter").objectReferenceValue = sorter;
                itemSO.FindProperty("_objectIndex").intValue = i;
                SerializedAssignUtility.ResolveRef(itemSO, "_rectTransform", itemRect);
                SerializedAssignUtility.ResolveRef(itemSO, "_bgImage", itemGO.GetComponent<Image>());
                string rankText = (i + 1) < 10 ? $"0{i + 1}" : (i + 1).ToString();
                Text orderNumText = SerializedAssignUtility.ResolveRef(itemSO, "_orderNumberText", HierarchyFindUtility.FindComponent<Text>(itemGO.transform, "OrderNumberText"));
                if (orderNumText != null)
                {
                    orderNumText.text = rankText;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(orderNumText);
                    EditorUtility.SetDirty(orderNumText);
                }
                Text titleText = SerializedAssignUtility.ResolveRef(itemSO, "_directionTitleText", HierarchyFindUtility.FindComponent<Text>(itemGO.transform, "DirectionTitleText"));
                if (titleText != null)
                {
                    titleText.text = dirTitle;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(titleText);
                    EditorUtility.SetDirty(titleText);
                }
                Button upBtn = SerializedAssignUtility.ResolveRef(itemSO, "_moveUpButton", HierarchyFindUtility.FindComponent<Button>(itemGO.transform, "MoveUpButton"));
                Button downBtn = SerializedAssignUtility.ResolveRef(itemSO, "_moveDownButton", HierarchyFindUtility.FindComponent<Button>(itemGO.transform, "MoveDownButton"));
                SerializedAssignUtility.ResolveRef(itemSO, "_dragHandleImage", HierarchyFindUtility.FindComponent<Image>(itemGO.transform, "DragHandleIcon"));
                itemSO.ApplyModifiedPropertiesWithoutUndo();

                if (itemUdon != null)
                {
                    UiEventWiringUtility.ConfigureButtonForUdon(upBtn, itemUdon, "OnMoveUpClicked", interactable: i > 0);
                    UiEventWiringUtility.ConfigureButtonForUdon(downBtn, itemUdon, "OnMoveDownClicked", interactable: i < count - 1);
                }

                UdonSharpEditorUtility.CopyProxyToUdon(sortItem);
                generatedItems.Add(sortItem);
            }

            sorterSO.FindProperty("_sssCore").objectReferenceValue = sssCore;
            sorterSO.FindProperty("_uiController").objectReferenceValue = uiController;
            SerializedAssignUtility.AssignIfNull(sorterSO, "_sortViewportRect", vpRect);
            SerializedAssignUtility.AssignIfNull(sorterSO, "_sortContentRect", contentRect);
            SerializedAssignUtility.AssignIfNull(sorterSO, "_placeholderBarRect", phRect);
            SerializedAssignUtility.AssignIfNull(sorterSO, "_dragOverlaySlider", overlaySlider);
            SerializedAssignUtility.AssignIfNull(sorterSO, "_verticalScrollbar", verticalScrollbar);

            SerializedProperty itemsProp = sorterSO.FindProperty("_itemsByObjectIndex");
            if (itemsProp != null)
            {
                itemsProp.arraySize = generatedItems.Count;
                for (int i = 0; i < generatedItems.Count; i++) itemsProp.GetArrayElementAtIndex(i).objectReferenceValue = generatedItems[i];
            }
            sorterSO.ApplyModifiedPropertiesWithoutUndo();

            VRC.Udon.UdonBehaviour sorterUdon = UdonSharpEditorUtility.GetBackingUdonBehaviour(sorter);
            if (sorterUdon != null)
            {
                UiEventWiringUtility.ConfigureSliderForUdon(overlaySlider, sorterUdon, "OnDragSliderValueChanged");
                UiEventWiringUtility.ConfigureEventTriggerForUdon(overlayTrigger, EventTriggerType.PointerDown, sorterUdon, "OnDragSliderPointerDown");
                UiEventWiringUtility.ConfigureEventTriggerForUdon(overlayTrigger, EventTriggerType.PointerUp, sorterUdon, "OnDragSliderPointerUp");
                UiEventWiringUtility.ConfigureScrollbarForUdon(verticalScrollbar, sorterUdon, "OnVerticalScrollbarValueChanged");
            }

            UdonSharpEditorUtility.CopyProxyToUdon(sorter);

            Toggle manualToggle = uiControllerSO != null ? uiControllerSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle : null;
            drawerGO.SetActive(manualToggle != null && manualToggle.isOn);

            if (uiControllerSO != null)
            {
                uiControllerSO.Update();
                SerializedProperty sorterRefProp = uiControllerSO.FindProperty("_runtimeManualSorter");
                if (sorterRefProp != null) sorterRefProp.objectReferenceValue = sorter;
                uiControllerSO.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    /// <summary>
    /// EditMode で Manual Sort トグルを操作した際に ManualSortDrawer の表示状態を同期する軽量リスナー。
    /// EditorPrefs "SSS_DisableManualSortDrawerSync" で無効化可能。
    /// </summary>
    [InitializeOnLoad]
    public static class ManualSortDrawerEditorSync
    {
        private const string DisablePrefKey = "SSS_DisableManualSortDrawerSync";

        static ManualSortDrawerEditorSync()
        {
            Undo.postprocessModifications += OnPostprocessModifications;
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || modifications == null || EditorPrefs.GetBool(DisablePrefKey, false))
            {
                return modifications;
            }

            for (int i = 0; i < modifications.Length; i++)
            {
                PropertyModification pm = modifications[i].currentValue;
                if (pm != null && pm.target is Toggle && pm.propertyPath == "m_IsOn")
                {
                    EditorApplication.delayCall -= SyncManualSortDrawerVisibilityInEditMode;
                    EditorApplication.delayCall += SyncManualSortDrawerVisibilityInEditMode;
                    break;
                }
            }
            return modifications;
        }

        private static void SyncManualSortDrawerVisibilityInEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorPrefs.GetBool(DisablePrefKey, false)) return;

            SSSUIController[] uiControllers = Object.FindObjectsByType<SSSUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (SSSUIController ui in uiControllers)
            {
                if (ui == null || EditorUtility.IsPersistent(ui.gameObject)) continue;

                SerializedObject uiSO = new SerializedObject(ui);
                Toggle manualToggle = uiSO.FindProperty("_sortManualToggle")?.objectReferenceValue as Toggle;
                SSSRuntimeManualSorter sorter = uiSO.FindProperty("_runtimeManualSorter")?.objectReferenceValue as SSSRuntimeManualSorter;
                if (manualToggle == null || sorter == null) continue;

                bool show = manualToggle.isOn;
                GameObject drawerGO = sorter.gameObject;
                if (drawerGO.activeSelf != show)
                {
                    Undo.RecordObject(drawerGO, "Toggle Manual Sort Drawer");
                    drawerGO.SetActive(show);
                    EditorUtility.SetDirty(drawerGO);
                    if (drawerGO.scene.IsValid()) EditorSceneManager.MarkSceneDirty(drawerGO.scene);
                }
            }
        }
    }
}
