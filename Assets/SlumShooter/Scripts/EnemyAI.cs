using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A gang member. Each kind fights differently:
//   Thug (pistol) - steady, mid range        Runner (SMG) - fast, flanks and strafes hard
//   Gunman (rifle) - keeps distance           Bruiser (shotgun) - charges you down
//   Marksman (sniper) - holds a high spot, red laser warns before each shot
//   Enforcer (LMG) - the boss, long bursts
// All of them spot the player with line of sight, call nearby friends, steer around
// obstacles and drop their gun or loot when they go down.
[RequireComponent(typeof(CharacterController))]
public class EnemyAI : MonoBehaviour
{
    public EnemyKind kind = EnemyKind.Thug;
    public Gun gun;
    public Zone zone;
    public string title = "Gang member";
    public float sightRange = 30f;
    public float attackRange = 15f;
    public float moveSpeed = 2.8f;
    public float turnSpeed = 6f;
    public float reactionTime = 0.9f;
    public int burstSize = 3;
    public float burstPause = 1.4f;
    public float alertRadius = 22f;
    public float strafeAmount = 0.5f;
    public bool holdPosition;
    [Range(0f, 1f)] public float dropChance = 0.55f;

    static readonly List<EnemyAI> all = new List<EnemyAI>();
    public static IReadOnlyList<EnemyAI> All => all;

    Transform player;
    Health playerHealth, health;
    PlayerController playerController;
    CharacterController controller;
    CharacterRig rig;
    Vector3 home, patrolTarget, lastKnownPlayerPos;
    float verticalVelocity, seenSince = -1f, nextBurst, nextPatrol, nextStrafeFlip, strafeDir = 1f;
    int burstLeft;

    public bool Alerted { get; private set; }
    public bool IsDead => health != null && health.IsDead;

    public static WeaponType WeaponFor(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Runner: return WeaponType.SMG;
            case EnemyKind.Gunman: return WeaponType.Rifle;
            case EnemyKind.Bruiser: return WeaponType.Shotgun;
            case EnemyKind.Marksman: return WeaponType.Sniper;
            case EnemyKind.Enforcer: return WeaponType.LMG;
            default: return WeaponType.Pistol;
        }
    }

    public static float HealthFor(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Runner: return 80f;
            case EnemyKind.Gunman: return 110f;
            case EnemyKind.Bruiser: return 170f;
            case EnemyKind.Marksman: return 70f;
            case EnemyKind.Enforcer: return 520f;
            default: return 85f;
        }
    }

    public static string TitleFor(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Runner: return "Runner";
            case EnemyKind.Gunman: return "Gunman";
            case EnemyKind.Bruiser: return "Bruiser";
            case EnemyKind.Marksman: return "Shadow";
            case EnemyKind.Enforcer: return "The Don";
            default: return "Thug";
        }
    }

    // Sets behaviour numbers for the kind. Called by the level builder.
    public void ApplyKind(EnemyKind k)
    {
        kind = k;
        title = TitleFor(k);
        switch (k)
        {
            case EnemyKind.Thug: attackRange = 14f; moveSpeed = 3f; burstSize = 2; burstPause = 1.1f; break;
            case EnemyKind.Runner: attackRange = 10f; moveSpeed = 4.2f; burstSize = 6; burstPause = 1.1f; strafeAmount = 1f; reactionTime = 0.7f; break;
            case EnemyKind.Gunman: attackRange = 22f; sightRange = 36f; moveSpeed = 2.6f; burstSize = 3; burstPause = 1.3f; break;
            case EnemyKind.Bruiser: attackRange = 6f; moveSpeed = 3.5f; burstSize = 1; burstPause = 1.2f; strafeAmount = 0.2f; reactionTime = 0.6f; break;
            case EnemyKind.Marksman: sightRange = 65f; attackRange = 60f; moveSpeed = 1.8f; burstSize = 1; burstPause = 2.6f; reactionTime = 1.7f; holdPosition = true; strafeAmount = 0f; break;
            case EnemyKind.Enforcer: sightRange = 45f; attackRange = 22f; moveSpeed = 2.2f; burstSize = 8; burstPause = 1.6f; dropChance = 1f; break;
        }
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Start()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        rig = GetComponent<CharacterRig>();
        home = transform.position;
        burstLeft = burstSize;
        if (zone != null) zone.Register(this);

        if (gun == null)
        {
            Transform holder = rig != null && rig.weaponHolder != null ? rig.weaponHolder : transform;
            gun = Weapons.Create(WeaponFor(kind), holder, transform, true);
            gun.laserSight = kind == EnemyKind.Marksman;
        }
        if (rig != null)
        {
            rig.hold = Weapons.Get(gun.type).hold;
            rig.activeGun = gun;
        }

        playerController = FindAnyObjectByType<PlayerController>();
        if (playerController != null)
        {
            player = playerController.transform;
            playerHealth = playerController.GetComponent<Health>();
            lastKnownPlayerPos = player.position;
        }

        health.OnDied += Die;
        health.OnDamaged += (amount, attacker) =>
        {
            if (attacker != null) lastKnownPlayerPos = attacker.position;
            Alert(true);
        };
    }

    void Alert(bool spreadToFriends)
    {
        if (Alerted) return;
        Alerted = true;
        if (!spreadToFriends) return;
        foreach (var other in all)
        {
            if (other == this || other.IsDead) continue;
            if ((other.transform.position - transform.position).sqrMagnitude < alertRadius * alertRadius)
            {
                other.lastKnownPlayerPos = lastKnownPlayerPos;
                other.Alert(false);
            }
        }
    }

    void Update()
    {
        if (IsDead || player == null || !GameFlow.IsPlaying || Tutorial.Calm) { if (gun != null) gun.laserTarget = null; return; }

        float h = rig != null ? rig.look.height : 1f;
        Vector3 eye = transform.position + Vector3.up * 1.6f * h;
        Vector3 playerChest = player.position + Vector3.up * (playerController.InVehicle ? 1.0f : 1.25f);
        Vector3 toPlayer = playerChest - eye;
        float dist = toPlayer.magnitude;
        // Far away and not yet alerted: stay idle (saves a lot of CPU with 35 gang members).
        if (!Alerted && dist > 75f) { if (gun != null) gun.laserTarget = null; return; }

        bool canSee = false;
        if (!playerHealth.IsDead && dist < sightRange &&
            !SmokeCloud.Blocks(eye, playerChest) &&
            PhysicsUtil.Raycast(eye, toPlayer, dist + 0.5f, transform, out var hit))
        {
            canSee = hit.collider.transform.IsChildOf(player) ||
                     (playerController.InVehicle && hit.collider.transform.IsChildOf(playerController.CurrentVehicle.transform));
        }

        if (canSee) { lastKnownPlayerPos = player.position; Alert(true); }
        if (gun != null) gun.laserTarget = null;

        Vector3 move = Vector3.zero;
        if (Alerted && !playerHealth.IsDead)
        {
            if (canSee)
            {
                Face(toPlayer);
                if (rig != null) rig.aimPitch = -Mathf.Asin(Mathf.Clamp(toPlayer.y / Mathf.Max(dist, 0.01f), -1f, 1f)) * Mathf.Rad2Deg;
                if (seenSince < 0) seenSince = Time.time;

                bool farFromHome = holdPosition && (transform.position - home).sqrMagnitude > 36f;
                if (dist > attackRange && !holdPosition) move = Flat(toPlayer).normalized;
                else if (farFromHome) move = Flat(home - transform.position).normalized;
                else
                {
                    if (Time.time > nextStrafeFlip)
                    {
                        strafeDir = Random.value < 0.5f ? -1f : 1f;
                        nextStrafeFlip = Time.time + Random.Range(1.2f, 2.8f);
                    }
                    move = transform.right * strafeDir * strafeAmount;
                    if (kind == EnemyKind.Bruiser && dist > 3f) move += Flat(toPlayer).normalized * 0.8f;
                }

                bool ready = Time.time - seenSince > reactionTime && Time.time >= nextBurst;
                if (gun != null && gun.laserSight && !ready) gun.laserTarget = playerChest;
                if (gun != null && ready && gun.FireAt(playerChest))
                {
                    if (--burstLeft <= 0)
                    {
                        burstLeft = burstSize;
                        nextBurst = Time.time + burstPause * Random.Range(0.8f, 1.25f);
                    }
                }
            }
            else
            {
                seenSince = -1f;
                Vector3 target = holdPosition ? home : lastKnownPlayerPos;
                Vector3 toLast = Flat(target - transform.position);
                if (toLast.magnitude > 1.2f) { move = toLast.normalized; Face(toLast); }
            }
        }
        else
        {
            if (Time.time > nextPatrol)
            {
                float r = holdPosition ? 2f : 5f;
                patrolTarget = home + new Vector3(Random.Range(-r, r), 0f, Random.Range(-r, r));
                nextPatrol = Time.time + Random.Range(3f, 6f);
            }
            Vector3 toPatrol = Flat(patrolTarget - transform.position);
            if (toPatrol.magnitude > 0.5f) { move = toPatrol.normalized * 0.45f; Face(toPatrol); }
        }

        move = Steering.Avoid(transform, move);
        if (controller.isGrounded && verticalVelocity < 0) verticalVelocity = -2f;
        verticalVelocity += -20f * Time.deltaTime;
        controller.Move((move * moveSpeed + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
    }

    void Die()
    {
        GameFlow.Kills++;
        controller.enabled = false;
        if (gun != null) { gun.laserTarget = null; gun.enabled = false; }
        Vector3 dropAt = transform.position + transform.forward * 0.9f + Vector3.up * 0.4f;
        if (gun != null && Random.value < dropChance)
        {
            Pickup.SpawnWeapon(gun.type, dropAt);
            gun.gameObject.SetActive(false);
        }
        else if (Random.value < 0.4f)
            Pickup.Spawn(Random.value < 0.6f ? Pickup.Kind.Ammo : Pickup.Kind.Health, dropAt);
        if (rig == null || !rig.PlayDeath()) StartCoroutine(FallOver());
    }

    IEnumerator FallOver()
    {
        Quaternion start = transform.rotation;
        Quaternion end = start * Quaternion.Euler(-85f, 0f, Random.Range(-15f, 15f));
        Vector3 p0 = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime * 2.2f)
        {
            float e = t * t;
            transform.rotation = Quaternion.Slerp(start, end, e);
            transform.position = p0 + transform.up * 0f + Vector3.down * 0.05f * e;
            yield return null;
        }
        transform.rotation = end;
    }
}
