using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// Test / Simulation 共通のレポート表示ウィンドウ。
    /// </summary>
    public class SSSReportWindow : EditorWindow
    {
        private string _reportText = "";
        private Vector2 _scrollPos;

        public static void ShowReport(string title, string reportText)
        {
            SSSReportWindow win = GetWindow<SSSReportWindow>(true, title, true);
            win.minSize = new Vector2(580f, 420f);
            win._reportText = reportText ?? "";
            win.Show();
            win.Focus();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Copy Report to Clipboard", EditorStyles.toolbarButton, GUILayout.Width(180f)))
            {
                EditorGUIUtility.systemCopyBuffer = _reportText;
                ShowNotification(new GUIContent("Copied to Clipboard!"));
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.TextArea(_reportText, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
    }
}
