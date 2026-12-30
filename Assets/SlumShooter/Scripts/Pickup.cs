using UnityEngine;

// Ammo boxes, first-aid kits and dropped guns. Walk over them to collect.
public class Pickup : MonoBehaviour
{
    public enum Kind { Ammo, Health, Weapon, Rod }
    public Kind kind = Kind.Ammo;
    public WeaponType weapon;
    public float healAmount = 60f;

    Vector3 basePos;
    static Transform player;
    static Health playerHealth;
    static PlayerShooter playerShooter;

    void Start() => basePos = transform.position;

    void Update()
    {
        transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        transform.position = basePos + Vector3.up * (0.1f + Mathf.Sin(Time.time * 2.5f) * 0.08f);

        if (player == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
            playerHealth = pc.GetComponent<Health>();
            playerShooter = pc.GetComponent<PlayerShooter>();
        }

        Vector3 d = player.position - basePos;
        if (Mathf.Abs(d.y) < 2f && new Vector2(d.x, d.z).sqrMagnitude < 1.8f) TryCollect();
    }

    void TryCollect()
    {
        switch (kind)
        {
            case Kind.Health:
                if (playerHealth == null || playerHealth.Current >= playerHealth.maxHealth) return;
                playerHealth.Heal(healAmount);
                GameHUD.Notify("+ Health");
                break;
            case Kind.Ammo:
                if (playerShooter == null) return;
                playerShooter.AddAmmoToAll();
                if (PlayerStreetWeapons.Instance != null) PlayerStreetWeapons.Instance.TopUp();
                GameHUD.Notify("+ Ammo  + Molotov  + Smoke");
                break;
            case Kind.Weapon:
                if (playerShooter == null) return;
                playerShooter.GiveWeapon(weapon);
                break;
            case Kind.Rod:
                if (PlayerStreetWeapons.Instance == null) return;
                PlayerStreetWeapons.Instance.GiveRod();
                break;
        }
        Destroy(gameObject);
    }

    // ---------------- building ----------------

    static Mesh ammoMesh, aidMesh;

    public static Pickup Spawn(Kind kind, Vector3 position)
    {
        var root = new GameObject(kind == Kind.Ammo ? "AmmoBox" : "FirstAid");
        root.transform.position = position;
        var p = root.AddComponent<Pickup>();
        p.kind = kind;

        var model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        var mf = model.AddComponent<MeshFilter>();
        var mr = model.AddComponent<MeshRenderer>();
        if (kind == Kind.Ammo)
        {
            if (ammoMesh == null)
            {
                var b = new MeshBuilder();
                b.Box(new Vector3(0, 0, 0), new Vector3(0.55f, 0.26f, 0.3f), 4f);
                b.Box(new Vector3(0, 0.15f, 0), new Vector3(0.57f, 0.05f, 0.32f), 4f);
                b.SetSubmesh(1);
                b.Box(new Vector3(0, 0.185f, 0), new Vector3(0.14f, 0.02f, 0.05f));
                b.Box(new Vector3(-0.2f, 0.02f, -0.155f), new Vector3(0.06f, 0.12f, 0.012f));
                b.Box(new Vector3(0.2f, 0.02f, -0.155f), new Vector3(0.06f, 0.12f, 0.012f));
                ammoMesh = b.ToMesh("AmmoBox", false);
            }
            mf.sharedMesh = ammoMesh;
            mr.sharedMaterials = new[] { Mats.Get(null, new Color(0.3f, 0.34f, 0.2f), 1f, 0.3f), Mats.Get(null, new Color(0.9f, 0.72f, 0.22f), 1f, 0.6f, 0.8f, new Color(0.4f, 0.3f, 0.05f)) };
        }
        else
        {
            if (aidMesh == null)
            {
                var b = new MeshBuilder();
                b.Box(Vector3.zero, new Vector3(0.45f, 0.3f, 0.2f), 4f);
                b.Box(new Vector3(0, 0.19f, 0), new Vector3(0.18f, 0.04f, 0.04f));
                b.SetSubmesh(1);
                b.Box(new Vector3(0, 0, -0.103f), new Vector3(0.2f, 0.06f, 0.008f));
                b.Box(new Vector3(0, 0, -0.103f), new Vector3(0.06f, 0.2f, 0.008f));
                b.Box(new Vector3(0, 0, 0.103f), new Vector3(0.2f, 0.06f, 0.008f));
                b.Box(new Vector3(0, 0, 0.103f), new Vector3(0.06f, 0.2f, 0.008f));
                aidMesh = b.ToMesh("FirstAid", false);
            }
            mf.sharedMesh = aidMesh;
            mr.sharedMaterials = new[] { Mats.Get(null, new Color(0.95f, 0.95f, 0.92f), 1f, 0.4f), Mats.Get(null, new Color(0.85f, 0.1f, 0.1f), 1f, 0.3f, 0f, new Color(1.2f, 0.1f, 0.1f)) };
        }
        return p;
    }

    // The iron rod, lying with a glowing ring like the guns.
    public static Pickup SpawnRod(Vector3 position)
    {
        var root = new GameObject("IronRod");
        root.transform.position = position;
        var p = root.AddComponent<Pickup>();
        p.kind = Kind.Rod;
        var model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        model.transform.localPosition = new Vector3(0.45f, 0, 0);
        var b = new MeshBuilder();
        b.Cylinder(Vector3.zero, 0.016f, 0.95f, 8);
        model.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Rod", false);
        model.AddComponent<MeshRenderer>().sharedMaterial = Mats.Get(null, new Color(0.35f, 0.3f, 0.27f), 1f, 0.45f, 0.8f);
        var glow = new GameObject("Glow");
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0, -0.12f, 0);
        var g = new MeshBuilder();
        g.Torus(Vector3.zero, 0.5f, 0.018f, 24, 4);
        glow.AddComponent<MeshFilter>().sharedMesh = g.ToMesh("PickupRing", false);
        glow.AddComponent<MeshRenderer>().sharedMaterial = Mats.Get(null, new Color(0.2f, 0.9f, 1f), 1f, 0.5f, 0f, new Color(0.3f, 2.2f, 2.8f));
        return p;
    }

    // A dropped gun, glowing slightly so it stands out on the ground.
    public static Pickup SpawnWeapon(WeaponType type, Vector3 position)
    {
        var root = new GameObject("Weapon_" + type);
        root.transform.position = position;
        var p = root.AddComponent<Pickup>();
        p.kind = Kind.Weapon;
        p.weapon = type;

        var model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0, 90f, 0);
        var mesh = Weapons.Model(type, out var mats, out var muzzle);
        model.transform.localPosition = new Vector3(muzzle.z * 0.4f, 0, 0);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        model.AddComponent<MeshRenderer>().sharedMaterials = mats;

        var glow = new GameObject("Glow");
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0, -0.12f, 0);
        var b = new MeshBuilder();
        b.Torus(Vector3.zero, 0.42f, 0.018f, 24, 4);
        glow.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("PickupRing", false);
        glow.AddComponent<MeshRenderer>().sharedMaterial = Mats.Get(null, new Color(0.2f, 0.9f, 1f), 1f, 0.5f, 0f, new Color(0.3f, 2.2f, 2.8f));
        return p;
    }
}
