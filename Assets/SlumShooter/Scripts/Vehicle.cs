using UnityEngine;

// A drivable auto-rickshaw. Walk up to it and press E (or USE on a phone) to get in or out.
[RequireComponent(typeof(Rigidbody))]
public class Vehicle : MonoBehaviour
{
    public string displayName = "auto-rickshaw";
    public float maxSpeed = 13f;
    public float acceleration = 7f;
    public float braking = 16f;
    public float steering = 75f;
    public float runOverDamage = 9f; // per m/s of speed

    Rigidbody body;
    float speed;
    PlayerController driver;
    public bool Occupied => driver != null;
    public float SpeedKmh => Mathf.Abs(speed) * 3.6f;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.mass = 350f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.isKinematic = true;
    }

    public void Enter(PlayerController player)
    {
        driver = player;
        body.isKinematic = false;
        speed = 0f;
    }

    public void Exit()
    {
        driver = null;
    }

    // A free spot next to the vehicle to step out to.
    public Vector3 ExitPoint()
    {
        Vector3[] sides = { -transform.right * 1.6f, transform.right * 1.6f, -transform.forward * 2.4f, transform.forward * 2.4f };
        foreach (var s in sides)
        {
            Vector3 p = transform.position + s + Vector3.up * 0.1f;
            if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                return p;
        }
        return transform.position + Vector3.up * 2.5f;
    }

    void FixedUpdate()
    {
        if (!Occupied)
        {
            if (!body.isKinematic)
            {
                speed = Mathf.MoveTowards(speed, 0f, braking * Time.fixedDeltaTime);
                Vector3 v = transform.forward * speed;
                v.y = body.linearVelocity.y;
                body.linearVelocity = v;
                if (Mathf.Abs(speed) < 0.05f && body.linearVelocity.sqrMagnitude < 0.05f) body.isKinematic = true;
            }
            return;
        }

        Vector2 input = GameFlow.IsPlaying ? GameInput.Move : Vector2.zero;
        float target = input.y * maxSpeed * (input.y < 0f ? 0.4f : 1f);
        bool speedingUp = Mathf.Abs(target) > Mathf.Abs(speed) && Mathf.Sign(target) == Mathf.Sign(speed == 0 ? target : speed);
        speed = Mathf.MoveTowards(speed, target, (speedingUp ? acceleration : braking) * Time.fixedDeltaTime);

        float grip = Mathf.Clamp01(Mathf.Abs(speed) / 3f) * Mathf.Sign(speed);
        float turn = input.x * steering * grip * Time.fixedDeltaTime;
        body.MoveRotation(body.rotation * Quaternion.Euler(0f, turn, 0f));

        Vector3 velocity = transform.forward * speed;
        velocity.y = body.linearVelocity.y;
        body.linearVelocity = velocity;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!Occupied) return;
        float impact = Mathf.Abs(speed);
        var health = collision.collider.GetComponentInParent<Health>();
        if (health != null && health.transform != driver.transform && impact > 5f)
            health.TakeDamage(impact * runOverDamage, driver.transform);
        else if (impact > 2f)
            speed *= 0.35f; // crashed into a wall or a shack
    }
}
