using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
#endif

[DisallowMultipleComponent]
public sealed class BulletVolleyEmitter : MonoBehaviour
{
    public enum VolleyShape
    {
        Ring,
        Fan
    }

    [Header("References")]
    [SerializeField]
    private BulletPool bulletPool;

[Header("Difficulty")]
    [SerializeField]
    [Tooltip("Минимальная сложность, на которой срабатывает этот эмиттер.")]
    private GameDifficulty minimumDifficulty = GameDifficulty.Normal;

    [Header("Appearance")]
    [SerializeField]
    private BulletStyleDefinition bulletStyle;

    [SerializeField]
    private BulletColorPreset bulletColor = BulletColorPreset.Custom;

    [SerializeField]
    [Tooltip("Используется, если выбран Bullet Color = Custom.")]
    private Color bulletTint = Color.white;

    [Header("Spawn Appearance")]
    [SerializeField, Min(0f)]
    [Tooltip("Відстань від точки появи до початку проявлення кулі.")]
    private float spawnHiddenDistance;

    [SerializeField, Min(0f)]
    [Tooltip("Відстань, за яку куля стає повністю видимою та небезпечною.")]
    private float spawnFadeDistance;

    [Header("Volley")]
    [SerializeField]
    private VolleyShape shape = VolleyShape.Ring;

    [SerializeField]
    private DifficultyInt bulletCount = new(12, 16, 22);

    [SerializeField]
    private DifficultyFloat bulletSpeed = new(2.2f, 2.5f, 3.0f);

    [SerializeField]
    private float baseAngleDegrees = -90f;

    [SerializeField]
    private DifficultyFloat fanSpreadDegrees = new(50f, 60f, 75f);

    [Header("Speed Layers")]
    [SerializeField]
    [Tooltip("Кількість куль із різними швидкостями в кожному напрямку.")]
    private DifficultyInt speedLayerCount = new(1);

    [SerializeField]
    [Tooltip("Приріст початкової швидкості між сусідніми шарами.")]
    private DifficultyFloat speedLayerStep = new(0.5f);

    [Header("Petal Speed")]
    [SerializeField, Min(1)]
    [Tooltip("Кількість максимумів швидкості за повний оберт.")]
    private int petalCount = 5;

    [SerializeField, Min(0f)]
    [Tooltip("Максимальне відхилення від Bullet Speed. Нуль вимикає пелюстки.")]
    private float petalSpeedAmplitude;

    [SerializeField, Min(1f)]
    [Tooltip("Одиниця дає косинус. Більші значення звужують вершини пелюсток.")]
    private float petalPower = 1f;

    [Header("Random Variation")]
    [SerializeField, Min(0)]
    private int bulletCountJitter;

    [SerializeField, Min(0f)]
    private float angleJitterDegrees;

    [SerializeField, Min(0f)]
    private float speedJitter;

    [Header("Groups")]
    [SerializeField]
    private DifficultyInt groupCount = new(1);

    [SerializeField]
    private float groupAngleStepDegrees = 30f;

    [Header("Aiming")]
    [SerializeField]
    private bool aimAtPlayer;

    [SerializeField]
    private Transform target;

    [Header("Bullet Movement")]
    [SerializeField]
    private BulletMotionDefinition bulletMotion;

    [Header("Child Volley")]
    [SerializeField]
    private BulletVolleyEmitter childEmitter;

    [SerializeField]
    private DifficultyInt childVolleyDelayTicks = new(45);

    [SerializeField]
    private bool returnAfterChildVolley = true;

    private bool overrideOrbitDirection;
    private Transform orbitCenter;
    private Transform orbitAnchor;

    internal bool AimsAtPlayer => aimAtPlayer;

    internal void ConfigureOrbitDirection(
        bool overrideDirection,
        Transform center,
        Transform outwardAnchor
    )
    {
        overrideOrbitDirection = overrideDirection;
        orbitCenter = center;
        orbitAnchor = outwardAnchor;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public void SetBulletPool(BulletPool newBulletPool)
    {
        bulletPool = newBulletPool;
    }

    public void Fire(float angleOffsetDegrees = 0f)
    {
        FireAt(
            transform.position,
            transform.root,
            angleOffsetDegrees,
            fromEmitter: true
        );
    }

    public bool FireAt(
        Vector2 origin,
        Transform source,
        float angleOffsetDegrees = 0f
    )
    {
        return FireAt(
            origin,
            source,
            angleOffsetDegrees,
            fromEmitter: false
        );
    }

    private bool FireAt(
        Vector2 origin,
        Transform source,
        float angleOffsetDegrees,
        bool fromEmitter
    )
    {
        if (!Application.isPlaying || !isActiveAndEnabled)
        {
            return false;
        }

        GameDifficulty difficulty = GameRunContext.Difficulty;

        if (difficulty < minimumDifficulty)
        {
            return false;
        }

        if (bulletPool == null)
        {
            Debug.LogError(
                "Bullet Volley Emitter has no Bullet Pool assigned.",
                this
            );
            return false;
        }

        float directionAngle = baseAngleDegrees;

        if (fromEmitter && overrideOrbitDirection)
        {
            // Повторювач задає ритм, а вісь залпу задає режим орбіти.
            angleOffsetDegrees = 0f;

            if (orbitCenter != null && orbitAnchor != null)
            {
                Vector2 outward = orbitAnchor.position - orbitCenter.position;

                if (outward.sqrMagnitude > 0f)
                {
                    directionAngle =
                        Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg;
                }
            }
        }
        else if (aimAtPlayer)
        {
            if (target == null)
            {
                Debug.LogError(
                    "Bullet Volley Emitter has no target assigned.",
                    this
                );
                return false;
            }

            directionAngle = GetAimAngle(origin);
        }

        GameplayRandom random = GameplayRandom.Instance;
        int count = bulletCount.ResolveMin(difficulty, 1);

        if (random != null && bulletCountJitter > 0)
        {
            int minCount = Mathf.Max(1, count - bulletCountJitter);

            int maxCount = (int)System.Math.Min(
                (long)count + bulletCountJitter,
                int.MaxValue - 1L
            );

            // Верхня межа цілочисельного Range не входить у діапазон.
            count = random.Range(minCount, maxCount + 1);
        }

        int groups = groupCount.ResolveMin(difficulty, 1);
        int layers = speedLayerCount.ResolveMin(difficulty, 1);
        float layerSpeedStep = speedLayerStep.ResolveMin(difficulty, 0f);
        float resolvedBaseSpeed = bulletSpeed.ResolveMin(difficulty, 0f);
        int resolvedChildDelay = childVolleyDelayTicks.ResolveMin(difficulty, 1);
        Color resolvedTint = BulletColorUtility.Resolve(bulletColor, bulletTint);

        float centerAngle = directionAngle + angleOffsetDegrees;
        GetVolleyAngles(
            difficulty,
            count,
            centerAngle,
            out float firstAngle,
            out float bulletAngleStep
        );
        float firstRelativeAngle = firstAngle - centerAngle;

        bool spawnedAny = false;

        for (int groupIndex = 0; groupIndex < groups; groupIndex++)
        {
            float groupAngleOffset =
                groupAngleStepDegrees * groupIndex;

            for (int bulletIndex = 0;
                 bulletIndex < count;
                 bulletIndex++)
            {
                float angleFromFirst = bulletAngleStep * bulletIndex;

                // Усі шари одного стека мають спільний напрямок.
                float angle =
                    firstAngle +
                    groupAngleOffset +
                    angleFromFirst +
                    RandomOffset(random, angleJitterDegrees);

                Vector2 direction = DirectionFromAngle(angle);

                float petalOffset = GetPetalSpeedOffset(firstRelativeAngle + angleFromFirst);

                // Спільна випадкова поправка зберігає крок швидкості.
                float stackBaseSpeed = Mathf.Max(
                    0f,
                    resolvedBaseSpeed + petalOffset + RandomOffset(random, speedJitter)
                );

                for (int layerIndex = 0;
                     layerIndex < layers;
                     layerIndex++)
                {
                    float speed =
                        stackBaseSpeed +
                        layerSpeedStep * layerIndex;

                    Bullet bullet = bulletPool.Spawn(
                        origin,
                        direction,
                        speed,
                        source,
                        style: bulletStyle,
                        tint: resolvedTint,
                        motion: bulletMotion
                    );

                    if (bullet == null)
                    {
                        return spawnedAny;
                    }

                    bullet.ConfigureSpawnAppearance(
                        spawnHiddenDistance,
                        spawnFadeDistance
                    );

                    spawnedAny = true;

                    if (childEmitter != null)
                    {
                        bullet.ArmTimedVolley(
                            childEmitter,
                            resolvedChildDelay,
                            returnAfterChildVolley
                        );
                    }
                }
            }
        }

        return spawnedAny;
    }

    private float GetAimAngle(Vector2 origin)
    {
        Vector2 toTarget = (Vector2)target.position - origin;

        return toTarget.sqrMagnitude > 0.000001f
            ? Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg
            : baseAngleDegrees;
    }

    private void GetVolleyAngles(
        GameDifficulty difficulty,
        int count,
        float centerAngle,
        out float firstAngle,
        out float angleStep
    )
    {
        firstAngle = centerAngle;
        angleStep = 0f;

        if (shape == VolleyShape.Ring)
        {
            angleStep = 360f / count;
        }
        else if (count > 1)
        {
            float spread = fanSpreadDegrees.ResolveClamped(difficulty, 0f, 360f);
            firstAngle -= spread * 0.5f;
            angleStep = spread / (count - 1);
        }
    }

    private static Vector2 DirectionFromAngle(float angle)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private float GetPetalSpeedOffset(float relativeAngle)
    {
        if (petalSpeedAmplitude <= 0f)
        {
            return 0f;
        }

        // Профіль обертається разом із групою і використовує кут до випадкового розкиду.
        float phase = relativeAngle * Mathf.Deg2Rad * Mathf.Max(1, petalCount);
        float wave = Mathf.Cos(phase);

        if (petalPower > 1f)
        {
            // Перетворюємо [−1, 1] на [0, 1] і назад, зберігаючи межі амплітуди.
            float crest = (wave + 1f) * 0.5f;
            wave = 2f * Mathf.Pow(crest, petalPower) - 1f;
        }

        return petalSpeedAmplitude * wave;
    }

#if UNITY_EDITOR
    public bool ScenePreviewUsesBaseAngle => aimAtPlayer && target == null;

    public bool TryBuildScenePreview(
        GameDifficulty difficulty,
        float angleOffsetDegrees,
        float ageSeconds,
        int bulletLimit,
        List<Vector2> directions,
        List<Vector2> positions,
        List<(Vector2 StartDirection, float Spread)> fanArcs,
        out float centerAngle,
        out bool truncated
    )
    {
        directions.Clear();
        positions.Clear();
        fanArcs.Clear();
        centerAngle = 0f;
        truncated = false;

        if (difficulty < minimumDifficulty)
        {
            return false;
        }

        // Показуємо номінальну геометрію залпу без випадкових поправок.
        Vector2 origin = transform.position;
        centerAngle = aimAtPlayer && target != null
            ? GetAimAngle(origin)
            : baseAngleDegrees;
        centerAngle += angleOffsetDegrees;
        int count = bulletCount.ResolveMin(difficulty, 1);
        int groups = groupCount.ResolveMin(difficulty, 1);
        int layers = speedLayerCount.ResolveMin(difficulty, 1);
        float baseSpeed = bulletSpeed.ResolveMin(difficulty, 0f);
        float layerStep = speedLayerStep.ResolveMin(difficulty, 0f);
        GetVolleyAngles(
            difficulty, count, centerAngle, out float firstAngle, out float angleStep
        );
        float fanSpread = shape == VolleyShape.Fan ? angleStep * (count - 1) : 0f;
        float firstRelativeAngle = firstAngle - centerAngle;

        for (int groupIndex = 0; groupIndex < groups; groupIndex++)
        {
            float groupOffset = groupAngleStepDegrees * groupIndex;

            for (int bulletIndex = 0; bulletIndex < count; bulletIndex++)
            {
                if (positions.Count >= bulletLimit)
                {
                    truncated = true;
                    return true;
                }

                float angleFromFirst = angleStep * bulletIndex;
                float angle = firstAngle + groupOffset + angleFromFirst;
                Vector2 direction = DirectionFromAngle(angle).normalized;
                directions.Add(direction);

                if (bulletIndex == 0 && fanSpread > 0f)
                {
                    fanArcs.Add((direction, fanSpread));
                }

                float petalOffset = GetPetalSpeedOffset(firstRelativeAngle + angleFromFirst);
                float stackBaseSpeed = Mathf.Max(0f, baseSpeed + petalOffset);
                int visibleLayers = Mathf.Min(layers, bulletLimit - positions.Count);

                for (int layerIndex = 0; layerIndex < visibleLayers; layerIndex++)
                {
                    float speed = stackBaseSpeed + layerStep * layerIndex;
                    positions.Add(
                        EvaluatePreviewPosition(origin, direction, speed, ageSeconds)
                    );
                }

                if (visibleLayers < layers)
                {
                    truncated = true;
                    return true;
                }
            }
        }

        return true;
    }

    private Vector2 EvaluatePreviewPosition(
        Vector2 origin,
        Vector2 direction,
        float speed,
        float ageSeconds
    )
    {
        if (bulletMotion == null)
        {
            return origin + direction * (speed * ageSeconds);
        }

        Vector2 position;

        switch (bulletMotion.MotionType)
        {
            case BulletMotionType.Sine:
                MotionMath.EvaluateSine(
                    origin, direction, speed, bulletMotion.SineAmplitude,
                    bulletMotion.SinePeriodSeconds, ageSeconds, out position, out _,
                    acceleration: bulletMotion.Acceleration,
                    accelerationPower: bulletMotion.AccelerationPower,
                    minimumSpeed: bulletMotion.MinimumSpeed
                );
                break;

            case BulletMotionType.Spiral:
                MotionMath.EvaluateSpiral(
                    origin, direction, speed, bulletMotion.SpiralAngularSpeedDegreesPerSecond,
                    ageSeconds, out position, out _,
                    acceleration: bulletMotion.Acceleration,
                    accelerationPower: bulletMotion.AccelerationPower,
                    minimumSpeed: bulletMotion.MinimumSpeed
                );
                break;

            default:
                MotionMath.EvaluateLinear(
                    origin, direction, speed, bulletMotion.Acceleration, ageSeconds,
                    out position, out _,
                    accelerationPower: bulletMotion.AccelerationPower,
                    minimumSpeed: bulletMotion.MinimumSpeed
                );
                break;
        }

        return position;
    }
#endif

    private static float RandomOffset(
        GameplayRandom random,
        float maximum
    )
    {
        if (random == null || maximum <= 0f)
        {
            return 0f;
        }

        return random.Range(-maximum, maximum);
    }

    [ContextMenu("Fire Test Volley")]
    private void FireTestVolley()
    {
        Fire();
    }
}
