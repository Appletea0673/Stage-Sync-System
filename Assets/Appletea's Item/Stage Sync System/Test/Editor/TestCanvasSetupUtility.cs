using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// テスト・測定用 WorldSpace Canvas の配置ヘルパー（Prefab 優先・フォールバック生成）。
    /// 注意: 同梱 Prefab が未作成の間のみフォールバックで最小 Canvas を組み立てる（シーン保存は行わず MarkSceneDirty のみ）。
    /// </summary>
    public static class TestCanvasSetupUtility
    {
        public static GameObject InstantiateOrCreateWorldCanvas(
            string objectName,
            string optionalPrefabPath,
            Vector3 position,
            Vector2 sizeDelta,
            float scale,
            string initialText,
            out Text uiText)
        {
            uiText = null;
            GameObject root = GameObject.Find(objectName);
            if (root == null && !string.IsNullOrEmpty(optionalPrefabPath))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(optionalPrefabPath);
                if (prefab != null)
                {
                    root = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                    if (root != null)
                    {
                        root.name = objectName;
                        Undo.RegisterCreatedObjectUndo(root, $"Instantiate {objectName}");
                    }
                }
            }

            if (root == null)
            {
                root = new GameObject(objectName);
                Undo.RegisterCreatedObjectUndo(root, $"Create {objectName}");
                root.transform.position = position;
                root.transform.rotation = Quaternion.identity;
                root.transform.localScale = new Vector3(scale, scale, scale);

                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.dynamicPixelsPerUnit = 10f;
                RectTransform rootRect = root.GetComponent<RectTransform>();
                if (rootRect != null) rootRect.sizeDelta = sizeDelta;

                GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
                bgObj.transform.SetParent(root.transform, false);
                RectTransform bgRect = bgObj.GetComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.offsetMin = Vector2.zero;
                bgRect.offsetMax = Vector2.zero;
                bgObj.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.10f, 0.82f);

                GameObject textObj = new GameObject("TelemetryText", typeof(RectTransform), typeof(Text));
                textObj.transform.SetParent(root.transform, false);
                RectTransform textRect = textObj.GetComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(16f, 14f);
                textRect.offsetMax = new Vector2(-16f, -14f);
                uiText = textObj.GetComponent<Text>();
                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (font != null) uiText.font = font;
                uiText.fontSize = 18;
                uiText.lineSpacing = 1.12f;
                uiText.alignment = TextAnchor.UpperLeft;
                uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
                uiText.verticalOverflow = VerticalWrapMode.Overflow;
                uiText.supportRichText = true;
                uiText.color = Color.white;
                uiText.text = initialText;
            }
            else
            {
                uiText = root.GetComponentInChildren<Text>(true);
            }

            if (root.scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(root.scene);
            }
            return root;
        }
    }
}
