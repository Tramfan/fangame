using UnityEngine;

[DisallowMultipleComponent]
public sealed class BulletVolleyRepeater : MonoBehaviour
{
    [Header("Volley")]
    [SerializeField]
    private BulletVolleyEmitter volleyEmitter;

    [Header("Timing")]
    [SerializeField]
    private bool playOnEnable = true;

    [SerializeField, Min(0)]
    private int initialDelayTicks;

    [SerializeField]
    [Tooltip("Keep firing until stopped or disabled.")]
    private bool repeatForever;

    [SerializeField]
    private DifficultyInt repeatCount = new(5);

    [SerializeField]
    private DifficultyInt intervalTicks = new(18, 15, 11);

    [SerializeField]
    [Tooltip("Ticks from the last volley of a series to the next series.")]
    private DifficultyInt seriesDelayTicks = new(75, 60, 45);

    [Header("Rotation By Volley")]
    [SerializeField]
    private float initialAngleOffsetDegrees;

    [SerializeField]
    private float angleStepDegrees = 7f;

    [Header("Rotation By Time")]
    [SerializeField]
    [Tooltip("Degrees per second. Positive: counterclockwise.")]
    private float rotationSpeedDegreesPerSecond;

    private bool isRunning;
    private int firedCount;
    private int ticksUntilFire;
    private int elapsedTicks;
    private float inheritedAngleOffset;

    public bool IsRunning => isRunning;

    public int ElapsedTicks => elapsedTicks;

    public float ElapsedSeconds =>
        elapsedTicks * Time.fixedDeltaTime;

    private void OnEnable()
    {
        Stop();

        if (playOnEnable)
        {
            Play();
        }
    }

    private void OnDisable()
    {
        Stop();
    }

    public void Play(float angleOffsetDegrees = 0f)
    {
        Stop();

        if (!Application.isPlaying || !isActiveAndEnabled)
        {
            return;
        }

        if (volleyEmitter == null)
        {
            Debug.LogError(
                "Bullet Volley Repeater has no Volley Emitter assigned.",
                this
            );

            return;
        }

        inheritedAngleOffset = angleOffsetDegrees;
        ticksUntilFire = Mathf.Max(0, initialDelayTicks);
        isRunning = true;
    }

    public void Stop()
    {
        isRunning = false;
        firedCount = 0;
        ticksUntilFire = 0;
        elapsedTicks = 0;
        inheritedAngleOffset = 0f;
    }

    private void FixedUpdate()
    {
        if (!isRunning)
        {
            return;
        }

        if (volleyEmitter == null ||
            !volleyEmitter.isActiveAndEnabled)
        {
            Stop();
            return;
        }

        // Время идёт и между залпами, и между сериями.
        float attackTime = ElapsedSeconds;
        elapsedTicks++;

        if (ticksUntilFire > 0)
        {
            ticksUntilFire--;

            if (ticksUntilFire > 0)
            {
                return;
            }
        }

        float angleOffset = GetAngleOffset(inheritedAngleOffset, firedCount, attackTime);

        volleyEmitter.Fire(angleOffset);
        firedCount++;

        GameDifficulty difficulty = GameRunContext.Difficulty;
        int volleysPerSeries = repeatCount.ResolveMin(difficulty, 1);

        bool seriesFinished =
            firedCount % volleysPerSeries == 0;

        if (seriesFinished)
        {
            if (!repeatForever)
            {
                isRunning = false;
                return;
            }

            ticksUntilFire = seriesDelayTicks.ResolveMin(difficulty, 1);
        }
        else
        {
            ticksUntilFire = intervalTicks.ResolveMin(difficulty, 1);
        }
    }

    private float GetAngleOffset(float inheritedOffset, int volleyIndex, float attackTime)
    {
        return inheritedOffset +
            initialAngleOffsetDegrees +
            angleStepDegrees * volleyIndex +
            rotationSpeedDegreesPerSecond * attackTime;
    }

#if UNITY_EDITOR
    public (float First, float? Second) GetScenePreviewAngleOffsets(
        BulletVolleyEmitter emitter, GameDifficulty difficulty
    )
    {
        if (!enabled || volleyEmitter != emitter)
        {
            return (0f, null);
        }

        // FixedUpdate бере час до зменшення лічильника затримки.
        int firstFireTick = Mathf.Max(1, initialDelayTicks) - 1;
        float firstOffset = GetAngleOffset(0f, 0, firstFireTick * Time.fixedDeltaTime);
        bool seriesEndsAfterFirst = repeatCount.ResolveMin(difficulty, 1) == 1;

        if (seriesEndsAfterFirst && !repeatForever)
        {
            return (firstOffset, null);
        }

        int nextDelay = seriesEndsAfterFirst
            ? seriesDelayTicks.ResolveMin(difficulty, 1)
            : intervalTicks.ResolveMin(difficulty, 1);
        int secondFireTick = firstFireTick + nextDelay;
        float secondOffset = GetAngleOffset(0f, 1, secondFireTick * Time.fixedDeltaTime);
        return (firstOffset, secondOffset);
    }
#endif

    [ContextMenu("Play Test Series")]
    private void PlayTestSeries()
    {
        Play();
    }

    [ContextMenu("Stop Test Series")]
    private void StopTestSeries()
    {
        Stop();
    }
}
