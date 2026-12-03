using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(DifficultyInt))]
[CustomPropertyDrawer(typeof(DifficultyFloat))]
public sealed class DifficultyValueDrawer : PropertyDrawer
{
    private static readonly string[] FieldNames =
    {
        "normal",
        "hard",
        "lunatic"
    };

    private static readonly GUIContent[] ShortLabels =
    {
        new("N", "Normal"),
        new("H", "Hard"),
        new("L", "Lunatic")
    };
private static GUIStyle[] shortLabelStyles;
private static bool cachedDarkSkin;

private static GUIStyle GetShortLabelStyle(int index)
{
    bool darkSkin = EditorGUIUtility.isProSkin;

    if (shortLabelStyles == null || cachedDarkSkin != darkSkin)
    {
        // Для світлої теми використовуємо темніші відтінки.
        shortLabelStyles = new[]
        {
            CreateShortLabelStyle(darkSkin
                ? new Color32(125, 201, 255, 255)
                : new Color32(0, 84, 140, 255)),
            CreateShortLabelStyle(darkSkin
                ? new Color32(255, 202, 108, 255)
                : new Color32(126, 75, 0, 255)),
            CreateShortLabelStyle(darkSkin
                ? new Color32(255, 151, 151, 255)
                : new Color32(158, 40, 57, 255))
        };

        cachedDarkSkin = darkSkin;
    }

    return shortLabelStyles[index];
}

private static GUIStyle CreateShortLabelStyle(Color color)
{
    var style = new GUIStyle(EditorStyles.boldLabel);
    style.normal.textColor = color;
    return style;
}
    public override void OnGUI(
        Rect position,
        SerializedProperty property,
        GUIContent label
    )
    {
        EditorGUI.BeginProperty(position, label, property);

        Rect contentRect = EditorGUI.PrefixLabel(
            position,
            GUIUtility.GetControlID(FocusType.Passive),
            label
        );

        int previousIndent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;

        const float spacing = 4f;
        const float subLabelWidth = 13f;

        float columnWidth =
            (contentRect.width - spacing * (FieldNames.Length - 1)) /
            FieldNames.Length;

        for (int i = 0; i < FieldNames.Length; i++)
        {
            float x = contentRect.x + i * (columnWidth + spacing);

            Rect labelRect = new(
                x,
                contentRect.y,
                subLabelWidth,
                contentRect.height
            );

            Rect fieldRect = new(
                x + subLabelWidth,
                contentRect.y,
                Mathf.Max(10f, columnWidth - subLabelWidth),
                contentRect.height
            );

            EditorGUI.LabelField(
    labelRect,
    ShortLabels[i],
    GetShortLabelStyle(i)
);

            SerializedProperty subProperty =
                property.FindPropertyRelative(FieldNames[i]);

            EditorGUI.PropertyField(
                fieldRect,
                subProperty,
                GUIContent.none
            );
        }

        EditorGUI.indentLevel = previousIndent;
        EditorGUI.EndProperty();
    }
}