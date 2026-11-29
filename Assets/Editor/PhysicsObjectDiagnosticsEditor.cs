using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PhysicsObjectDiagnostics))]
public class PhysicsObjectDiagnosticsEditor : Editor {
    public override void OnInspectorGUI() {
        // Отображаем обычные поля компонента.
        DrawDefaultInspector();

        EditorGUILayout.Space(8);

        // Кнопка диагностического снимка.
        if (GUILayout.Button("Dump Physics Diagnostics", GUILayout.Height(30))) {
            PhysicsObjectDiagnostics diagnostics =
                (PhysicsObjectDiagnostics)target;

            diagnostics.DumpDiagnostics();
        }
    }
}