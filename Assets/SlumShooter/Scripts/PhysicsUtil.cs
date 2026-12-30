using UnityEngine;

// Raycasts that skip the shooter's own colliders, so you never shoot yourself.
public static class PhysicsUtil
{
    static readonly RaycastHit[] buffer = new RaycastHit[64];

    public static bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, Transform ignoreRoot, out RaycastHit best)
    {
        int n = Physics.RaycastNonAlloc(origin, direction.normalized, buffer, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        return Closest(n, ignoreRoot, out best);
    }

    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float maxDistance, Transform ignoreRoot, out RaycastHit best)
    {
        int n = Physics.SphereCastNonAlloc(origin, radius, direction.normalized, buffer, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        return Closest(n, ignoreRoot, out best);
    }

    static bool Closest(int count, Transform ignoreRoot, out RaycastHit best)
    {
        best = default;
        bool found = false;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var h = buffer[i];
            if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot)) continue;
            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }
        return found;
    }
}
