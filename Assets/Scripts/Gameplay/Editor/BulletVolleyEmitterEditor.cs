using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BulletVolleyEmitter))]
[CanEditMultipleObjects]
public sealed class BulletVolleyEmitterEditor : Editor
{
    private const int BulletLimit = 512;
    private const float PreviewSeconds = 0.5f;

    private static readonly Color OriginColor = new(1f, 0.7f, 0.2f);
    private static readonly Color DirectionColor = new(0.3f, 0.85f, 1f, 0.5f);
    private static readonly Color BulletColor = new(0.3f, 0.85f, 1f);
    private static readonly Color SecondVolleyColor = new(1f, 0.7f, 0.2f, 0.8f);

    private readonly List<Vector2> directions = new();
    private readonly List<Vector2> positions = new();
    private readonly List<(Vector2 StartDirection, float Spread)> fanArcs = new();

    private bool showPreview = true;
    private GameDifficulty previewDifficulty = GameDifficulty.Normal;

    public override void OnInspectorGUI()
    {
        bool emitterChanged = DrawDefaultInspector();

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();
        showPreview = EditorGUILayout.ToggleLeft("Scene Volley Preview", showPreview);

        if (showPreview)
        {
            previewDifficulty = (GameDifficulty)EditorGUILayout.EnumPopup(
                "Preview Difficulty",
                previewDifficulty
            );

            EditorGUILayout.HelpBox(
                "Стрілки й дуги показують перший залп, точки — положення куль через 0,5 с. " +
                "Пунктир показує вісь другого залпу повторювача на цьому GameObject. " +
                "Випадковий розкид, успадкований кут і рух орбіти не враховано.",
                MessageType.None
            );
        }

        if (EditorGUI.EndChangeCheck() || emitterChanged)
        {
            SceneView.RepaintAll();
        }
    }

    private void OnSceneGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        var emitter = (BulletVolleyEmitter)target;

        if (Selection.activeGameObject == emitter.gameObject)
        {
            Handles.BeginGUI();
            bool toggled = GUI.Button(
                new Rect(55f, 10f, 150f, 22f),
                showPreview ? "Hide Volley Preview" : "Show Volley Preview"
            );
            Handles.EndGUI();

            if (toggled)
            {
                showPreview = !showPreview;
                Repaint();
                SceneView.RepaintAll();
            }
        }

        if (!showPreview || Event.current.type != EventType.Repaint)
        {
            return;
        }

        DrawVolleyPreview(emitter);
    }

    private void DrawVolleyPreview(BulletVolleyEmitter emitter)
    {
        Vector3 origin = (Vector2)emitter.transform.position;
        (float firstOffset, float? secondOffset) =
            emitter.TryGetComponent(out BulletVolleyRepeater repeater)
                ? repeater.GetScenePreviewAngleOffsets(emitter, previewDifficulty)
                : (0f, null);

        using var drawingScope = new Handles.DrawingScope(Matrix4x4.identity);

        if (!emitter.TryBuildScenePreview(
            previewDifficulty, firstOffset, PreviewSeconds, BulletLimit, directions,
            positions, fanArcs, out float centerAngle, out bool truncated
        ))
        {
            Handles.Label(origin, $"{previewDifficulty}: залп вимкнено для цієї складності");
            return;
        }

        float originHandleSize = HandleUtility.GetHandleSize(origin);
        float arrowLength = originHandleSize * 0.5f;
        Handles.color = DirectionColor;

        foreach (var (startDirection, spread) in fanArcs)
        {
            Handles.DrawWireArc(origin, Vector3.forward, startDirection, spread, arrowLength);
        }

        foreach (Vector2 direction in directions)
        {
            Vector3 tip = origin + (Vector3)direction * arrowLength;
            Vector3 arrowhead = tip - (Vector3)direction * (arrowLength * 0.12f);
            Vector3 sideways = (Vector3)Vector2.Perpendicular(direction) * (arrowLength * 0.05f);
            Handles.DrawLine(origin, tip);
            Handles.DrawLine(tip, arrowhead + sideways);
            Handles.DrawLine(tip, arrowhead - sideways);
        }

        if (secondOffset.HasValue)
        {
            float secondAngle = centerAngle + (secondOffset.Value - firstOffset);
            Vector3 secondDirection = Quaternion.Euler(0f, 0f, secondAngle) * Vector3.right;
            Vector3 tip = origin + secondDirection * (arrowLength * 1.25f);
            Handles.color = SecondVolleyColor;
            Handles.DrawDottedLine(origin, tip, 4f);
            Handles.Label(tip, "2-й залп");
        }

        Handles.color = BulletColor;

        foreach (Vector2 position in positions)
        {
            Handles.DotHandleCap(
                0, position, Quaternion.identity,
                HandleUtility.GetHandleSize(position) * 0.035f, EventType.Repaint
            );
        }

        Handles.color = OriginColor;
        Handles.DotHandleCap(
            0, origin, Quaternion.identity, originHandleSize * 0.055f, EventType.Repaint
        );

        string label = $"{previewDifficulty} · 0,5 с";

        if (emitter.ScenePreviewUsesBaseAngle)
        {
            label += "\nБез Target: показано Base Angle Degrees";
        }

        if (truncated)
        {
            label += $"\nПоказано перші {BulletLimit} куль";
        }

        Handles.Label(origin, label);
    }
}
