using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Role = ProjectSvinRole;
using FontRole = ProjectSvinFontRole;

public static partial class CribKitBuilder
{
    public static string AlignTheme()
    {
        var asset = Need(Load<ProjectSvinTheme>(ThemePath), "crib theme");
        var data = new SerializedObject(asset);
        var labels = data.FindProperty("labels");
        string result = "label not found";
        for (int i = 0; i < labels.arraySize; i++)
        {
            var label = labels.GetArrayElementAtIndex(i);
            if (label.FindPropertyRelative("key").stringValue != "Customize") continue;
            label.FindPropertyRelative("english").stringValue = "Customize pig";
            label.FindPropertyRelative("russian").stringValue = "Настроить свинью";
            result = "customize label set";
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return result;
    }

    public static string AlignMainMenu()
    {
        Prepare();
        var contents = PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            var layout = contents.GetComponent<ProjectSvinMenuLayout>();
            var menu = Child(contents, "Menu");
            menu.GetComponent<ProjectSvinThemeScope>().theme = theme;
            var old = menu.Find("Version");
            if (old != null)
            {
                layout.homeOnly = layout.homeOnly.Where(item => item != old.gameObject).ToArray();
                Object.DestroyImmediate(old.gameObject);
            }
            var version = Label(menu, "Version", "v0.1.0 · co-op for up to 6 pigs", 18, FontRole.Strong, Role.MutedText, TextAlignmentOptions.BottomRight, "");
            Place(version.rectTransform, BottomRight, BottomRight, -44, 26, 620, 26);
            version.gameObject.AddComponent<GameVersionLabel>();
            layout.homeOnly = layout.homeOnly.Concat(new[] { version.gameObject }).ToArray();
            PrefabUtility.SaveAsPrefabAsset(contents, MenuPath);
            return "version line added; home only: " + string.Join(", ", layout.homeOnly.Select(item => item.name));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
            Finish();
        }
    }
}
