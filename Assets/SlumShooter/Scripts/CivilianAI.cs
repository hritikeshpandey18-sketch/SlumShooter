using UnityEngine;

// Residents going about their day. They wander, and run away from gunfire.
[RequireComponent(typeof(CharacterController))]
public class CivilianAI : MonoBehaviour
{
    public float walkSpeed = 1.3f;
    public float runSpeed = 4.8f;
    public float wanderRadius = 14f;
    public float hearingRange = 40f;

    CharacterController controller;
    Vector3 home, target, fleeFrom;
    float fleeUntil, nextTarget, verticalVelocity, pauseUntil;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        home = transform.position;
        PickTarget();
    }

    void OnEnable() => Gun.AnyShotFired += OnShot;
    void OnDisable() => Gun.AnyShotFired -= OnShot;

    void OnShot(Vector3 from)
    {
        if ((from - transform.position).sqrMagnitude > hearingRange * hearingRange) return;
        fleeFrom = from;
        fleeUntil = Time.time + Random.Range(7f, 11f);
    }

    void PickTarget()
    {
        Vector2 r = Random.insideUnitCircle * wanderRadius;
        target = home + new Vector3(r.x, 0f, r.y);
        nextTarget = Time.time + Random.Range(6f, 14f);
    }

    static Transform camT;
    float skippedTime;

    void Update()
    {
        // Far from the camera: think 4x less often (nobody can tell in the haze).
        if (camT == null && Camera.main != null) camT = Camera.main.transform;
        float dt = Time.deltaTime;
        if (camT != null && (camT.position - transform.position).sqrMagnitude > 45f * 45f && Time.time >= fleeUntil)
        {
            skippedTime += dt;
            if (((Time.frameCount + GetHashCode()) & 3) != 0) return;
            dt = skippedTime;
        }
        skippedTime = 0f;

        Vector3 move = Vector3.zero;
        float speed = walkSpeed;

        if (Time.time < fleeUntil)
        {
            Vector3 away = transform.position - fleeFrom;
            away.y = 0f;
            move = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            speed = runSpeed;
        }
        else if (Time.time > pauseUntil)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.8f || Time.time > nextTarget)
            {
                PickTarget();
                pauseUntil = Time.time + Random.Range(1f, 5f); // stop for a chat or a look around
            }
            else move = to.normalized;
        }

        bool grounded = controller.isGrounded;
        if (move.sqrMagnitude < 0.01f && grounded) return; // standing still: nothing to do
        if (move.sqrMagnitude > 0.01f)
        {
            move = Steering.Avoid(transform, move, speed > 2f ? 1.8f : 1.2f);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 8f * dt);
        }

        if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += -20f * dt;
        controller.Move((move * speed + Vector3.up * verticalVelocity) * dt);
    }
}
