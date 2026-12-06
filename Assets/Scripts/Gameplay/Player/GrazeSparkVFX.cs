using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public sealed class GrazeSparkVFX : MonoBehaviour
{
    private static GrazeSparkVFX instance;

    [SerializeField]
    [Tooltip("Вкл = искры появляются из центра игрока. Выкл = в точке касания пули.")]
    private bool emitFromPlayerCenter = true;

    [SerializeField, Min(1)]
    private int sparksPerBullet = 3;

    [SerializeField, Range(0f, 180f)]
    [Tooltip("180 = разлёт во все стороны на 360°. Меньше 180 = конус от игрока.")]
    private float halfSpreadDegrees = 180f;

    [SerializeField, Min(0.1f)]
    private float minSpeed = 1.4f;

    [SerializeField, Min(0.1f)]
    private float maxSpeed = 3.2f;

    private ParticleSystem particles;
    private ParticleSystem.EmitParams emitParams;

    private void Awake()
    {
        particles = GetComponent<ParticleSystem>();
        emitParams = new ParticleSystem.EmitParams
        {
            applyShapeToPosition = false
        };
    }

    private void OnEnable()
    {
        instance = this;
    }

    private void OnDisable()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public static void EmitAt(Vector2 bulletWorldPosition)
    {
        if (instance == null || instance.particles == null)
        {
            return;
        }

        Vector2 playerCenter = instance.transform.position;
        Vector2 spawnOrigin = instance.emitFromPlayerCenter
            ? playerCenter
            : bulletWorldPosition;

        float baseAngleRad;

        if (instance.halfSpreadDegrees >= 179.9f)
        {
            baseAngleRad = 0f;
        }
        else
        {
            Vector2 outward = bulletWorldPosition - playerCenter;
            baseAngleRad = outward.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(outward.y, outward.x)
                : Mathf.PI * 0.5f;
        }

        float spreadRad = instance.halfSpreadDegrees * Mathf.Deg2Rad;
        float speedMin = Mathf.Min(instance.minSpeed, instance.maxSpeed);
        float speedMax = Mathf.Max(instance.minSpeed, instance.maxSpeed);

        for (int i = 0; i < instance.sparksPerBullet; i++)
        {
            float angle = baseAngleRad + Random.Range(-spreadRad, spreadRad);
            Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
            float speed = Random.Range(speedMin, speedMax);

            instance.emitParams.position = spawnOrigin;
            instance.emitParams.velocity = dir * speed;
            instance.emitParams.rotation = Random.Range(0f, 360f);

            instance.particles.Emit(instance.emitParams, 1);
        }
    }
}