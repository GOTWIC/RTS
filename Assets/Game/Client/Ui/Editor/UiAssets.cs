using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui.Editor
{
    /// <summary>Creates the panel settings asset the interface loads. Run it once, or after Unity changes the format.</summary>
    public static class UiAssets
    {
        private const string Folder = "Assets/Game/Client/Ui/Resources/Ui/";

        [MenuItem("RTS/Interface/Create Panel Settings")]
        public static void CreatePanel()
        {
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Folder + "Theme.tss");
            if (theme == null) { Debug.LogError("CI: theme missing"); }
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Folder + "Panel.asset");
            bool isNew = panel == null;
            if (isNew) { panel = ScriptableObject.CreateInstance<PanelSettings>(); }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1f;
            if (isNew) { AssetDatabase.CreateAsset(panel, Folder + "Panel.asset"); } else { EditorUtility.SetDirty(panel); }
            AssetDatabase.SaveAssets();
            Debug.Log("CI: panel settings " + (File.Exists(Folder + "Panel.asset") ? "saved" : "missing"));
            if (Application.isBatchMode) { EditorApplication.Exit(0); }
        }
    }
}
