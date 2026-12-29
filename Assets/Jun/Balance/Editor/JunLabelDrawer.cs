using UnityEditor;
using UnityEngine;

/// <summary>JunLabel이 붙은 값을 한글 이름으로 그린다.</summary>
[CustomPropertyDrawer(typeof(JunLabelAttribute))]
public class JunLabelDrawer : PropertyDrawer
{
    private GUIContent Label
    {
        get
        {
            var target = (JunLabelAttribute)attribute;
            return new GUIContent(target.label, target.hint);
        }
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) => EditorGUI.PropertyField(position, property, Label, true);
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUI.GetPropertyHeight(property, Label, true);
}
