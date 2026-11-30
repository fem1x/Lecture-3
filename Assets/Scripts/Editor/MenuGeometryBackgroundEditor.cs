using _Scripts.UI.MainMenu;
using UnityEditor;
using UnityEditor.UI;

namespace _Scripts.Editor
{
    [CustomEditor(typeof(MenuGeometryBackground))]
    public sealed class MenuGeometryBackgroundEditor : GraphicEditor
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private static readonly string[] Settings =
        {
            "_count", "_accent", "_speed", "_minSides", "_maxSides",
            "_minRadius", "_maxRadius", "_lineThickness", "_rotationSpeed"
        };
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            serializedObject.Update();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Geometry", EditorStyles.boldLabel);
            foreach (var setting in Settings)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(setting));
            serializedObject.ApplyModifiedProperties();
        }
    }
}
