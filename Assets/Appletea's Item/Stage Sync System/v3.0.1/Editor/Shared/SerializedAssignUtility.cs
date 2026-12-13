using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// SerializedObject への参照解決・代入の共通ユーティリティ。
    /// </summary>
    public static class SerializedAssignUtility
    {
        public static T ResolveRef<T>(SerializedObject so, string propName, T pathFallback) where T : UnityEngine.Object
        {
            if (so == null) return pathFallback;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null) return pathFallback;
            T existing = prop.objectReferenceValue as T;
            if (existing != null) return existing;
            if (pathFallback != null)
            {
                prop.objectReferenceValue = pathFallback;
            }
            return pathFallback;
        }

        public static T[] ResolveObjectArray<T>(SerializedProperty prop, T[] fallback) where T : UnityEngine.Object
        {
            int len = fallback != null ? fallback.Length : (prop != null && prop.isArray ? prop.arraySize : 0);
            T[] result = new T[len];
            if (prop == null || !prop.isArray) return fallback ?? result;
            if (prop.arraySize != len) prop.arraySize = len;
            for (int i = 0; i < len; i++)
            {
                SerializedProperty el = prop.GetArrayElementAtIndex(i);
                T existing = el.objectReferenceValue as T;
                if (existing != null)
                {
                    result[i] = existing;
                }
                else if (fallback != null && i < fallback.Length && fallback[i] != null)
                {
                    el.objectReferenceValue = fallback[i];
                    result[i] = fallback[i];
                }
            }
            return result;
        }

        public static void AssignIfNull(SerializedObject so, string propName, UnityEngine.Object targetObj)
        {
            if (so == null || targetObj == null) return;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = targetObj;
            }
        }

        public static Transform ResolveDirectionSWRoot(Transform dirControllerRoot, SerializedObject targetUIControllerSO, string defaultPath)
        {
            if (targetUIControllerSO != null)
            {
                SerializedProperty sws = targetUIControllerSO.FindProperty("_directionSWs");
                if (sws != null && sws.isArray)
                {
                    for (int i = 0; i < sws.arraySize; i++)
                    {
                        Button btn = sws.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                        if (btn != null && btn.transform.parent != null && btn.transform.parent.parent != null)
                        {
                            return btn.transform.parent.parent;
                        }
                    }
                }
            }
            return dirControllerRoot != null ? dirControllerRoot.Find(defaultPath) : null;
        }
    }
}
