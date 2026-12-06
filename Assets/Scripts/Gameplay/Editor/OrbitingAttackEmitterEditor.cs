using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(OrbitingAttackEmitter))]
[CanEditMultipleObjects]
public sealed class OrbitingAttackEmitterEditor : Editor
{
    private const int BulletLimitPerEmitter = 256;
    private const int MaxSamplesPerCurve = 32;
    private const float FallbackFixedDeltaTime = 1f / 60f;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly FieldInfo AttackRootField =
        typeof(OrbitingAttackEmitter).GetField("attackRoot", PrivateInstance);
    private static readonly FieldInfo TargetField =
        typeof(OrbitingAttackEmitter).GetField("target", PrivateInstance);
    private static readonly FieldInfo EmitterCountField =
        typeof(OrbitingAttackEmitter).GetField("emitterCount", PrivateInstance);
    private static readonly FieldInfo VolleyDirectionField =
        typeof(OrbitingAttackEmitter).GetField("volleyDirection", PrivateInstance);
    private static readonly FieldInfo OrbitRadiusField =
        typeof(OrbitingAttackEmitter).GetField("orbitRadius", PrivateInstance);
    private static readonly FieldInfo LaunchTicksField =
        typeof(OrbitingAttackEmitter).GetField("launchTicks", PrivateInstance);
    private static readonly FieldInfo StartAngleDegreesField =
        typeof(OrbitingAttackEmitter).GetField("startAngleDegrees", PrivateInstance);
    private static readonly FieldInfo DegreesPerSecondField =
        typeof(OrbitingAttackEmitter).GetField("degreesPerSecond", PrivateInstance);

    private static readonly Color OrbitRingColor = new(1f, 0.78f, 0.25f, 0.35f);
    private static readonly Color AnchorColor = new(1f, 0.72f, 0.2f, 1f);
    private static readonly Color[] EmitterPalette =
    {
        new(0.25f, 0.92f, 1f, 1f),
        new(1f, 0.45f, 0.55f, 1f),
        new(0.45f, 1f, 0.55f, 1f),
        new(0.88f, 0.5f, 1f, 1f),
        new(1f, 0.85f, 0.3f, 1f)
    };

    private readonly List<Vector2> baseDirections = new();
    private readonly List<Vector2> basePositions = new();
    private readonly List<(Vector2 StartDirection, float Spread)> baseFanArcs = new();

    private readonly List<Vector2> tempDirections = new();
    private readonly List<(Vector2 StartDirection, float Spread)> tempFanArcs = new();
    private readonly List<List<Vector2>> trajectorySamples = new();
    private readonly List<List<Vector2>> notchSamples = new();

    private Vector3[] linePointsBuffer = new Vector3[MaxSamplesPerCurve + 2];

    private bool showPreview = true;
    private bool showTrajectories = true;
    private GameDifficulty previewDifficulty = GameDifficulty.Normal;

    private int previewTicks = 75;
    private int trajectoryHorizonTicks = 90;
    private int notchIntervalTicks = 15;
    private int maxCurvesPerAnchor = 16;

    public override void OnInspectorGUI()
    {
        bool changed = DrawDefaultInspector();

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();

        showPreview = EditorGUILayout.ToggleLeft("Orbit Scene Preview", showPreview);

        if (showPreview)
        {
            EditorGUI.indentLevel++;

            previewDifficulty = (GameDifficulty)EditorGUILayout.EnumPopup(
                "Preview Difficulty",
                previewDifficulty
            );

            float stepSeconds = GetFixedStepSeconds();
            var orbitEmitter = (OrbitingAttackEmitter)target;
            int launchTicks = Mathf.Max(1, ReadInt(LaunchTicksField, orbitEmitter, 45));

            previewTicks = EditorGUILayout.IntSlider(
                new GUIContent(
                    $"Timeline Tick ({previewTicks * stepSeconds:0.00} s)",
                    "Общее время от включения орбиты (0..LaunchTicks — выход якорей, далее — полёт залпа)."
                ),
                previewTicks,
                0,
                300
            );

            DrawQuickButtons(launchTicks);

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

                maxCurvesPerAnchor = EditorGUILayout.IntSlider(
                    "Curves Per Anchor",
                    maxCurvesPerAnchor,
                    2,
                    64
                );
            }

            EditorGUI.indentLevel--;
        }

        if (EditorGUI.EndChangeCheck() || changed)
        {
            SceneView.RepaintAll();
        }
    }

    private void DrawQuickButtons(int launchTicks)
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(EditorGUI.indentLevel * 15f);
        EditorGUILayout.PrefixLabel("Quick Ticks");

        if (GUILayout.Button($"Launch ({launchTicks}t)", EditorStyles.miniButtonLeft))
        {
            previewTicks = launchTicks;
        }

        if (GUILayout.Button("+30t", EditorStyles.miniButtonMid))
        {
            previewTicks = Mathf.Min(300, launchTicks + 30);
        }

        if (GUILayout.Button("+60t", EditorStyles.miniButtonMid))
        {
            previewTicks = Mathf.Min(300, launchTicks + 60);
        }

        if (GUILayout.Button("+120t", EditorStyles.miniButtonRight))
        {
            previewTicks = Mathf.Min(300, launchTicks + 120);
        }

        EditorGUILayout.EndHorizontal();
    }

    private void OnSceneGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        var orbitEmitter = (OrbitingAttackEmitter)target;
        if (orbitEmitter == null)
        {
            return;
        }

        if (Selection.activeGameObject == orbitEmitter.gameObject)
        {
            DrawSceneOverlay();
        }

        if (!showPreview || Event.current.type != EventType.Repaint)
        {
            return;
        }

        DrawOrbitPreview(orbitEmitter);
    }

    private void DrawSceneOverlay()
    {
        Handles.BeginGUI();

        if (GUI.Button(new Rect(55f, 10f, 155f, 22f), showPreview ? "Hide Orbit Preview" : "Show Orbit Preview"))
        {
            showPreview = !showPreview;
            Repaint();
            SceneView.RepaintAll();
        }

        if (showPreview)
        {
            float stepSeconds = GetFixedStepSeconds();
            GUI.Box(new Rect(55f, 36f, 250f, 44f), GUIContent.none, EditorStyles.helpBox);

            GUI.Label(
                new Rect(62f, 38f, 155f, 18f),
                $"Orbit Tick: {previewTicks} ({previewTicks * stepSeconds:0.00} s)",
                EditorStyles.miniLabel
            );

            if (GUI.Button(new Rect(218f, 38f, 38f, 17f), "-5t", EditorStyles.miniButtonLeft))
            {
                previewTicks = Mathf.Max(0, previewTicks - 5);
                Repaint();
                SceneView.RepaintAll();
            }

            if (GUI.Button(new Rect(256f, 38f, 42f, 17f), "+5t", EditorStyles.miniButtonRight))
            {
                previewTicks = Mathf.Min(300, previewTicks + 5);
                Repaint();
                SceneView.RepaintAll();
            }

            EditorGUI.BeginChangeCheck();
            int newTick = Mathf.RoundToInt(
                GUI.HorizontalSlider(new Rect(62f, 58f, 234f, 16f), previewTicks, 0f, 300f)
            );

            if (EditorGUI.EndChangeCheck())
            {
                previewTicks = newTick;
                Repaint();
                SceneView.RepaintAll();
            }
        }

        Handles.EndGUI();
    }

    private void DrawOrbitPreview(OrbitingAttackEmitter orbitEmitter)
    {
        var attackRoot = AttackRootField?.GetValue(orbitEmitter) as GameObject;
        if (attackRoot == null)
        {
            return;
        }

        Vector2 orbitCenter = orbitEmitter.transform.position;
        int count = Mathf.Max(1, ReadInt(EmitterCountField, orbitEmitter, 2));
        float maxRadius = Mathf.Max(0f, ReadFloat(OrbitRadiusField, orbitEmitter, 1.5f));
        int launchTicks = Mathf.Max(1, ReadInt(LaunchTicksField, orbitEmitter, 45));
        float startAngle = ReadFloat(StartAngleDegreesField, orbitEmitter, 0f);
        float degPerSec = ReadFloat(DegreesPerSecondField, orbitEmitter, 90f);
        var directionMode = VolleyDirectionField != null
            ? (OrbitingAttackEmitter.VolleyDirectionMode)VolleyDirectionField.GetValue(orbitEmitter)
            : OrbitingAttackEmitter.VolleyDirectionMode.EmitterSettings;
        var targetTransform = TargetField?.GetValue(orbitEmitter) as Transform;

        float stepSeconds = GetFixedStepSeconds();
        float launchProgress = Mathf.Clamp01(previewTicks / (float)launchTicks);
        float currentRadius = maxRadius * launchProgress;
        int firingTicks = Mathf.Max(0, previewTicks - launchTicks);
        float orbitAngleOffset = firingTicks * degPerSec * stepSeconds;

        using var scope = new Handles.DrawingScope(Matrix4x4.identity);

        Handles.color = OrbitRingColor;
        Handles.DrawWireDisc(orbitCenter, Vector3.forward, maxRadius);
        if (launchProgress < 0.999f && currentRadius > 0.01f)
        {
            Handles.DrawWireDisc(orbitCenter, Vector3.forward, currentRadius);
        }

        BulletVolleyEmitter[] childVolleys =
            attackRoot.GetComponentsInChildren<BulletVolleyEmitter>(true);

        float angleStep = 360f / count;
        float flightSeconds = firingTicks * stepSeconds;

        for (int anchorIndex = 0; anchorIndex < count; anchorIndex++)
        {
            float anchorAngle = startAngle + angleStep * anchorIndex + orbitAngleOffset;
            float anchorRad = anchorAngle * Mathf.Deg2Rad;
            Vector2 anchorPos = orbitCenter + new Vector2(
                Mathf.Cos(anchorRad) * currentRadius,
                Mathf.Sin(anchorRad) * currentRadius
            );

            Handles.color = AnchorColor;
            Handles.DotHandleCap(
                0,
                anchorPos,
                Quaternion.identity,
                HandleUtility.GetHandleSize(anchorPos) * 0.05f,
                EventType.Repaint
            );

            for (int vIndex = 0; vIndex < childVolleys.Length; vIndex++)
            {
                BulletVolleyEmitter volley = childVolleys[vIndex];
                if (volley == null || !volley.enabled)
                {
                    continue;
                }

                Color baseColor = EmitterPalette[vIndex % EmitterPalette.Length];
                DrawVolleyFromAnchor(
                    volley,
                    anchorPos,
                    anchorAngle,
                    directionMode,
                    targetTransform,
                    flightSeconds,
                    stepSeconds,
                    baseColor
                );
            }
        }

        string status = previewTicks < launchTicks
            ? $"{previewDifficulty} · Выход якорей ({previewTicks}/{launchTicks} t)"
            : $"{previewDifficulty} · Залп +{firingTicks} t ({flightSeconds:0.00} s) · Якорей: {count}";

        Handles.Label(orbitCenter + Vector2.up * (maxRadius + 0.25f), status);
    }

    private void DrawVolleyFromAnchor(
        BulletVolleyEmitter volley,
        Vector2 anchorPos,
        float anchorAngle,
        OrbitingAttackEmitter.VolleyDirectionMode directionMode,
        Transform targetTransform,
        float flightSeconds,
        float stepSeconds,
        Color baseColor
    )
    {
        float firstOffset = volley.TryGetComponent(out BulletVolleyRepeater repeater)
            ? repeater.GetScenePreviewAngleOffsets(volley, previewDifficulty).First
            : 0f;

        if (!volley.TryBuildScenePreview(
            previewDifficulty,
            firstOffset,
            flightSeconds,
            BulletLimitPerEmitter,
            baseDirections,
            basePositions,
            baseFanArcs,
            out float previewCenterAngle,
            out _
        ))
        {
            return;
        }

        Vector2 emitterOrigin = volley.transform.position;
        float desiredCenterAngle = ResolveDesiredAngle(
            volley,
            emitterOrigin,
            anchorPos,
            anchorAngle,
            directionMode,
            targetTransform,
            firstOffset,
            previewCenterAngle
        );

        float deltaAngle = desiredCenterAngle - previewCenterAngle;
        float arrowLen = HandleUtility.GetHandleSize(anchorPos) * 0.42f;

        Handles.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.45f);
        foreach (var (startDir, spread) in baseFanArcs)
        {
            Vector2 rotatedStart = Rotate(startDir, deltaAngle);
            Handles.DrawWireArc(anchorPos, Vector3.forward, rotatedStart, spread, arrowLen);
        }

        foreach (Vector2 dir in baseDirections)
        {
            Vector2 rotatedDir = Rotate(dir, deltaAngle);
            Handles.DrawLine(anchorPos, anchorPos + rotatedDir * arrowLen);
        }

        if (showTrajectories && basePositions.Count > 0)
        {
            DrawAnchorTrajectories(
                volley,
                firstOffset,
                emitterOrigin,
                anchorPos,
                deltaAngle,
                flightSeconds,
                stepSeconds,
                baseColor
            );
        }

        Handles.color = baseColor;
        foreach (Vector2 pos in basePositions)
        {
            Vector2 worldPos = TransformPoint(pos, emitterOrigin, anchorPos, deltaAngle);
            Handles.DotHandleCap(
                0,
                worldPos,
                Quaternion.identity,
                HandleUtility.GetHandleSize(worldPos) * 0.034f,
                EventType.Repaint
            );
        }
    }

    private void DrawAnchorTrajectories(
        BulletVolleyEmitter volley,
        float firstOffset,
        Vector2 emitterOrigin,
        Vector2 anchorPos,
        float deltaAngle,
        float currentFlightSeconds,
        float stepSeconds,
        Color baseColor
    )
    {
        float horizonSeconds = Mathf.Max(currentFlightSeconds, trajectoryHorizonTicks * stepSeconds);
        int totalTicks = Mathf.RoundToInt(horizonSeconds / stepSeconds);
        if (totalTicks <= 0)
        {
            return;
        }

        int sampleStep = Mathf.Max(1, Mathf.CeilToInt(totalTicks / (float)MaxSamplesPerCurve));
        int sampleCount = 0;

        for (int t = 0; t <= totalTicks; t += sampleStep)
        {
            List<Vector2> list = GetOrCreateSampleList(trajectorySamples, sampleCount);
            if (!volley.TryBuildScenePreview(
                previewDifficulty,
                firstOffset,
                t * stepSeconds,
                BulletLimitPerEmitter,
                tempDirections,
                list,
                tempFanArcs,
                out _,
                out _
            ))
            {
                break;
            }

            sampleCount++;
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
            for (int t = notchIntervalTicks; t <= totalTicks; t += notchIntervalTicks)
            {
                List<Vector2> list = GetOrCreateSampleList(notchSamples, notchCount);
                if (!volley.TryBuildScenePreview(
                    previewDifficulty,
                    firstOffset,
                    t * stepSeconds,
                    BulletLimitPerEmitter,
                    tempDirections,
                    list,
                    tempFanArcs,
                    out _,
                    out _
                ))
                {
                    break;
                }

                notchCount++;
            }
        }

        int bulletCount = basePositions.Count;
        int stride = bulletCount <= maxCurvesPerAnchor
            ? 1
            : Mathf.CeilToInt(bulletCount / (float)maxCurvesPerAnchor);

        Color curveColor = new(baseColor.r, baseColor.g, baseColor.b, 0.28f);
        Color notchColor = new(baseColor.r, baseColor.g, baseColor.b, 0.6f);

        for (int b = 0; b < bulletCount; b += stride)
        {
            int valid = 0;
            for (int s = 0; s < sampleCount; s++)
            {
                if (b >= trajectorySamples[s].Count)
                {
                    break;
                }

                Vector2 pt = TransformPoint(trajectorySamples[s][b], emitterOrigin, anchorPos, deltaAngle);
                linePointsBuffer[valid++] = new Vector3(pt.x, pt.y, 0f);
            }

            if (valid >= 2)
            {
                Handles.color = curveColor;
                Handles.DrawAAPolyLine(2f, valid, linePointsBuffer);
            }

            Handles.color = notchColor;
            for (int n = 0; n < notchCount; n++)
            {
                if (b >= notchSamples[n].Count)
                {
                    break;
                }

                Vector2 pt = TransformPoint(notchSamples[n][b], emitterOrigin, anchorPos, deltaAngle);
                Handles.DotHandleCap(
                    0,
                    pt,
                    Quaternion.identity,
                    HandleUtility.GetHandleSize(pt) * 0.015f,
                    EventType.Repaint
                );
            }
        }
    }

    private static float ResolveDesiredAngle(
        BulletVolleyEmitter volley,
        Vector2 emitterOrigin,
        Vector2 anchorPos,
        float anchorAngle,
        OrbitingAttackEmitter.VolleyDirectionMode directionMode,
        Transform targetTransform,
        float firstOffset,
        float previewCenterAngle
    )
    {
        if (directionMode == OrbitingAttackEmitter.VolleyDirectionMode.OutwardNormal)
        {
            return anchorAngle;
        }

        if (directionMode == OrbitingAttackEmitter.VolleyDirectionMode.FixedAngle)
        {
            return previewCenterAngle - firstOffset;
        }

        if (!volley.ScenePreviewUsesBaseAngle && targetTransform != null)
        {
            Vector2 targetPos = targetTransform.position;
            Vector2 fromOrigin = targetPos - emitterOrigin;
            Vector2 fromAnchor = targetPos - anchorPos;

            if (fromOrigin.sqrMagnitude > 0.0001f && fromAnchor.sqrMagnitude > 0.0001f)
            {
                float originAim = Mathf.Atan2(fromOrigin.y, fromOrigin.x) * Mathf.Rad2Deg;
                float anchorAim = Mathf.Atan2(fromAnchor.y, fromAnchor.x) * Mathf.Rad2Deg;
                return previewCenterAngle + (anchorAim - originAim);
            }
        }

        return previewCenterAngle;
    }

    private static Vector2 TransformPoint(
        Vector2 point,
        Vector2 oldOrigin,
        Vector2 newOrigin,
        float deltaDegrees
    )
    {
        return newOrigin + Rotate(point - oldOrigin, deltaDegrees);
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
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

    private static int ReadInt(FieldInfo field, object instance, int fallback)
    {
        return field != null ? (int)field.GetValue(instance) : fallback;
    }

    private static float ReadFloat(FieldInfo field, object instance, float fallback)
    {
        return field != null ? (float)field.GetValue(instance) : fallback;
    }
}