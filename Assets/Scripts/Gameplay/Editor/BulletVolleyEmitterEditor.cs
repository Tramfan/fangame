using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BulletVolleyEmitter))]
[CanEditMultipleObjects]
public sealed class BulletVolleyEmitterEditor : Editor
{
    private const int BulletLimit = 512;
    private const int MaxSamplesPerCurve = 36;
    private const float FallbackFixedDeltaTime = 1f / 60f;

    private static readonly Color OriginColor = new(1f, 0.7f, 0.2f);
    private static readonly Color SecondVolleyColor = new(1f, 0.7f, 0.2f, 0.8f);
    private static readonly Color[] GroupPalette =
    {
        new(0.25f, 0.92f, 1f, 1f),
        new(1f, 0.5f, 0.35f, 0.9f),
        new(0.45f, 1f, 0.55f, 0.9f),
        new(0.92f, 0.5f, 1f, 0.9f),
        new(1f, 0.88f, 0.3f, 0.9f)
    };

    private readonly List<Vector2> directions = new();
    private readonly List<Vector2> currentPositions = new();
    private readonly List<(Vector2 StartDirection, float Spread)> fanArcs = new();

    private readonly List<Vector2> tempDirections = new();
    private readonly List<(Vector2 StartDirection, float Spread)> tempFanArcs = new();
    private readonly List<List<Vector2>> trajectorySamples = new();
    private readonly List<List<Vector2>> notchSamples = new();

    private Vector3[] linePointsBuffer = new Vector3[MaxSamplesPerCurve + 2];

    private bool showPreview = true;
    private bool includeSiblingEmitters = true;
    private bool showTrajectories = true;
    private GameDifficulty previewDifficulty = GameDifficulty.Normal;

    private int previewTicks = 30;
    private int trajectoryHorizonTicks = 90;
    private int notchIntervalTicks = 15;
    private int maxTrajectoryCurves = 36;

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
            EditorGUI.indentLevel++;

            includeSiblingEmitters = EditorGUILayout.Toggle(
                new GUIContent(
                    "Preview Group Emitters",
                    "Отрисовывать все соседние активные BulletVolleyEmitter под тем же родительским объектом."
                ),
                includeSiblingEmitters
            );

            previewDifficulty = (GameDifficulty)EditorGUILayout.EnumPopup(
                "Preview Difficulty",
                previewDifficulty
            );

            float stepSeconds = GetFixedStepSeconds();
            previewTicks = EditorGUILayout.IntSlider(
                new GUIContent($"Preview Tick ({previewTicks * stepSeconds:0.00} s)"),
                previewTicks,
                0,
                240
            );

            DrawTickPresetButtons();

            EditorGUILayout.Space(4f);
            showTrajectories = EditorGUILayout.Toggle("Trajectory Curves", showTrajectories);

            if (showTrajectories)
            {
                trajectoryHorizonTicks = EditorGUILayout.IntSlider(
                    "Horizon (Ticks)",
                    trajectoryHorizonTicks,
                    15,
                    240
                );

                notchIntervalTicks = EditorGUILayout.IntSlider(
                    "Tick Notch Step",
                    notchIntervalTicks,
                    0,
                    60
                );

                maxTrajectoryCurves = EditorGUILayout.IntSlider(
                    "Max Curves",
                    maxTrajectoryCurves,
                    4,
                    128
                );
            }

            EditorGUI.indentLevel--;
        }

        if (EditorGUI.EndChangeCheck() || emitterChanged)
        {
            SceneView.RepaintAll();
        }
    }

    private void DrawTickPresetButtons()
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(EditorGUI.indentLevel * 15f);
        EditorGUILayout.PrefixLabel("Quick Ticks");

        if (GUILayout.Button("0t", EditorStyles.miniButtonLeft))
        {
            previewTicks = 0;
        }

        if (GUILayout.Button("15t", EditorStyles.miniButtonMid))
        {
            previewTicks = 15;
        }

        if (GUILayout.Button("30t", EditorStyles.miniButtonMid))
        {
            previewTicks = 30;
        }

        if (GUILayout.Button("60t", EditorStyles.miniButtonMid))
        {
            previewTicks = 60;
        }

        if (GUILayout.Button("120t", EditorStyles.miniButtonRight))
        {
            previewTicks = 120;
        }

        EditorGUILayout.EndHorizontal();
    }

    private void OnSceneGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        var primaryEmitter = (BulletVolleyEmitter)target;

        if (Selection.activeGameObject == primaryEmitter.gameObject)
        {
            DrawSceneOverlayControls();
        }

        if (!showPreview || Event.current.type != EventType.Repaint)
        {
            return;
        }

        using var drawingScope = new Handles.DrawingScope(Matrix4x4.identity);

        DrawSingleEmitterPreview(primaryEmitter, GroupPalette[0], isPrimary: true);

        if (includeSiblingEmitters && primaryEmitter.transform.parent != null)
        {
            BulletVolleyEmitter[] groupEmitters =
                primaryEmitter.transform.parent.GetComponentsInChildren<BulletVolleyEmitter>(false);

            int colorIndex = 1;
            foreach (BulletVolleyEmitter sibling in groupEmitters)
            {
                if (sibling == null || sibling == primaryEmitter)
                {
                    continue;
                }

                Color color = GroupPalette[colorIndex % GroupPalette.Length];
                colorIndex++;
                DrawSingleEmitterPreview(sibling, color, isPrimary: false);
            }
        }
    }

    private void DrawSceneOverlayControls()
    {
        Handles.BeginGUI();

        if (GUI.Button(new Rect(55f, 10f, 150f, 22f), showPreview ? "Hide Volley Preview" : "Show Volley Preview"))
        {
            showPreview = !showPreview;
            Repaint();
            SceneView.RepaintAll();
        }

        if (showPreview)
        {
            float stepSeconds = GetFixedStepSeconds();
            GUI.Box(new Rect(55f, 36f, 240f, 64f), GUIContent.none, EditorStyles.helpBox);

            GUI.Label(
                new Rect(62f, 38f, 145f, 18f),
                $"Tick: {previewTicks} ({previewTicks * stepSeconds:0.00} s)",
                EditorStyles.miniLabel
            );

            if (GUI.Button(new Rect(208f, 38f, 38f, 17f), "-5t", EditorStyles.miniButtonLeft))
            {
                previewTicks = Mathf.Max(0, previewTicks - 5);
                Repaint();
                SceneView.RepaintAll();
            }

            if (GUI.Button(new Rect(246f, 38f, 42f, 17f), "+5t", EditorStyles.miniButtonRight))
            {
                previewTicks = Mathf.Min(240, previewTicks + 5);
                Repaint();
                SceneView.RepaintAll();
            }

            EditorGUI.BeginChangeCheck();
            int newTick = Mathf.RoundToInt(
                GUI.HorizontalSlider(new Rect(62f, 58f, 224f, 16f), previewTicks, 0f, 240f)
            );
            bool newGroup = GUI.Toggle(
                new Rect(62f, 77f, 224f, 18f),
                includeSiblingEmitters,
                "Show All Emitters in Group"
            );

            if (EditorGUI.EndChangeCheck())
            {
                previewTicks = newTick;
                includeSiblingEmitters = newGroup;
                Repaint();
                SceneView.RepaintAll();
            }
        }

        Handles.EndGUI();
    }

    private void DrawSingleEmitterPreview(
        BulletVolleyEmitter emitter,
        Color mainColor,
        bool isPrimary
    )
    {
        Vector3 origin = (Vector2)emitter.transform.position;
        (float firstOffset, float? secondOffset) =
            emitter.TryGetComponent(out BulletVolleyRepeater repeater)
                ? repeater.GetScenePreviewAngleOffsets(emitter, previewDifficulty)
                : (0f, null);

        float stepSeconds = GetFixedStepSeconds();
        float currentPreviewSeconds = previewTicks * stepSeconds;

        if (!emitter.TryBuildScenePreview(
            previewDifficulty,
            firstOffset,
            currentPreviewSeconds,
            BulletLimit,
            directions,
            currentPositions,
            fanArcs,
            out float centerAngle,
            out bool truncated
        ))
        {
            if (isPrimary)
            {
                Handles.Label(origin, $"{previewDifficulty}: залп отключён для этой сложности");
            }
            return;
        }

        float originHandleSize = HandleUtility.GetHandleSize(origin);
        float arrowLength = originHandleSize * 0.5f;
        Handles.color = new Color(mainColor.r, mainColor.g, mainColor.b, 0.45f);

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

        if (isPrimary && secondOffset.HasValue)
        {
            float secondAngle = centerAngle + (secondOffset.Value - firstOffset);
            Vector3 secondDirection = Quaternion.Euler(0f, 0f, secondAngle) * Vector3.right;
            Vector3 tip = origin + secondDirection * (arrowLength * 1.25f);
            Handles.color = SecondVolleyColor;
            Handles.DrawDottedLine(origin, tip, 4f);
            Handles.Label(tip, "2-й залп");
        }

        if (showTrajectories && currentPositions.Count > 0)
        {
            DrawTrajectoryCurves(emitter, firstOffset, stepSeconds, mainColor);
        }

        Handles.color = mainColor;

        foreach (Vector2 position in currentPositions)
        {
            Handles.DotHandleCap(
                0,
                position,
                Quaternion.identity,
                HandleUtility.GetHandleSize(position) * (isPrimary ? 0.038f : 0.032f),
                EventType.Repaint
            );
        }

        Handles.color = OriginColor;
        Handles.DotHandleCap(
            0,
            origin,
            Quaternion.identity,
            originHandleSize * 0.05f,
            EventType.Repaint
        );

        if (isPrimary)
        {
            string label = $"{previewDifficulty} · {previewTicks} тиков ({currentPreviewSeconds:0.00} с)";

            if (emitter.ScenePreviewUsesBaseAngle)
            {
                label += "\nБез Target: показано Base Angle Degrees";
            }

            if (truncated)
            {
                label += $"\nПоказаны первые {BulletLimit} пуль";
            }

            Handles.Label(origin, label);
        }
    }

    private void DrawTrajectoryCurves(
        BulletVolleyEmitter emitter,
        float firstOffset,
        float stepSeconds,
        Color mainColor
    )
    {
        int totalHorizon = Mathf.Max(previewTicks, trajectoryHorizonTicks);
        if (totalHorizon <= 0)
        {
            return;
        }

        int sampleStep = Mathf.Max(1, Mathf.CeilToInt(totalHorizon / (float)MaxSamplesPerCurve));
        int sampleCount = 0;

        for (int tick = 0; tick <= totalHorizon; tick += sampleStep)
        {
            List<Vector2> sampleList = GetOrCreateSampleList(trajectorySamples, sampleCount);
            if (!SamplePositionsAtTick(emitter, firstOffset, tick * stepSeconds, sampleList))
            {
                break;
            }

            sampleCount++;
        }

        if (sampleCount > 0 && (totalHorizon % sampleStep) != 0)
        {
            List<Vector2> endList = GetOrCreateSampleList(trajectorySamples, sampleCount);
            if (SamplePositionsAtTick(emitter, firstOffset, totalHorizon * stepSeconds, endList))
            {
                sampleCount++;
            }
        }

        if (sampleCount < 2)
        {
            return;
        }

        if (linePointsBuffer.Length < sampleCount)
        {
            linePointsBuffer = new Vector3[sampleCount + 4];
        }

        int notchCount = 0;
        if (notchIntervalTicks > 0)
        {
            for (int tick = notchIntervalTicks; tick <= totalHorizon; tick += notchIntervalTicks)
            {
                List<Vector2> notchList = GetOrCreateSampleList(notchSamples, notchCount);
                if (!SamplePositionsAtTick(emitter, firstOffset, tick * stepSeconds, notchList))
                {
                    break;
                }

                notchCount++;
            }
        }

        int bulletCount = currentPositions.Count;
        int stride = bulletCount <= maxTrajectoryCurves
            ? 1
            : Mathf.CeilToInt(bulletCount / (float)maxTrajectoryCurves);

        Color curveColor = new(mainColor.r, mainColor.g, mainColor.b, 0.30f);
        Color notchColor = new(mainColor.r, mainColor.g, mainColor.b, 0.65f);

        for (int bulletIndex = 0; bulletIndex < bulletCount; bulletIndex += stride)
        {
            DrawSingleBulletCurve(bulletIndex, sampleCount, notchCount, curveColor, notchColor);
        }

        if (stride > 1 && (bulletCount - 1) % stride != 0)
        {
            DrawSingleBulletCurve(bulletCount - 1, sampleCount, notchCount, curveColor, notchColor);
        }
    }

    private void DrawSingleBulletCurve(
        int bulletIndex,
        int sampleCount,
        int notchCount,
        Color curveColor,
        Color notchColor
    )
    {
        int validPoints = 0;

        for (int s = 0; s < sampleCount; s++)
        {
            List<Vector2> sample = trajectorySamples[s];
            if (bulletIndex >= sample.Count)
            {
                break;
            }

            Vector2 pt = sample[bulletIndex];
            linePointsBuffer[validPoints++] = new Vector3(pt.x, pt.y, 0f);
        }

        if (validPoints >= 2)
        {
            Handles.color = curveColor;
            Handles.DrawAAPolyLine(2.2f, validPoints, linePointsBuffer);
        }

        if (notchCount > 0)
        {
            Handles.color = notchColor;

            for (int n = 0; n < notchCount; n++)
            {
                List<Vector2> notch = notchSamples[n];
                if (bulletIndex >= notch.Count)
                {
                    break;
                }

                Vector2 pt = notch[bulletIndex];
                Handles.DotHandleCap(
                    0,
                    pt,
                    Quaternion.identity,
                    HandleUtility.GetHandleSize(pt) * 0.017f,
                    EventType.Repaint
                );
            }
        }
    }

    private bool SamplePositionsAtTick(
        BulletVolleyEmitter emitter,
        float firstOffset,
        float seconds,
        List<Vector2> outputPositions
    )
    {
        return emitter.TryBuildScenePreview(
            previewDifficulty,
            firstOffset,
            seconds,
            BulletLimit,
            tempDirections,
            outputPositions,
            tempFanArcs,
            out _,
            out _
        );
    }

    private static List<Vector2> GetOrCreateSampleList(List<List<Vector2>> pool, int index)
    {
        while (pool.Count <= index)
        {
            pool.Add(new List<Vector2>(64));
        }

        return pool[index];
    }

    private static float GetFixedStepSeconds()
    {
        return Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : FallbackFixedDeltaTime;
    }
}