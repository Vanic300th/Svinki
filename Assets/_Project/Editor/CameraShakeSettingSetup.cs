using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CameraShakeSettingSetup
{
    private const string SettingsPath = "Assets/_Project/Prefabs/UI/Session/Settings.prefab";
    private const string SessionPath = "Assets/_Project/Prefabs/UI/Session/SessionUI.prefab";
    private const string RowName = "Camera shake";
    private const string TemplateName = "Minimap size";
    private const string AfterName = "Mouse Sensitivity";

    static CameraShakeSettingSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Ready()) return;
            Apply();
        };
    }

    private static bool Ready() =>
        File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Contains("m_Name: " + RowName) &&
        File.Exists(SessionPath) && Regex.IsMatch(File.ReadAllText(SessionPath), @"cameraShake: \{fileID: [1-9]");

    [MenuItem("Svinki/Настройки/Добавить ползунок тряски камеры")]
    public static void Apply()
    {
        if (!AddRow()) return;
        Wire();
        AssetDatabase.SaveAssets();
        Debug.Log("Ползунок «Тряска камеры» добавлен в настройки.");
    }

    private static bool AddRow()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(SettingsPath);
        try
        {
            if (Find(root.transform, RowName) != null) return true;
            Transform template = Find(root.transform, TemplateName);
            Transform after = Find(root.transform, AfterName);
            if (template == null || after == null)
            {
                Debug.LogError("Не нашёл строки «" + TemplateName + "» или «" + AfterName + "» в " + SettingsPath);
                return false;
            }
            GameObject row = Object.Instantiate(template.gameObject, after.parent, false);
            row.name = RowName;
            row.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            foreach (GameLocalizedText text in row.GetComponentsInChildren<GameLocalizedText>(true))
            {
                var data = new SerializedObject(text);
                var source = data.FindProperty("source");
                if (source.stringValue != TemplateName) continue;
                source.stringValue = RowName;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (TMP_Text label in row.GetComponentsInChildren<TMP_Text>(true).Where(t => t.text == TemplateName))
                label.text = RowName;
            PrefabUtility.SaveAsPrefabAsset(root, SettingsPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void Wire()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(SessionPath);
        try
        {
            SessionMenu menu = root.GetComponentInChildren<SessionMenu>(true);
            SettingsSliderRow row = root.GetComponentsInChildren<SettingsSliderRow>(true).FirstOrDefault(r => r.name == RowName);
            if (menu == null || row == null)
            {
                Debug.LogError("Не нашёл SessionMenu или строку «" + RowName + "» в " + SessionPath);
                return;
            }
            var data = new SerializedObject(menu);
            data.FindProperty("cameraShake").objectReferenceValue = row;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, SessionPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform Find(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
}
