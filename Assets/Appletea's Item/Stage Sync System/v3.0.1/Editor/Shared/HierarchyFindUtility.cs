using UnityEngine;
using UnityEngine.UI;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// UI 階層探索の共通ユーティリティ。
    /// </summary>
    public static class HierarchyFindUtility
    {
        public static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == targetName) return child;
                Transform found = FindDescendantByName(child, targetName);
                if (found != null) return found;
            }
            return null;
        }

        public static Toggle FindToggleTargetingObject(Transform parent, GameObject targetObj)
        {
            if (parent == null || targetObj == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Toggle toggle = parent.GetChild(i).GetComponent<Toggle>();
                if (toggle == null) continue;
                int count = toggle.onValueChanged.GetPersistentEventCount();
                for (int c = 0; c < count; c++)
                {
                    if (toggle.onValueChanged.GetPersistentTarget(c) == targetObj)
                    {
                        return toggle;
                    }
                }
            }
            return null;
        }

        public static T FindComponent<T>(Transform root, string relativePath) where T : Component
        {
            if (root == null) return null;
            Transform t = root.Find(relativePath);
            return t != null ? t.GetComponent<T>() : null;
        }

        public static GameObject FindGameObject(Transform root, string relativePath)
        {
            if (root == null) return null;
            Transform t = root.Find(relativePath);
            return t != null ? t.gameObject : null;
        }

        public static T GetChildComponent<T>(Transform parent, int childIndex) where T : Component
        {
            if (parent == null || childIndex < 0 || childIndex >= parent.childCount) return null;
            return parent.GetChild(childIndex).GetComponent<T>();
        }
    }
}
