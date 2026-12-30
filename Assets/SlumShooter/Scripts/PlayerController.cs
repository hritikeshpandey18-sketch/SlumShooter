using UnityEngine;

// Third-person movement (walk, sprint, jump, face where you aim), getting in and out
// of auto-rickshaws, and slow health regeneration when you stay out of fire.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public Transform cameraTransform;
    public float walkSpeed = 3.6f;
    public float sprintSpeed = 6.5f;
    public float aimSpeed = 3.0f;
    public float jumpHeight = 1.1f;
    public float gravity = -20f;
    public float turnSpeed = 12f;

    [Header("Health regeneration")]
    public float regenDelay = 6f;
    public float regenPerSecond = 6f;

    CharacterController controller;
    Health health;
    CharacterRig rig;
    ThirdPersonCamera cam;
    Vehicle[] vehicles;
    float verticalVelocity, lastDamageTime = -100f;

    public Vehicle CurrentVehicle { get; private set; }
    public bool InVehicle => CurrentVehicle != null;
    public Vehicle NearbyVehicle { get; private set; }
    public float LastDamageTime => lastDamageTime;

    public const int CivilianLayer = 10, PlayerLayer = 11;
    public static int StuckEvents, Vaults; // counted for the self-test

    // Getting over and around things.
    float blockedTime;
    bool vaulting;
    Vector3 lastPos;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        rig = GetComponent<CharacterRig>();
        if (rig != null) rig.IsPlayer = true;
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (cameraTransform != null) cam = cameraTransform.GetComponent<ThirdPersonCamera>();
        health.OnDamaged += (amount, attacker) => lastDamageTime = Time.time;

        gameObject.layer = PlayerLayer;
        controller.excludeLayers = 1 << CivilianLayer; // pass through civilians
        controller.stepOffset = 0.5f;
        controller.slopeLimit = 55f;
        controller.radius = Mathf.Min(controller.radius, 0.32f);
        controller.minMoveDistance = 0f;
    }

    void Start() => vehicles = FindObjectsByType<Vehicle>();

    void Update()
    {
        if (health.IsDead || !GameFlow.IsPlaying) return;

        if (Time.time - lastDamageTime > regenDelay) health.Heal(regenPerSecond * Time.deltaTime);

        if (InVehicle)
        {
            transform.position = CurrentVehicle.transform.position;
            if (GameInput.InteractPressed) ExitVehicle();
            return;
        }

        if (vaulting) return;

        NearbyVehicle = FindNearbyVehicle();
        if (NearbyVehicle != null && GameInput.InteractPressed) { EnterVehicle(NearbyVehicle); return; }

        Vector2 input = GameInput.Move;
        Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
        Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
        forward.y = 0; right.y = 0;
        forward.Normalize(); right.Normalize();

        Vector3 move = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
        bool aiming = GameInput.AimHeld || GameInput.FireHeld;
        float speed = GameInput.AimHeld ? aimSpeed : GameInput.FireHeld ? walkSpeed : (GameInput.SprintHeld ? sprintSpeed : walkSpeed);

        Vector3 faceDir = aiming ? forward : move;
        if (faceDir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir), turnSpeed * Time.deltaTime);

        if (controller.isGrounded && verticalVelocity < 0) verticalVelocity = -2f;
        if (controller.isGrounded && GameInput.JumpPressed) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 before = transform.position;
        controller.Move((move * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
        HandleBlocked(move, speed, before);
    }

    // When the player pushes into something and barely moves: vault over it if it's low,
    // otherwise slide around it, and as a last resort pop free.
    void HandleBlocked(Vector3 move, float speed, Vector3 before)
    {
        if (move.sqrMagnitude < 0.04f || Time.deltaTime <= 0f) { blockedTime = 0f; return; }
        Vector3 moved = transform.position - before; moved.y = 0f;
        float wanted = speed * move.magnitude * Time.deltaTime;
        if (moved.magnitude > wanted * 0.35f) { blockedTime = 0f; return; }
        blockedTime += Time.deltaTime;

        Vector3 dir = move.normalized;
        if (blockedTime > 0.12f && TryVault(dir)) { blockedTime = 0f; return; }

        if (blockedTime > 0.35f)
        {
            // Try sliding diagonally left or right around the corner.
            foreach (float angle in new[] { 45f, -45f, 80f, -80f })
            {
                Vector3 side = Quaternion.Euler(0f, angle, 0f) * dir;
                if (!CapsuleBlocked(transform.position, side, 0.6f))
                {
                    controller.Move(side * speed * Time.deltaTime);
                    return;
                }
            }
        }

        if (blockedTime > 1.2f)
        {
            // Truly wedged: lift up a little and step back toward open space.
            StuckEvents++;
            blockedTime = 0f;
            controller.enabled = false;
            Vector3 p = transform.position + Vector3.up * 0.6f - dir * 0.4f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 test = transform.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 1.2f + Vector3.up * 0.6f;
                if (!Physics.CheckCapsule(test + Vector3.up * 0.4f, test + Vector3.up * 1.4f, 0.3f, ~(1 << CivilianLayer | 1 << PlayerLayer), QueryTriggerInteraction.Ignore))
                { p = test; break; }
            }
            transform.position = p;
            controller.enabled = true;
        }
    }

    int WorldMask => ~(1 << CivilianLayer | 1 << PlayerLayer);

    bool CapsuleBlocked(Vector3 from, Vector3 dir, float dist)
    {
        float r = controller.radius * 0.9f;
        Vector3 a = from + Vector3.up * (controller.stepOffset + r + 0.05f);
        Vector3 b = from + Vector3.up * (controller.height - r);
        return Physics.CapsuleCast(a, b, r, dir, dist, WorldMask, QueryTriggerInteraction.Ignore);
    }

    bool TryVault(Vector3 dir)
    {
        if (!controller.isGrounded) return false;
        Vector3 feet = transform.position;
        // Something in front at knee-to-waist height...
        if (!Physics.Raycast(feet + Vector3.up * 0.6f, dir, out var front, 0.9f, WorldMask, QueryTriggerInteraction.Ignore)) return false;
        // ...whose top is reachable (under 1.35 m), with room to stand on or beyond it.
        Vector3 over = feet + dir * (front.distance + 0.45f);
        if (!Physics.Raycast(over + Vector3.up * 1.5f, Vector3.down, out var top, 1.5f, WorldMask, QueryTriggerInteraction.Ignore)) return false;
        float h = top.point.y - feet.y;
        if (h < 0.3f || h > 1.35f) return false;
        Vector3 land = top.point;
        // If the top is thin (a wall), land on the far side instead.
        Vector3 beyond = feet + dir * (front.distance + 1.1f);
        if (Physics.Raycast(beyond + Vector3.up * 1.5f, Vector3.down, out var far, 3f, WorldMask, QueryTriggerInteraction.Ignore) && far.point.y < top.point.y - 0.4f)
            land = far.point;
        if (Physics.CheckCapsule(land + Vector3.up * (0.35f + 0.05f), land + Vector3.up * (controller.height - 0.3f), 0.3f, WorldMask, QueryTriggerInteraction.Ignore))
            return false;
        StartCoroutine(Vault(top.point.y + 0.15f, land));
        return true;
    }

    System.Collections.IEnumerator Vault(float peakY, Vector3 land)
    {
        vaulting = true;
        Vaults++;
        controller.enabled = false;
        Vector3 start = transform.position;
        float t = 0f, duration = 0.38f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float k = Mathf.Clamp01(t);
            Vector3 p = Vector3.Lerp(start, land, Mathf.SmoothStep(0f, 1f, k));
            p.y = Mathf.Lerp(start.y, land.y, k) + Mathf.Sin(k * Mathf.PI) * Mathf.Max(0.2f, peakY - Mathf.Max(start.y, land.y));
            transform.position = p;
            yield return null;
        }
        transform.position = land + Vector3.up * 0.02f;
        controller.enabled = true;
        verticalVelocity = -2f;
        vaulting = false;
    }

    Vehicle FindNearbyVehicle()
    {
        if (vehicles == null) return null;
        Vehicle best = null;
        float bestDist = 3.2f * 3.2f;
        foreach (var v in vehicles)
        {
            if (v == null) continue;
            float d = (v.transform.position - transform.position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = v; }
        }
        return best;
    }

    void EnterVehicle(Vehicle v)
    {
        CurrentVehicle = v;
        NearbyVehicle = null;
        controller.enabled = false;
        if (rig != null) rig.SetVisible(false);
        v.Enter(this);
        if (cam != null) cam.FollowVehicle(v.transform);
    }

    void ExitVehicle()
    {
        var v = CurrentVehicle;
        CurrentVehicle = null;
        v.Exit();
        transform.position = v.ExitPoint();
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up));
        controller.enabled = true;
        if (rig != null) rig.SetVisible(true);
        if (cam != null) cam.FollowPlayer(transform);
    }
}
