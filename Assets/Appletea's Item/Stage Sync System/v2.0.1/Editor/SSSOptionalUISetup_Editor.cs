using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// ユーザーが明示的にメニューを実行した場合のみ、
    /// シンプルさを保った折りたたみ式 URL オーバーライドバーと UnityVideoPlayer フォールバックトグルを配置・結線するオプトインツール。
    /// 自動実行・ドメインリロード実行・ビルド時実行は一切行わない。
    /// </summary>
    public static class SSSOptionalUISetup_Editor
    {
        private const string _roundedSpriteGuid = "9af44d402feae2245837a6dbcfd10ab2"; // UI_Splite.png
        private const string _roundedSpriteFallbackPath = "Assets/Appletea's Item/Stage Sync System/v2.0.1/Texture/UI_Splite.png";
        private static readonly Color _accentPurple = new Color(0.31764707f, 0.1882353f, 0.81960785f, 1f);
        private static readonly Color _dangerRed = new Color(0.90588236f, 0.29803923f, 0.23529412f, 1f);

        [MenuItem("Tools/Stage Sync System/Add Minimal URL Override & Fallback UI (Opt-In)")]
        public static void AddMinimalUrlOverrideAndFallbackUI()
        {
            DirectionController dirController = Object.FindObjectOfType<DirectionController>(true);
            if (dirController == null)
            {
                Debug.LogWarning("[Stage Sync System] シーン内に DirectionController が見つかりません。");
                return;
            }

            Transform root = dirController.transform;
            Transform playlistMenu = root.Find("UI/Canvas/Panel/Playlist Menu");
            Transform playbackControls = playlistMenu != null ? playlistMenu.Find("PlaybackControls") : null;
            Transform errorVertical = root.Find("UI/Canvas/Panel/Settings Menu/Error Detection/Vertical");

            Font defaultFont = GetDefaultFont();
            Sprite roundedSprite = GetRoundedSprite();

            SSSUIController existingUI = dirController.GetComponentInChildren<SSSUIController>(true);
            SerializedObject existingUISO = existingUI != null ? new SerializedObject(existingUI) : null;
            bool hasToggleBtnRef = existingUISO != null && existingUISO.FindProperty("_urlOverrideToggleButton")?.objectReferenceValue != null;
            bool hasBarRef = existingUISO != null && existingUISO.FindProperty("_urlOverridePanel")?.objectReferenceValue != null;
            bool hasAutoFallbackRef = existingUISO != null && existingUISO.FindProperty("_autoUnityFallbackToggle")?.objectReferenceValue != null;
            bool hasForceUnityRef = existingUISO != null && existingUISO.FindProperty("_forceUnityVideoPlayerToggle")?.objectReferenceValue != null;

            int createdCount = 0;

            // 1. PlaybackControls 内にコンパクトな "URL" トグルボタンを追加
            if (!hasToggleBtnRef && playbackControls != null && playbackControls.Find("UrlOverrideToggleButton") == null)
            {
                GameObject btnGO = CreateCompactButton(
                    "UrlOverrideToggleButton",
                    playbackControls,
                    "URL",
                    new Vector2(120f, 56f),
                    _accentPurple,
                    Color.white,
                    24,
                    defaultFont,
                    roundedSprite);
                Undo.RegisterCreatedObjectUndo(btnGO, "Create UrlOverrideToggleButton");
                createdCount++;
            }

            // 2. Playlist Menu 内に PlaybackControls の上へ配置する洗練された折りたたみ式 URL オーバーライドバーを追加（初期状態は非表示）
            if (!hasBarRef && playlistMenu != null && playlistMenu.Find("UrlOverrideBar") == null)
            {
                GameObject barGO = BuildStyledUrlOverrideBar(playlistMenu, roundedSprite, defaultFont);
                Undo.RegisterCreatedObjectUndo(barGO, "Create UrlOverrideBar");
                barGO.SetActive(false);
                createdCount++;
            }

            // 3. Settings Menu > Error Detection > Vertical 内に既存トグルと同デザインのフォールバックトグルを追加
            if (errorVertical != null && errorVertical.childCount > 0)
            {
                GameObject templateToggle = errorVertical.GetChild(0).gameObject;
                if (!hasAutoFallbackRef && errorVertical.Find("AutoUnityFallbackToggle") == null)
                {
                    GameObject autoGO = CloneToggle(templateToggle, errorVertical, "AutoUnityFallbackToggle", "AVPro Error -> UnityPlayer Fallback", true);
                    Undo.RegisterCreatedObjectUndo(autoGO, "Create AutoUnityFallbackToggle");
                    createdCount++;
                }
                if (!hasForceUnityRef && errorVertical.Find("ForceUnityVideoPlayerToggle") == null)
                {
                    GameObject forceGO = CloneToggle(templateToggle, errorVertical, "ForceUnityVideoPlayerToggle", "Force UnityVideoPlayer", false);
                    Undo.RegisterCreatedObjectUndo(forceGO, "Create ForceUnityVideoPlayerToggle");
                    createdCount++;
                }
            }

            SSSPerformerPortableUI_AutoSetup.RebindUIReferencesMenu();
            EditorSceneManager.MarkSceneDirty(dirController.gameObject.scene);
            Debug.Log($"[Stage Sync System] オプトインUIセットアップ完了 (新規作成={createdCount})。シーンを保存してください。");
        }

        [MenuItem("Tools/Stage Sync System/Upgrade URL Override Bar Design (Opt-In)")]
        public static void UpgradeUrlOverrideBarDesign()
        {
            DirectionController dirController = Object.FindObjectOfType<DirectionController>(true);
            if (dirController == null)
            {
                Debug.LogWarning("[Stage Sync System] シーン内に DirectionController が見つかりません。");
                return;
            }

            SSSUIController uiController = dirController.GetComponentInChildren<SSSUIController>(true);
            Transform playlistMenu = dirController.transform.Find("UI/Canvas/Panel/Playlist Menu");

            GameObject oldBar = null;
            if (uiController != null)
            {
                SerializedObject uiSO = new SerializedObject(uiController);
                oldBar = uiSO.FindProperty("_urlOverridePanel")?.objectReferenceValue as GameObject;
                if (oldBar == null && playlistMenu != null)
                {
                    Transform t = playlistMenu.Find("UrlOverrideBar");
                    if (t != null) oldBar = t.gameObject;
                }

                Transform parentTransform = oldBar != null ? oldBar.transform.parent : playlistMenu;
                if (parentTransform == null)
                {
                    Debug.LogWarning("[Stage Sync System] UrlOverrideBar の配置先が見つかりません。");
                    return;
                }

                if (oldBar != null)
                {
                    Undo.DestroyObjectImmediate(oldBar);
                }

                // Clear stale child references so RebindUIReferencesMenu binds the upgraded bar cleanly
                uiSO.Update();
                ClearProp(uiSO, "_urlOverridePanel");
                ClearProp(uiSO, "_urlOverridePrevButton");
                ClearProp(uiSO, "_urlOverrideNextButton");
                ClearProp(uiSO, "_urlOverrideTargetText");
                ClearProp(uiSO, "_urlOverrideInputField");
                ClearProp(uiSO, "_urlOverrideResetButton");
                ClearProp(uiSO, "_urlOverrideCloseButton");
                ClearProp(uiSO, "_urlOverrideStatusBadgeText");
                uiSO.ApplyModifiedPropertiesWithoutUndo();

                GameObject newBar = BuildStyledUrlOverrideBar(parentTransform, GetRoundedSprite(), GetDefaultFont());
                Undo.RegisterCreatedObjectUndo(newBar, "Upgrade UrlOverrideBar Design");
                newBar.SetActive(false);

                SSSPerformerPortableUI_AutoSetup.RebindUIReferencesMenu();
                EditorSceneManager.MarkSceneDirty(dirController.gameObject.scene);
                Debug.Log("[Stage Sync System] UrlOverrideBar のデザインを更新し、再結線しました（PlaybackControls の上に配置・閉じるボタン追加・文字サイズ最適化）。");
            }
        }

        private static GameObject BuildStyledUrlOverrideBar(Transform parent, Sprite roundedSprite, Font font)
        {
            GameObject barGO = new GameObject("UrlOverrideBar", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            barGO.transform.SetParent(parent, false);

            // PlaybackControls (高さ190) のすぐ上に重ならないよう配置
            RectTransform barRect = barGO.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.025f, 0f);
            barRect.anchorMax = new Vector2(0.975f, 0f);
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.anchoredPosition = new Vector2(0f, 206f);
            barRect.sizeDelta = new Vector2(0f, 224f);

            Image barBg = barGO.GetComponent<Image>();
            ApplyRoundedSprite(barBg, roundedSprite);
            barBg.color = new Color(0.968f, 0.973f, 0.992f, 0.985f);

            Outline barOutline = barGO.GetComponent<Outline>();
            barOutline.effectColor = new Color(0.78f, 0.81f, 0.88f, 1f);
            barOutline.effectDistance = new Vector2(2f, -2f);

            VerticalLayoutGroup vlg = barGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 16, 16);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // --- Row 1: HeaderRow (< | TargetLabel | StatusBadge | > | ×) ---
            GameObject headerGO = new GameObject("HeaderRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerGO.transform.SetParent(barGO.transform, false);
            headerGO.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 68f);
            LayoutElement headerLe = headerGO.GetComponent<LayoutElement>();
            headerLe.preferredHeight = 68f;

            HorizontalLayoutGroup hlg1 = headerGO.GetComponent<HorizontalLayoutGroup>();
            hlg1.spacing = 12f;
            hlg1.childAlignment = TextAnchor.MiddleCenter;
            hlg1.childControlWidth = false;
            hlg1.childControlHeight = true;
            hlg1.childForceExpandWidth = false;
            hlg1.childForceExpandHeight = false;

            Color neutralBtnBg = new Color(0.898f, 0.910f, 0.941f, 1f);
            Color darkText = new Color(0.16f, 0.175f, 0.22f, 1f);

            CreateCompactButton("PrevTargetButton", headerGO.transform, "<", new Vector2(64f, 64f), neutralBtnBg, darkText, 28, font, roundedSprite);

            GameObject labelGO = new GameObject("TargetLabel", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            labelGO.transform.SetParent(headerGO.transform, false);
            labelGO.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, 64f);
            LayoutElement labelLe = labelGO.GetComponent<LayoutElement>();
            labelLe.flexibleWidth = 1f;
            labelLe.minWidth = 140f;
            Text labelText = labelGO.GetComponent<Text>();
            labelText.font = font;
            labelText.fontSize = 28;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.color = darkText;
            labelText.text = "---";

            // Status Badge (DEFAULT / CUSTOM)
            GameObject badgeGO = new GameObject("StatusBadge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badgeGO.transform.SetParent(headerGO.transform, false);
            badgeGO.GetComponent<RectTransform>().sizeDelta = new Vector2(136f, 44f);
            LayoutElement badgeLe = badgeGO.GetComponent<LayoutElement>();
            badgeLe.preferredWidth = 136f;
            badgeLe.preferredHeight = 44f;
            Image badgeImg = badgeGO.GetComponent<Image>();
            ApplyRoundedSprite(badgeImg, roundedSprite);
            badgeImg.color = neutralBtnBg;

            GameObject badgeTxtGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            badgeTxtGO.transform.SetParent(badgeGO.transform, false);
            RectTransform badgeTxtRect = badgeTxtGO.GetComponent<RectTransform>();
            badgeTxtRect.anchorMin = Vector2.zero;
            badgeTxtRect.anchorMax = Vector2.one;
            badgeTxtRect.offsetMin = Vector2.zero;
            badgeTxtRect.offsetMax = Vector2.zero;
            Text badgeTxt = badgeTxtGO.GetComponent<Text>();
            badgeTxt.font = font;
            badgeTxt.fontSize = 20;
            badgeTxt.fontStyle = FontStyle.Bold;
            badgeTxt.alignment = TextAnchor.MiddleCenter;
            badgeTxt.color = new Color(0.28f, 0.30f, 0.36f, 1f);
            badgeTxt.text = "DEFAULT";

            CreateCompactButton("NextTargetButton", headerGO.transform, ">", new Vector2(64f, 64f), neutralBtnBg, darkText, 28, font, roundedSprite);
            CreateCompactButton("CloseUrlButton", headerGO.transform, "×", new Vector2(64f, 64f), neutralBtnBg, new Color(0.32f, 0.34f, 0.40f, 1f), 32, font, roundedSprite);

            // --- Row 2: InputRow (UrlInputField | ResetUrlButton) ---
            GameObject inputRowGO = new GameObject("InputRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            inputRowGO.transform.SetParent(barGO.transform, false);
            inputRowGO.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 80f);
            LayoutElement inputRowLe = inputRowGO.GetComponent<LayoutElement>();
            inputRowLe.preferredHeight = 80f;

            HorizontalLayoutGroup hlg2 = inputRowGO.GetComponent<HorizontalLayoutGroup>();
            hlg2.spacing = 12f;
            hlg2.childAlignment = TextAnchor.MiddleCenter;
            hlg2.childControlWidth = false;
            hlg2.childControlHeight = true;
            hlg2.childForceExpandWidth = false;
            hlg2.childForceExpandHeight = false;

            GameObject inputGO = CreateVrcUrlInput("UrlInputField", inputRowGO.transform, font, roundedSprite);
            LayoutElement inputLe = inputGO.AddComponent<LayoutElement>();
            inputLe.flexibleWidth = 1f;
            inputLe.minWidth = 220f;
            inputLe.preferredHeight = 74f;

            CreateCompactButton(
                "ResetUrlButton",
                inputRowGO.transform,
                "Reset",
                new Vector2(140f, 74f),
                _dangerRed,
                Color.white,
                24,
                font,
                roundedSprite);

            return barGO;
        }

        private static GameObject CreateCompactButton(
            string name,
            Transform parent,
            string label,
            Vector2 size,
            Color bgColor,
            Color textColor,
            int fontSize,
            Font font,
            Sprite roundedSprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = size;
            if (parent != null && parent.GetComponent<LayoutGroup>() != null)
            {
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.preferredWidth = size.x;
                le.preferredHeight = size.y;
            }

            Image img = go.GetComponent<Image>();
            ApplyRoundedSprite(img, roundedSprite);
            img.color = bgColor;

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGO.transform.SetParent(go.transform, false);
            RectTransform textRect = textGO.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text t = textGO.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = textColor;
            t.text = label;
            return go;
        }

        private static GameObject CreateVrcUrlInput(string name, Transform parent, Font font, Sprite roundedSprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VRCUrlInputField));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 74f);

            Image bg = go.GetComponent<Image>();
            ApplyRoundedSprite(bg, roundedSprite);
            bg.color = Color.white;

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.78f, 0.81f, 0.88f, 1f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGO.transform.SetParent(go.transform, false);
            RectTransform textRect = textGO.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 6f);
            textRect.offsetMax = new Vector2(-16f, -6f);
            Text txt = textGO.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 26;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.color = new Color(0.14f, 0.15f, 0.19f, 1f);
            txt.supportRichText = false;

            GameObject phGO = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            phGO.transform.SetParent(go.transform, false);
            RectTransform phRect = phGO.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = new Vector2(16f, 6f);
            phRect.offsetMax = new Vector2(-16f, -6f);
            Text ph = phGO.GetComponent<Text>();
            ph.font = font;
            ph.fontSize = 24;
            ph.fontStyle = FontStyle.Italic;
            ph.alignment = TextAnchor.MiddleLeft;
            ph.color = new Color(0.54f, 0.56f, 0.63f, 0.85f);
            ph.text = "Paste resolved URL and press Enter...";

            VRCUrlInputField input = go.GetComponent<VRCUrlInputField>();
            input.textComponent = txt;
            input.placeholder = ph;
            return go;
        }

        private static GameObject CloneToggle(GameObject template, Transform parent, string name, string label, bool defaultOn)
        {
            GameObject clone = Object.Instantiate(template, parent, false);
            clone.name = name;
            clone.SetActive(true);
            Toggle t = clone.GetComponent<Toggle>();
            if (t != null)
            {
                t.group = null;
                t.isOn = defaultOn;
            }
            Text txt = clone.GetComponentInChildren<Text>(true);
            if (txt != null)
            {
                txt.text = label;
            }
            return clone;
        }

        private static void ClearProp(SerializedObject so, string propName)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = null;
        }

        private static Font GetDefaultFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }

        private static Sprite GetRoundedSprite()
        {
            string path = AssetDatabase.GUIDToAssetPath(_roundedSpriteGuid);
            if (!string.IsNullOrEmpty(path))
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (s != null) return s;
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(_roundedSpriteFallbackPath);
        }

        private static void ApplyRoundedSprite(Image img, Sprite roundedSprite)
        {
            if (img == null || roundedSprite == null) return;
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
        }
    }
}
