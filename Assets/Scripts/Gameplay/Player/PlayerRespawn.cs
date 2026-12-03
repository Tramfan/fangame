using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerRespawn : MonoBehaviour
{
    [SerializeField] private SpriteRenderer hitboxRenderer;

    [Header("Respawn")]
    [SerializeField, Min(1)] private int hiddenTicks = 18;
    [SerializeField, Min(1)] private int riseTicks = 30;
    [SerializeField] private Vector2 entryPosition = new(0f, -6f);
    [SerializeField] private Vector2 returnPosition = new(0f, -3f);

    private readonly List<Behaviour> suspendedComponents = new();
    private readonly List<SpriteRenderer> hiddenRenderers = new();

    private int elapsedTicks;
    private float playerZ;

    public bool IsInProgress { get; private set; }

    public void Begin(bool canRespawn)
    {
        Suspend(GetComponent<PlayerController>());
        Suspend(GetComponent<PlayerShooter>());
        Suspend(GetComponent<PlayerShield>());

        foreach (PlayerArea area in GetComponentsInChildren<PlayerArea>())
        {
            if (area.AreaType == PlayerAreaType.Graze)
            {
                Suspend(area);
            }
        }

        if (hitboxRenderer != null)
        {
            hitboxRenderer.enabled = false;
        }

        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!sprite.forceRenderingOff)
            {
                sprite.forceRenderingOff = true;
                hiddenRenderers.Add(sprite);
            }
        }

        IsInProgress = canRespawn;

        if (canRespawn)
        {
            elapsedTicks = 0;
            playerZ = transform.position.z;
            SetPosition(entryPosition);
        }
    }

    public void AdvanceTick()
    {
        elapsedTicks++;

        int ticksBeforeEntry = Mathf.Max(1, hiddenTicks);
        if (elapsedTicks < ticksBeforeEntry)
        {
            return;
        }

        if (elapsedTicks == ticksBeforeEntry)
        {
            foreach (SpriteRenderer sprite in hiddenRenderers)
            {
                if (sprite != null)
                {
                    sprite.forceRenderingOff = false;
                }
            }

            hiddenRenderers.Clear();
        }

        int duration = Mathf.Max(1, riseTicks);
        int riseTick = elapsedTicks - ticksBeforeEntry;
        float progress = Mathf.SmoothStep(0f, 1f, riseTick / (float)duration);
        SetPosition(Vector2.Lerp(entryPosition, returnPosition, progress));

        if (riseTick >= duration)
        {
            IsInProgress = false;

            foreach (Behaviour component in suspendedComponents)
            {
                if (component != null)
                {
                    component.enabled = true;
                }
            }

            suspendedComponents.Clear();
        }
    }

    private void Suspend(Behaviour component)
    {
        if (component != null && component.enabled)
        {
            component.enabled = false;
            suspendedComponents.Add(component);
        }
    }

    private void SetPosition(Vector2 position)
    {
        transform.position = new Vector3(position.x, position.y, playerZ);
    }
}