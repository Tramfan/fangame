using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyBehaviorSequence))]
public sealed class EnemyBehaviorSequenceEditor : Editor
{
    private readonly List<Waypoint> waypoints = new();
    private int selectedStep;
    private bool pickingPoint;

    private struct Waypoint
    {
        public int StepIndex;
        public Vector2 Anchor;
        public Vector2? Start;
        public Vector2 End;
        public float ArcOffset;
    }

    public override void OnInspectorGUI()
    {
        if (DrawDefaultInspector())
        {
            SceneView.RepaintAll();
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            pickingPoint = false;
            return;
        }

        SerializedProperty steps = serializedObject.FindProperty("steps");

        if (steps.arraySize == 0)
        {
            pickingPoint = false;
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Scene Route", EditorStyles.boldLabel);

        int newStep = EditorGUILayout.IntSlider(
            "Route Step",
            Mathf.Clamp(selectedStep + 1, 1, steps.arraySize),
            1,
            steps.arraySize
        ) - 1;

        if (newStep != selectedStep)
        {
            selectedStep = newStep;
            pickingPoint = false;
            SceneView.RepaintAll();
        }

        BuildRoute(steps, GetRouteOrigin());
        bool editable = waypoints.Exists(point => point.StepIndex == selectedStep);

        if (!editable)
        {
            pickingPoint = false;
            EditorGUILayout.HelpBox(
                "Choose a Move To step with a known world position. " +
                "Player Offset and random targets are resolved during play.",
                MessageType.Info
            );
        }

        using (new EditorGUI.DisabledScope(!editable))
        {
            if (GUILayout.Button(pickingPoint ? "Cancel Pick" : "Pick Point"))
            {
                pickingPoint = !pickingPoint;
                SceneView.RepaintAll();
            }
        }
    }

    private void OnSceneGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        serializedObject.Update();

        SerializedProperty steps = serializedObject.FindProperty("steps");
        Vector3 origin = GetRouteOrigin();
        BuildRoute(steps, origin);

        using var scope = new Handles.DrawingScope(Color.cyan, Matrix4x4.identity);

        foreach (Waypoint point in waypoints)
        {
            Vector3 end = new(point.End.x, point.End.y, origin.z);

            if (point.Start.HasValue)
            {
                Vector2 start = point.Start.Value;
                DrawSegment(new Vector3(start.x, start.y, origin.z), end, point.ArcOffset);
            }

            if (point.StepIndex < 0)
            {
                continue;
            }

            Handles.Label(end, (point.StepIndex + 1).ToString());

            if (point.StepIndex == selectedStep)
            {
                EditPoint(steps.GetArrayElementAtIndex(point.StepIndex), point, end);
            }
            else if (Event.current.type == EventType.Repaint)
            {
                Handles.DotHandleCap(
                    0, end, Quaternion.identity,
                    HandleUtility.GetHandleSize(end) * 0.045f, EventType.Repaint
                );
            }
        }
    }

    private Vector3 GetRouteOrigin()
    {
        var sequence = (EnemyBehaviorSequence)target;
        var movementRoot = serializedObject
            .FindProperty("movementRoot").objectReferenceValue as Transform;

        return movementRoot != null
            ? movementRoot.position
            : sequence.transform.position;
    }

    private void BuildRoute(SerializedProperty steps, Vector2 spawn)
    {
        waypoints.Clear();
        Vector2? current = spawn;

        for (int index = 0; index < steps.arraySize; index++)
        {
            SerializedProperty step = steps.GetArrayElementAtIndex(index);
            var type = (EnemyBehaviorSequence.StepType)
                step.FindPropertyRelative("type").enumValueIndex;

            switch (type)
            {
                case EnemyBehaviorSequence.StepType.Despawn:
                    return;

                case EnemyBehaviorSequence.StepType.MoveRandomInBounds:
                    current = null;
                    break;

                case EnemyBehaviorSequence.StepType.FlyDirection:
                    if (current.HasValue)
                    {
                        float radians = step.FindPropertyRelative("angleDegrees")
                            .floatValue * Mathf.Deg2Rad;
                        Vector2 direction = new(Mathf.Cos(radians), Mathf.Sin(radians));
                        int ticks = Mathf.Max(
                            1, step.FindPropertyRelative("durationTicks").intValue
                        );

                        MotionMath.EvaluateLinear(
                            current.Value,
                            direction,
                            Mathf.Max(0f, step.FindPropertyRelative("initialSpeed").floatValue),
                            step.FindPropertyRelative("acceleration").floatValue,
                            ticks * Time.fixedDeltaTime,
                            out Vector2 end,
                            out _,
                            Mathf.Max(1f, step.FindPropertyRelative("accelerationPower").floatValue),
                            Mathf.Max(0f, step.FindPropertyRelative("minimumSpeed").floatValue)
                        );

                        waypoints.Add(new Waypoint
                        {
                            StepIndex = -1,
                            Start = current,
                            End = end
                        });
                        current = end;
                    }

                    break;

                case EnemyBehaviorSequence.StepType.MoveTo:
                    var space = (EnemyBehaviorSequence.PositionSpace)
                        step.FindPropertyRelative("positionSpace").enumValueIndex;

                    Vector2? anchor = space switch
                    {
                        EnemyBehaviorSequence.PositionSpace.World => Vector2.zero,
                        EnemyBehaviorSequence.PositionSpace.SpawnOffset => spawn,
                        EnemyBehaviorSequence.PositionSpace.StepOffset => current,
                        _ => null
                    };

                    if (!anchor.HasValue)
                    {
                        current = null;
                        break;
                    }

                    Vector2 destination = anchor.Value +
                        step.FindPropertyRelative("position").vector2Value;

                    waypoints.Add(new Waypoint
                    {
                        StepIndex = index,
                        Anchor = anchor.Value,
                        Start = current,
                        End = destination,
                        ArcOffset = step.FindPropertyRelative("arcOffset").floatValue
                    });
                    current = destination;
                    break;
            }
        }
    }

    private void EditPoint(SerializedProperty step, Waypoint point, Vector3 end)
    {
        if (pickingPoint)
        {
            Event input = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive);

            if (input.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(control);
            }
            else if (input.type == EventType.KeyDown && input.keyCode == KeyCode.Escape)
            {
                pickingPoint = false;
                input.Use();
                Repaint();
                SceneView.RepaintAll();
            }
            else if (input.type == EventType.MouseDown &&
                     input.button == 0 && !input.alt &&
                     GUIUtility.hotControl == 0)
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(input.mousePosition);
                var plane = new Plane(Vector3.forward, end);

                if (plane.Raycast(ray, out float distance))
                {
                    pickingPoint = false;
                    input.Use();
                    SavePoint(step, point.Anchor, ray.GetPoint(distance));
                    Repaint();
                }
            }

            return;
        }

        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.Slider2D(
            end,
            Vector3.forward,
            Vector3.right,
            Vector3.up,
            HandleUtility.GetHandleSize(end) * 0.09f,
            Handles.RectangleHandleCap,
            0f
        );

        if (EditorGUI.EndChangeCheck())
        {
            SavePoint(step, point.Anchor, moved);
        }
    }

    private void SavePoint(SerializedProperty step, Vector2 anchor, Vector3 world)
    {
        step.FindPropertyRelative("position").vector2Value = (Vector2)world - anchor;
        serializedObject.ApplyModifiedProperties();
        SceneView.RepaintAll();
    }

    private static void DrawSegment(Vector3 start, Vector3 end, float arcOffset)
    {
        Vector3 travel = end - start;

        if (arcOffset == 0f || travel.sqrMagnitude <= 0.00000001f)
        {
            Handles.DrawLine(start, end);
            return;
        }

        Vector3 bend = Vector3.Cross(Vector3.forward, travel.normalized)
            * (arcOffset * 4f / 3f);

        Handles.DrawBezier(
            start, end,
            start + travel / 3f + bend,
            end - travel / 3f + bend,
            Handles.color, null, 2f
        );
    }
}