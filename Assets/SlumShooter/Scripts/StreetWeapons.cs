using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The street arsenal from the concept board, next to the guns:
//   F  swing the cricket bat (or the iron rod once you find one): silent, strong up close
//   G  throw a Molotov: bursts into a pool of fire that burns anyone standing in it
//   T  throw a smoke grenade: a thick cloud the gang cannot see or shoot through
// Ammo boxes top up Molotovs and smoke grenades.
public class PlayerStreetWeapons : MonoBehaviour
{
    public static PlayerStreetWeapons Instance { get; private set; }

    public int molotovs = 2, smokes = 2;
    public const int MaxThrowables = 4;
    public bool hasRod;

    PlayerController controller;
    CharacterRig rig;
    Camera cam;
    float nextMelee, nextThrow;
    GameObject meleeModel;
    bool swinging;

    public string MeleeName => hasRod ? "IRON ROD" : "CRICKET BAT";

    void Awake() => Instance = this;

    void Start()
    {
        controller = GetComponent<PlayerController>();
        rig = GetComponent<CharacterRig>();
        cam = Camera.main;
    }

    void Update()
    {
        if (!GameFlow.IsPlaying || (controller != null && controller.InVehicle)) return;
        if (GameInput.MeleePressed && Time.time >= nextMelee && !swinging) StartCoroutine(Swing());
        if (Time.time >= nextThrow)
        {
            if (GameInput.MolotovPressed)
            {
                if (molotovs > 0) { molotovs--; Throw(false); }
                else GameHUD.Notify("No Molotovs left");
            }
            else if (GameInput.SmokePressed)
            {
                if (smokes > 0) { smokes--; Throw(true); }
                else GameHUD.Notify("No smoke grenades left");
            }
        }
    }

    public void TopUp()
    {
        molotovs = Mathf.Min(MaxThrowables, molotovs + 1);
        smokes = Mathf.Min(MaxThrowables, smokes + 1);
    }

    public void GiveRod()
    {
        if (!hasRod) GameHUD.Notify("Picked up the IRON ROD  [F]");
        hasRod = true;
        if (meleeModel != null) { Destroy(meleeModel); meleeModel = null; }
    }

    // ---------------- melee ----------------

    IEnumerator Swing()
    {
        swinging = true;
        nextMelee = Time.time + (hasRod ? 0.75f : 0.6f);
        if (meleeModel == null) meleeModel = BuildMeleeModel(hasRod);
        meleeModel.SetActive(true);
        if (rig != null && rig.weaponHolder != null) rig.weaponHolder.gameObject.SetActive(false);
        StreetFX.Play(StreetFX.Whoosh, transform.position + Vector3.up * 1.3f, 0.6f);

        bool hitDone = false;
        const float duration = 0.38f;
        float scale = rig != null ? rig.scale : 1f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float e = Mathf.SmoothStep(0f, 1f, k);
            // A flat swing from the right shoulder across the front to the left.
            float yaw = Mathf.Lerp(75f, -95f, e);
            meleeModel.transform.position = transform.position + transform.rotation * (new Vector3(0.18f, 1.25f, 0.1f) * scale);
            meleeModel.transform.rotation = transform.rotation * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(Mathf.Lerp(-20f, 10f, e), 0f, -78f);
            if (!hitDone && k > 0.35f) { hitDone = true; MeleeHit(); }
            yield return null;
        }
        meleeModel.SetActive(false);
        if (rig != null && rig.weaponHolder != null) rig.weaponHolder.gameObject.SetActive(true);
        swinging = false;
    }

    void MeleeHit()
    {
        float damage = hasRod ? 85f : 60f;
        Vector3 c = transform.position + Vector3.up * 1.15f + transform.forward * 1.05f;
        var done = new HashSet<Health>();
        foreach (var col in Physics.OverlapSphere(c, 1.0f, ~0, QueryTriggerInteraction.Ignore))
        {
            var h = col.GetComponentInParent<Health>();
            if (h == null || h.transform == transform || h.IsDead || !done.Add(h)) continue;
            h.TakeDamage(damage, transform);
            Vector3 p = col.ClosestPoint(c);
            ImpactFX.Blood(p, (p - c).normalized);
            StreetFX.Play(StreetFX.Thud, p, 0.9f);
            var shooter = GetComponent<PlayerShooter>();
            if (shooter != null) shooter.ShowHitMarker();
        }
    }

    static GameObject BuildMeleeModel(bool rod)
    {
        var go = new GameObject(rod ? "IronRod" : "CricketBat");
        var b = new MeshBuilder();
        Material[] mats;
        if (rod)
        {
            b.Cylinder(Vector3.zero, 0.016f, 0.95f, 8);
            b.SetSubmesh(1);
            b.Cylinder(Vector3.zero, 0.02f, 0.18f, 8);
            mats = new[] { Mats.Get(null, new Color(0.35f, 0.3f, 0.27f), 1f, 0.45f, 0.8f), Mats.Get(null, new Color(0.12f, 0.12f, 0.12f), 1f, 0.2f) };
        }
        else
        {
            // Willow blade with a ridge on the back, cane handle wrapped in black grip.
            b.Box(new Vector3(0, 0.55f, 0), new Vector3(0.108f, 0.56f, 0.03f), 2f);
            b.Box(new Vector3(0, 0.5f, 0.022f), new Vector3(0.05f, 0.4f, 0.02f));
            b.Box(new Vector3(0, 0.84f, 0), new Vector3(0.09f, 0.04f, 0.026f));
            b.SetSubmesh(1);
            b.Cylinder(new Vector3(0, -0.02f, 0), 0.017f, 0.3f, 10);
            mats = new[] { Mats.Get(null, new Color(0.86f, 0.74f, 0.52f), 1f, 0.35f), Mats.Get(null, new Color(0.06f, 0.06f, 0.06f), 1f, 0.15f) };
        }
        go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(go.name, false);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        go.SetActive(false);
        return go;
    }

    // ---------------- throwing ----------------

    void Throw(bool smoke)
    {
        nextThrow = Time.time + 0.6f;
        if (cam == null) cam = Camera.main;
        Vector3 origin = transform.position + Vector3.up * 1.6f + transform.forward * 0.6f;
        Vector3 target = origin + transform.forward * 15f;
        if (cam != null)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            target = PhysicsUtil.Raycast(ray.origin, ray.direction, 40f, transform, out var hit) ? hit.point : ray.origin + ray.direction * 25f;
        }
        Vector3 to = target - origin;
        float dist = new Vector2(to.x, to.z).magnitude;
        Vector3 vel = to.normalized * Mathf.Clamp(dist * 0.9f, 8f, 20f) + Vector3.up * Mathf.Lerp(2.5f, 6f, Mathf.InverseLerp(5f, 30f, dist));
        Throwable.Spawn(smoke, origin, vel, GetComponent<Collider>(), transform);
        StreetFX.Play(StreetFX.Whoosh, origin, 0.5f);
        GameHUD.Notify(smoke ? "Smoke out!" : "Molotov!");
    }
}

// A thrown bottle or canister.
public class Throwable : MonoBehaviour
{
    bool smoke, done;
    Transform thrower;
    float fuseAt;

    public static void Spawn(bool smoke, Vector3 pos, Vector3 velocity, Collider ignore, Transform thrower)
    {
        var go = new GameObject(smoke ? "SmokeGrenade" : "Molotov");
        go.transform.position = pos;
        var b = new MeshBuilder();
        Material[] mats;
        if (smoke)
        {
            b.Cylinder(new Vector3(0, -0.07f, 0), 0.032f, 0.14f, 10);
            b.SetSubmesh(1);
            b.Cylinder(new Vector3(0, 0.07f, 0), 0.02f, 0.025f, 8);
            mats = new[] { Mats.Get(null, new Color(0.3f, 0.34f, 0.26f), 1f, 0.4f, 0.5f), Mats.Get(null, new Color(0.7f, 0.7f, 0.68f), 1f, 0.6f, 1f) };
        }
        else
        {
            b.Cylinder(new Vector3(0, -0.09f, 0), 0.035f, 0.13f, 10, 0.035f);
            b.Cylinder(new Vector3(0, 0.04f, 0), 0.035f, 0.05f, 10, 0.012f);
            b.Cylinder(new Vector3(0, 0.09f, 0), 0.012f, 0.04f, 6);
            b.SetSubmesh(1);
            b.Box(new Vector3(0, 0.13f, 0), new Vector3(0.025f, 0.05f, 0.015f));
            mats = new[] { Mats.Get(null, new Color(0.45f, 0.25f, 0.08f), 1f, 0.9f), Mats.Get(null, new Color(1f, 0.6f, 0.2f), 1f, 0.2f, 0f, new Color(3f, 1.2f, 0.3f)) };
        }
        go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh(go.name, false);
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        var col = go.AddComponent<SphereCollider>();
        col.radius = 0.08f;
        if (ignore != null) Physics.IgnoreCollision(col, ignore);
        var rb = go.AddComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.mass = 0.6f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = velocity;
        rb.angularVelocity = Random.insideUnitSphere * 12f;
        var t = go.AddComponent<Throwable>();
        t.smoke = smoke;
        t.thrower = thrower;
        t.fuseAt = Time.time + (smoke ? 1.6f : 6f);
    }

    void Update()
    {
        if (done) return;
        if (Time.time >= fuseAt || transform.position.y < -5f) Burst(transform.position);
    }

    void OnCollisionEnter(Collision c)
    {
        if (done || smoke) return; // smoke grenades bounce and hiss; Molotovs shatter on contact
        Burst(c.GetContact(0).point);
    }

    void Burst(Vector3 p)
    {
        done = true;
        // Settle on the ground below the impact.
        if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
        if (smoke) SmokeCloud.Create(p);
        else FireZone.Create(p, thrower);
        Destroy(gameObject);
    }
}

// A pool of burning fuel: flames, flickering light, and damage to anyone inside.
public class FireZone : MonoBehaviour
{
    public float radius = 3.2f, life = 7f, damagePerSecond = 28f;
    Transform owner;
    float born;
    Light glow;
    ParticleSystem flames, smoke;

    public static void Create(Vector3 p, Transform owner)
    {
        var go = new GameObject("Fire");
        go.transform.position = p + Vector3.up * 0.05f;
        var f = go.AddComponent<FireZone>();
        f.owner = owner;
        StreetFX.Play(StreetFX.Glass, p, 1f);
        StreetFX.Play(StreetFX.Burn, p, 0.9f, f.life);
        Gun.ReportNoise(p); // people nearby hear the crash
    }

    void Start()
    {
        born = Time.time;
        var ga = GameAssets.Instance;
        flames = StreetFX.Emitter("Flames", transform, ga != null ? ga.flashMaterial : null, new Color(1f, 0.55f, 0.18f, 1f), new Color(1f, 0.2f, 0.05f, 0f),
            90f, 0.9f, new Vector2(0.5f, 1.1f), 1.8f, radius * 0.8f, -0.25f);
        smoke = StreetFX.Emitter("FireSmoke", transform, ga != null ? ga.smokeMaterial : null, new Color(0.12f, 0.1f, 0.09f, 0.55f), new Color(0.2f, 0.19f, 0.18f, 0f),
            14f, 3.5f, new Vector2(1.5f, 3f), 2.2f, radius * 0.6f, -0.08f);
        glow = new GameObject("FireLight").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.up * 1.2f;
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.55f, 0.2f);
        glow.range = radius * 3.5f;
        glow.shadows = LightShadows.None;
        StartCoroutine(Burn());
    }

    IEnumerator Burn()
    {
        var hitThisTick = new HashSet<Health>();
        while (Time.time - born < life)
        {
            hitThisTick.Clear();
            foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up * 0.8f, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = c.GetComponentInParent<Health>();
                if (h == null || h.IsDead || !hitThisTick.Add(h)) continue;
                Vector3 d = h.transform.position - transform.position; d.y = 0;
                if (d.magnitude > radius) continue;
                h.TakeDamage(damagePerSecond * 0.25f, owner);
            }
            yield return new WaitForSeconds(0.25f);
        }
        var em = flames.emission; em.enabled = false;
        var em2 = smoke.emission; em2.enabled = false;
        for (float t = 0; t < 1f; t += Time.deltaTime) { glow.intensity = Mathf.Lerp(3f, 0f, t); yield return null; }
        Destroy(gameObject, 4f);
    }

    void Update()
    {
        if (glow != null && Time.time - born < life)
            glow.intensity = 3f + Mathf.PerlinNoise(Time.time * 9f, 0.3f) * 2.5f;
    }
}

// A thick smoke cloud. While it hangs, nobody can see (or aim) through it.
public class SmokeCloud : MonoBehaviour
{
    public static readonly List<SmokeCloud> All = new List<SmokeCloud>();
    public float maxRadius = 6f, life = 14f;
    float born;
    ParticleSystem puffs;

    public float Radius
    {
        get
        {
            float age = Time.time - born;
            float grow = Mathf.Clamp01(age / 1.5f);
            float fade = Mathf.Clamp01((life - age) / 2.5f);
            return maxRadius * grow * fade;
        }
    }

    public static void Create(Vector3 p)
    {
        var go = new GameObject("SmokeCloud");
        go.transform.position = p;
        go.AddComponent<SmokeCloud>();
        StreetFX.Play(StreetFX.Hiss, p, 0.8f, 8f);
    }

    // True when the straight line a-b passes through any cloud.
    public static bool Blocks(Vector3 a, Vector3 b)
    {
        foreach (var s in All)
        {
            float r = s.Radius * 0.85f;
            if (r < 0.5f) continue;
            Vector3 c = s.transform.position + Vector3.up * 1.5f;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            if ((a + ab * t - c).sqrMagnitude < r * r) return true;
        }
        return false;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Start()
    {
        born = Time.time;
        var ga = GameAssets.Instance;
        puffs = StreetFX.Emitter("Smoke", transform, ga != null ? ga.smokeMaterial : null, new Color(0.78f, 0.78f, 0.76f, 0.85f), new Color(0.7f, 0.7f, 0.68f, 0f),
            36f, 4.5f, new Vector2(3f, 5.5f), 0.9f, maxRadius * 0.55f, -0.02f);
        Destroy(gameObject, life + 5f);
    }

    void Update()
    {
        if (puffs != null && Time.time - born > life - 3f) { var em = puffs.emission; em.enabled = false; }
    }
}

// Small shared helpers: looping particle emitters and procedural sounds.
public static class StreetFX
{
    static AudioClip whoosh, thud, glass, burn, hiss;
    public static AudioClip Whoosh { get { EnsureClips(); return whoosh; } }
    public static AudioClip Thud { get { EnsureClips(); return thud; } }
    public static AudioClip Glass { get { EnsureClips(); return glass; } }
    public static AudioClip Burn { get { EnsureClips(); return burn; } }
    public static AudioClip Hiss { get { EnsureClips(); return hiss; } }

    public static ParticleSystem Emitter(string name, Transform parent, Material mat, Color start, Color end, float rate, float life,
        Vector2 size, float speed, float radius, float gravity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(start.a, 0.15f), new GradientAlphaKey(end.a, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    static void EnsureClips()
    {
        if (whoosh != null) return;
        whoosh = Noise("Whoosh", 0.3f, 0.08f, t => Mathf.Sin(t / 0.3f * Mathf.PI), 0f);
        thud = Noise("Thud", 0.18f, 0.02f, t => Mathf.Exp(-t * 30f), 70f);
        glass = Noise("Glass", 0.5f, 0.6f, t => Mathf.Exp(-t * 9f), 0f, true);
        burn = Noise("Burn", 2f, 0.05f, t => 0.6f + 0.4f * Mathf.PerlinNoise(t * 20f, 0f), 0f, false, true);
        hiss = Noise("Hiss", 2f, 0.9f, t => 1f, 0f, false, true);
    }

    // Filtered noise with an envelope, optional low thump, glassy ringing, or crackle.
    static AudioClip Noise(string name, float seconds, float brightness, System.Func<float, float> env, float thumpHz, bool ring = false, bool crackle = false)
    {
        const int rate = 22050;
        int n = (int)(seconds * rate);
        var data = new float[n];
        float lp = 0f;
        var rnd = new System.Random(name.GetHashCode());
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float w = (float)rnd.NextDouble() * 2f - 1f;
            lp += (w - lp) * Mathf.Lerp(0.02f, 0.9f, brightness);
            float v = lp;
            if (thumpHz > 0) v += Mathf.Sin(t * thumpHz * Mathf.PI * 2f) * 0.9f;
            if (ring) v += (Mathf.Sin(t * 3100f * 6.283f) + Mathf.Sin(t * 4700f * 6.283f)) * 0.25f * Mathf.Exp(-t * 12f);
            if (crackle && rnd.NextDouble() < 0.0015) v += (float)(rnd.NextDouble() * 2 - 1) * 2.5f;
            data[i] = Mathf.Clamp(v * env(t) * 0.7f, -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public static void Play(AudioClip clip, Vector3 p, float volume, float loopFor = 0f)
    {
        if (clip == null) return;
        var go = new GameObject("Sfx_" + clip.name);
        go.transform.position = p;
        var a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volume;
        a.spatialBlend = 1f;
        a.minDistance = 3f;
        a.maxDistance = 60f;
        a.loop = loopFor > 0f;
        a.Play();
        Object.Destroy(go, loopFor > 0f ? loopFor : clip.length + 0.1f);
    }
}
