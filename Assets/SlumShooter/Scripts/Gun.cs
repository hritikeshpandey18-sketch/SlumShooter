using System;
using System.Collections.Generic;
using UnityEngine;

// A hitscan gun used by both the player and enemies: magazine, reload, fire rate,
// spread, shotgun pellets, recoil, glowing muzzle flash, tracers, impact sparks and dust,
// an optional laser sight, and a procedural gunshot sound shaped per weapon type.
public class Gun : MonoBehaviour
{
    [Header("Identity")]
    public WeaponType type = WeaponType.Pistol;
    public string displayName = "Pistol";
    public bool automatic = false;

    [Header("Shooting")]
    public float fireRate = 5f;        // shots per second
    public float damage = 30f;         // per bullet / pellet
    public float range = 150f;
    [Range(0f, 0.2f)] public float spread = 0.006f;
    public int pellets = 1;
    public float recoil = 1f;          // camera kick in degrees (player only)
    public float zoomFov = 45f;

    [Header("Ammo")]
    public int magazineSize = 12;
    public int reserveAmmo = 72;
    public float reloadTime = 1.3f;

    [Header("References")]
    public Transform muzzle;
    public Transform owner;            // whoever holds the gun; their colliders are ignored
    public Color tracerColor = new Color(1f, 0.85f, 0.5f, 1f);
    public bool laserSight;            // marksman warning laser

    public int InMagazine { get; private set; }
    public bool IsReloading { get; private set; }
    public float ReloadProgress => IsReloading ? 1f - Mathf.Clamp01((reloadDone - Time.time) / reloadTime) : 0f;
    [NonSerialized] public Vector3? laserTarget;

    public event Action<bool> OnShot;  // true when the shot hit something with Health
    public static event Action<Vector3> AnyShotFired; // civilians listen for this
    public static void ReportNoise(Vector3 p) => AnyShotFired?.Invoke(p);

    float nextShot, reloadDone, flashOff;
    AudioSource audioSource;
    Light flash;
    GameObject flashMesh;
    LineRenderer laser;
    WeaponDef def;
    static readonly Dictionary<WeaponType, AudioClip> clips = new Dictionary<WeaponType, AudioClip>();
    static AudioClip reloadClip;
    static Material tracerMaterial;

    public void Configure(WeaponDef d, bool enemy)
    {
        def = d;
        type = d.type;
        displayName = d.name;
        automatic = d.automatic;
        fireRate = enemy ? d.fireRate * (d.automatic ? 0.6f : 0.8f) : d.fireRate;
        damage = enemy ? d.enemyDamage : d.damage;
        range = d.range;
        spread = enemy ? d.enemySpread : d.spread;
        pellets = d.pellets;
        recoil = d.recoil;
        zoomFov = d.zoomFov;
        magazineSize = d.magazine;
        reserveAmmo = enemy ? 99999 : d.reserve;
        reloadTime = d.reload;
        InMagazine = magazineSize;
        if (enemy) tracerColor = new Color(1f, 0.55f, 0.4f, 1f);
    }

    void Awake()
    {
        InMagazine = magazineSize;
        if (owner == null) owner = transform.root;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.maxDistance = 110f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
    }

    void Start()
    {
        Transform at = muzzle != null ? muzzle : transform;
        var flashGo = new GameObject("MuzzleFlashLight");
        flashGo.transform.SetParent(at, false);
        flash = flashGo.AddComponent<Light>();
        flash.type = LightType.Point;
        flash.range = 7f;
        flash.intensity = 8f;
        flash.color = new Color(1f, 0.72f, 0.38f);
        flash.shadows = LightShadows.None;
        flash.enabled = false;

        var mat = GameAssets.Instance != null ? GameAssets.Instance.flashMaterial : null;
        if (mat != null)
        {
            flashMesh = new GameObject("MuzzleFlash");
            flashMesh.transform.SetParent(at, false);
            flashMesh.AddComponent<MeshFilter>().sharedMesh = FlashMesh();
            var r = flashMesh.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float s = type == WeaponType.Pistol ? 0.7f : type == WeaponType.Shotgun || type == WeaponType.Sniper ? 1.4f : 1f;
            flashMesh.transform.localScale = Vector3.one * s;
            flashMesh.SetActive(false);
        }

        if (laserSight)
        {
            laser = gameObject.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.startWidth = 0.012f;
            laser.endWidth = 0.008f;
            laser.sharedMaterial = TracerMaterial();
            laser.startColor = new Color(1f, 0.1f, 0.1f, 0.9f);
            laser.endColor = new Color(1f, 0.1f, 0.1f, 0.35f);
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.enabled = false;
        }
        if (!clips.ContainsKey(type)) clips[type] = MakeShotClip(def ?? Weapons.Get(type));
        if (reloadClip == null) reloadClip = MakeReloadClip();
    }

    void OnDisable()
    {
        IsReloading = false; // switching weapons cancels a reload
        if (flash != null) flash.enabled = false;
        if (flashMesh != null) flashMesh.SetActive(false);
        if (laser != null) laser.enabled = false;
    }

    void Update()
    {
        if (IsReloading && Time.time >= reloadDone)
        {
            int take = Mathf.Min(magazineSize - InMagazine, reserveAmmo);
            InMagazine += take;
            reserveAmmo -= take;
            IsReloading = false;
        }
        if (Time.time > flashOff)
        {
            if (flash != null && flash.enabled) flash.enabled = false;
            if (flashMesh != null && flashMesh.activeSelf) flashMesh.SetActive(false);
        }
        if (laser != null)
        {
            laser.enabled = laserTarget.HasValue;
            if (laserTarget.HasValue)
            {
                Vector3 a = muzzle != null ? muzzle.position : transform.position;
                Vector3 dir = laserTarget.Value - a;
                Vector3 end = PhysicsUtil.Raycast(a, dir, range, owner, out var hit) ? hit.point : a + dir.normalized * range;
                laser.SetPosition(0, a);
                laser.SetPosition(1, end);
            }
        }
    }

    public bool CanFire => !IsReloading && Time.time >= nextShot && InMagazine > 0;

    public void StartReload()
    {
        if (IsReloading || InMagazine >= magazineSize || reserveAmmo <= 0) return;
        IsReloading = true;
        reloadDone = Time.time + reloadTime;
        if (audioSource != null && reloadClip != null) audioSource.PlayOneShot(reloadClip, 0.5f);
    }

    public void AddAmmo(int amount) => reserveAmmo += amount;

    // Fires toward a point in the world. Returns true if a shot was fired.
    public bool FireAt(Vector3 targetPoint)
    {
        if (!CanFire)
        {
            if (InMagazine <= 0 && !IsReloading) StartReload();
            return false;
        }

        nextShot = Time.time + 1f / fireRate;
        InMagazine--;

        Vector3 origin = muzzle != null ? muzzle.position : transform.position;
        Vector3 aim = (targetPoint - origin).normalized;
        bool hitTarget = false;
        for (int p = 0; p < Mathf.Max(1, pellets); p++)
        {
            Vector3 dir = (aim + UnityEngine.Random.insideUnitSphere * spread).normalized;
            Vector3 end = origin + dir * range;
            if (PhysicsUtil.Raycast(origin, dir, range, owner, out var hit))
            {
                end = hit.point;
                var health = hit.collider.GetComponentInParent<Health>();
                if (health != null && !health.IsDead)
                {
                    health.TakeDamage(damage, owner);
                    hitTarget = true;
                    ImpactFX.Blood(hit.point, hit.normal);
                }
                else
                {
                    ImpactFX.Spark(hit.point, hit.normal);
                    if (p == 0 || pellets <= 3) SpawnHole(hit);
                }
                if (hit.rigidbody != null) hit.rigidbody.AddForceAtPosition(dir * 4f, hit.point, ForceMode.Impulse);
            }
            if (p < 3) SpawnTracer(origin, end);
        }

        if (flash != null) { flash.enabled = true; flashOff = Time.time + 0.045f; }
        if (flashMesh != null)
        {
            flashMesh.SetActive(true);
            flashMesh.transform.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
        }
        audioSource.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
        if (clips.TryGetValue(type, out var clip)) audioSource.PlayOneShot(clip, 0.65f);
        OnShot?.Invoke(hitTarget);
        AnyShotFired?.Invoke(origin);
        return true;
    }

    static Material TracerMaterial()
    {
        if (tracerMaterial == null)
            tracerMaterial = GameAssets.Instance != null && GameAssets.Instance.lineMaterial != null
                ? GameAssets.Instance.lineMaterial
                : new Material(Shader.Find("Sprites/Default"));
        return tracerMaterial;
    }

    void SpawnTracer(Vector3 a, Vector3 b)
    {
        var go = new GameObject("Tracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startWidth = 0.025f;
        lr.endWidth = 0.008f;
        lr.sharedMaterial = TracerMaterial();
        lr.startColor = tracerColor * 2f;
        lr.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.15f);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, 0.05f);
    }

    static Mesh holeMesh;
    static void SpawnHole(RaycastHit hit)
    {
        var dark = GameAssets.TintedOrNull(new Color(0.06f, 0.05f, 0.05f));
        if (dark == null) return;
        if (holeMesh == null)
        {
            var b = new MeshBuilder();
            b.Blob(Vector3.zero, 0.035f, 3, 8, 0.3f);
            holeMesh = b.ToMesh("BulletHole", false);
        }
        var mark = new GameObject("BulletHole");
        mark.AddComponent<MeshFilter>().sharedMesh = holeMesh;
        var r = mark.AddComponent<MeshRenderer>();
        r.sharedMaterial = dark;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mark.transform.position = hit.point + hit.normal * 0.006f;
        mark.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0);
        if (!hit.collider.gameObject.isStatic) mark.transform.SetParent(hit.collider.transform, true);
        Destroy(mark, 12f);
    }

    static Mesh flashMeshShared;
    static Mesh FlashMesh()
    {
        if (flashMeshShared != null) return flashMeshShared;
        var b = new MeshBuilder();
        // two crossed quads along the barrel plus a front-facing star
        b.Face(new Vector3(0, 0, 0.12f), Vector3.right, Vector3.up, 0.12f, 0.06f, 1f, true);
        b.Face(new Vector3(0, 0, 0.12f), Vector3.up, Vector3.forward, 0.06f, 0.12f, 1f, true);
        b.Face(new Vector3(0, 0, 0.01f), Vector3.forward, Vector3.up, 0.08f, 0.08f, 1f, true);
        // UVs: map each quad to the full texture
        var uv = b.uvs;
        for (int i = 0; i < uv.Count; i += 4)
        {
            uv[i] = new Vector2(0, 0); uv[i + 1] = new Vector2(0, 1); uv[i + 2] = new Vector2(1, 1); uv[i + 3] = new Vector2(1, 0);
        }
        flashMeshShared = b.ToMesh("MuzzleFlash", false);
        var white = new Color[flashMeshShared.vertexCount];
        for (int i = 0; i < white.Length; i++) white[i] = Color.white;
        flashMeshShared.colors = white; // the particle shader multiplies by vertex colour
        return flashMeshShared;
    }

    // A short noise burst with a low thump, shaped per weapon.
    static AudioClip MakeShotClip(WeaponDef d)
    {
        const int rate = 44100;
        int length = (int)(rate * d.soundLength);
        var data = new float[length];
        var rng = new System.Random((int)d.type + 3);
        float lowPass = 0f, low2 = 0f;
        float decay = 2.2f / d.soundLength * 2.5f;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)rate;
            float envelope = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 2000f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lowPass = Mathf.Lerp(lowPass, noise, d.soundNoise);
            low2 = Mathf.Lerp(low2, lowPass, 0.2f);
            float thump = Mathf.Sin(2f * Mathf.PI * d.soundFreq * t * (1f - t * 1.5f)) * Mathf.Exp(-t * 26f);
            float crack = t < 0.012f ? noise * (1f - t / 0.012f) : 0f;
            float tail = low2 * Mathf.Exp(-t * decay * 0.35f) * 0.5f;
            data[i] = Mathf.Clamp((lowPass * 0.8f + thump * 0.9f + crack * 0.6f) * envelope + tail, -1f, 1f);
        }
        var clip = AudioClip.Create("Gunshot_" + d.type, length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeReloadClip()
    {
        const int rate = 22050;
        int length = (int)(rate * 0.5f);
        var data = new float[length];
        var rng = new System.Random(5);
        foreach (float at in new[] { 0.02f, 0.3f })
        {
            int start = (int)(at * rate);
            for (int i = 0; i < 1500 && start + i < length; i++)
            {
                float t = i / (float)rate;
                data[start + i] += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 2400f) * Mathf.Exp(-t * 120f) * 0.4f;
            }
        }
        var clip = AudioClip.Create("Reload", length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

// Pooled particle effects for bullet impacts: glowing sparks + dust on walls, red puffs on people.
public static class ImpactFX
{
    static ParticleSystem sparks, dust, blood;

    static ParticleSystem Make(string name, Material mat, float size, float life, float speed, float gravity, bool stretch)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.gravityModifier = gravity;
        main.maxParticles = 400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1f; }
        ps.Play();
        return ps;
    }

    static bool Ready()
    {
        if (sparks != null) return true;
        var ga = GameAssets.Instance;
        if (ga == null || ga.flashMaterial == null) return false;
        sparks = Make("ImpactSparks", ga.flashMaterial, 0.05f, 0.35f, 7f, 1.2f, true);
        var smoke = ga.smokeMaterial != null ? ga.smokeMaterial : ga.lineMaterial;
        dust = Make("ImpactDust", smoke, 0.5f, 0.9f, 1.2f, -0.05f, false);
        blood = Make("ImpactBlood", smoke, 0.25f, 0.5f, 1.5f, 0.6f, false);
        return true;
    }

    public static void Spark(Vector3 p, Vector3 n)
    {
        if (!Ready()) return;
        var e = new ParticleSystem.EmitParams { position = p + n * 0.02f, applyShapeToPosition = false };
        for (int i = 0; i < 6; i++)
        {
            e.velocity = (n + UnityEngine.Random.insideUnitSphere * 0.9f).normalized * UnityEngine.Random.Range(2f, 7f);
            e.startColor = new Color(1f, 0.75f, 0.35f, 1f);
            sparks.Emit(e, 1);
        }
        e.velocity = n * 0.6f;
        e.startColor = new Color(0.62f, 0.56f, 0.46f, 0.55f);
        dust.Emit(e, 2);
    }

    public static void Blood(Vector3 p, Vector3 n)
    {
        if (!Ready()) return;
        var e = new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false };
        for (int i = 0; i < 3; i++)
        {
            e.velocity = (n + UnityEngine.Random.insideUnitSphere).normalized * UnityEngine.Random.Range(0.5f, 2f);
            e.startColor = new Color(0.45f, 0.03f, 0.03f, 0.85f);
            blood.Emit(e, 1);
        }
    }
}
