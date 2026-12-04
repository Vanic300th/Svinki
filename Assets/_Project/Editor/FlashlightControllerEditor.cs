using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(FlashlightController))]
public sealed class FlashlightControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("startOn"),
            new GUIContent("Включён при старте"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("hud"),
            new GUIContent("HUD", "HUD этой сцены (префаб GameHUD). Пусто — найдётся сам"));
        serializedObject.ApplyModifiedProperties();

        var tuning = Resources.Load<FlashlightTuning>(FlashlightTuning.ResourcePath);
        if (tuning == null)
        {
            EditorGUILayout.HelpBox("Нет настроек фонарика. Запустите Svinki/Свиньи/Настроить фонарик.", MessageType.Warning);
            return;
        }

        EditorGUI.BeginChangeCheck();
        float brightness = EditorGUILayout.Slider(
            new GUIContent("Яркость", "Общая для всех фонариков: своего и других свиней."),
            tuning.intensity, 0f, 120f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(tuning, "Change flashlight brightness");
            tuning.intensity = brightness;
            EditorUtility.SetDirty(tuning);
        }
        if (GUILayout.Button("Все настройки фонарика")) Selection.activeObject = tuning;

        EditorGUILayout.HelpBox("В игре клавиша F включает и выключает фонарик. Свет идёт из фонарика в лапе свиньи, " +
            "а свет этого объекта в игре выключен.", MessageType.Info);
    }
}
