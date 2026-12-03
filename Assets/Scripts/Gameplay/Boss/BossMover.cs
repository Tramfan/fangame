using System;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class BossMover : MonoBehaviour
{
    [SerializeField, Min(0.01f)]
    private float speed = 3f;

    [SerializeField, Min(0.0001f)]
    private float arrivalDistance = 0.01f;

    private Vector3 destination;
    private Vector3 movementStart;
    private int durationTicks;
    private int elapsedTicks;
    private AnimationCurve easeCurve;

    public bool IsMoving { get; private set; }

    public event Action DestinationReached;

    public void MoveTo(Vector2 worldPosition)
    {
        durationTicks = 0;
        destination = new Vector3(
            worldPosition.x,
            worldPosition.y,
            transform.position.z
        );

        if (HasReachedDestination())
        {
            transform.position = destination;
            CompleteMovement();
            return;
        }

        IsMoving = true;
    }

    public void MoveTo(Vector2 worldPosition, int ticks, AnimationCurve curve = null)
    {
        movementStart = transform.position;
        destination = new Vector3(worldPosition.x, worldPosition.y, movementStart.z);
        durationTicks = Mathf.Max(1, ticks);
        elapsedTicks = 0;
        easeCurve = curve;
        IsMoving = true;
    }

    public bool MoveRandomInBounds(
        Rect bounds,
        float minimumDistance,
        int ticks,
        AnimationCurve curve = null
    )
    {
        if (!TargetMovementMath.TryChooseDestination(
            transform.position, bounds, minimumDistance, GameplayRandom.Instance,
            out Vector2 target
        ))
        {
            return false;
        }

        MoveTo(target, ticks, curve);
        return true;
    }

    private void FixedUpdate()
    {
        if (!IsMoving)
        {
            return;
        }

        if (durationTicks > 0)
        {
            elapsedTicks++;

            if (elapsedTicks >= durationTicks)
            {
                transform.position = destination;
                CompleteMovement();
                return;
            }

            float progress = TargetMovementMath.EvaluateProgress(
                elapsedTicks, durationTicks, easeCurve, smoothByDefault: true
            );
            transform.position = Vector3.Lerp(movementStart, destination, progress);
            return;
        }

        transform.position = Vector3.MoveTowards(
            transform.position,
            destination,
            speed * Time.fixedDeltaTime
        );

        if (!HasReachedDestination())
        {
            return;
        }

        transform.position = destination;
        CompleteMovement();
    }

    private bool HasReachedDestination()
    {
        float maximumDistanceSquared = arrivalDistance * arrivalDistance;
        return (transform.position - destination).sqrMagnitude <= maximumDistanceSquared;
    }

    private void CompleteMovement()
    {
        IsMoving = false;
        DestinationReached?.Invoke();
    }
}