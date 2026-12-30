using UnityEngine;

// Cheap obstacle avoidance for enemies and civilians: if the way ahead is blocked,
// try turning left or right a little, then more, until a free direction is found.
public static class Steering
{
    static readonly float[] Angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f };

    public static Vector3 Avoid(Transform self, Vector3 desired, float probe = 1.4f)
    {
        float magnitude = desired.magnitude;
        if (magnitude < 0.001f) return Vector3.zero;
        Vector3 dir = desired / magnitude;
        Vector3 origin = self.position + Vector3.up * 0.9f;

        foreach (float a in Angles)
        {
            Vector3 d = Quaternion.Euler(0f, a, 0f) * dir;
            if (!PhysicsUtil.SphereCast(origin, 0.3f, d, probe, self, out _))
                return d * magnitude;
        }
        return Vector3.zero;
    }
}
