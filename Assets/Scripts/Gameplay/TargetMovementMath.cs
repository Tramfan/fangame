using UnityEngine;

public static class TargetMovementMath
{
    public static float EvaluateProgress(
        int elapsedTicks,
        int durationTicks,
        AnimationCurve easeCurve,
        bool smoothByDefault
    )
    {
        if (elapsedTicks >= durationTicks)
        {
            return 1f;
        }

        float progress = Mathf.Clamp01(elapsedTicks / (float)durationTicks);

        if (easeCurve != null && easeCurve.length > 0)
        {
            return Mathf.Clamp01(easeCurve.Evaluate(progress));
        }

        return smoothByDefault
            ? progress * progress * (3f - 2f * progress)
            : progress;
    }

    public static bool TryChooseDestination(
        Vector2 start,
        Rect bounds,
        float minimumDistance,
        GameplayRandom random,
        out Vector2 destination
    )
    {
        destination = start;

        if (random == null)
        {
            return false;
        }

        float minX = Mathf.Min(bounds.xMin, bounds.xMax);
        float maxX = Mathf.Max(bounds.xMin, bounds.xMax);
        float minY = Mathf.Min(bounds.yMin, bounds.yMax);
        float maxY = Mathf.Max(bounds.yMin, bounds.yMax);
        float distance = Mathf.Max(0f, minimumDistance);
        float distanceSquared = distance * distance;

        // Найдальший кут показує, чи досяжна мінімальна відстань.
        Vector2 farthestCorner = new(
            Mathf.Abs(minX - start.x) > Mathf.Abs(maxX - start.x) ? minX : maxX,
            Mathf.Abs(minY - start.y) > Mathf.Abs(maxY - start.y) ? minY : maxY
        );

        if ((farthestCorner - start).sqrMagnitude < distanceSquared)
        {
            return false;
        }

        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 candidate = new(
                random.Range(minX, maxX),
                random.Range(minY, maxY)
            );

            if ((candidate - start).sqrMagnitude >= distanceSquared)
            {
                destination = candidate;
                return true;
            }
        }

        // Якщо придатна область мала, беремо гарантовано допустимий кут.
        destination = farthestCorner;
        return true;
    }
}