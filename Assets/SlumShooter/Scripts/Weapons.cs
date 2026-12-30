using System.Collections.Generic;
using UnityEngine;

public enum WeaponType { Pistol, SMG, Rifle, Shotgun, Sniper, LMG }

// Stats for one kind of gun. 'enemyDamage' is per bullet when a gang member fires it.
public class WeaponDef
{
    public WeaponType type;
    public string name;
    public bool automatic;
    public float fireRate, damage, enemyDamage, range, spread, enemySpread, reload, zoomFov, recoil;
    public int pellets = 1, magazine, reserve;
    public WeaponHold hold;
    public float soundFreq, soundLength, soundNoise; // procedural gunshot shape
}

// The six guns: stats, procedurally modelled meshes and a factory that builds a ready Gun.
public static class Weapons
{
    public static readonly WeaponDef[] Defs =
    {
        new WeaponDef { type = WeaponType.Pistol, name = "Pistol", automatic = false, fireRate = 5f, damage = 34f, enemyDamage = 7f, range = 120f,
            spread = 0.004f, enemySpread = 0.04f, magazine = 12, reserve = 72, reload = 1.2f, zoomFov = 50f, recoil = 1.4f, hold = WeaponHold.Pistol,
            soundFreq = 95f, soundLength = 0.22f, soundNoise = 0.35f },
        new WeaponDef { type = WeaponType.SMG, name = "SMG", automatic = true, fireRate = 13f, damage = 17f, enemyDamage = 3.5f, range = 90f,
            spread = 0.02f, enemySpread = 0.06f, magazine = 32, reserve = 160, reload = 1.7f, zoomFov = 50f, recoil = 0.55f, hold = WeaponHold.Rifle,
            soundFreq = 120f, soundLength = 0.16f, soundNoise = 0.5f },
        new WeaponDef { type = WeaponType.Rifle, name = "Assault Rifle", automatic = true, fireRate = 9.5f, damage = 28f, enemyDamage = 5.5f, range = 160f,
            spread = 0.01f, enemySpread = 0.045f, magazine = 30, reserve = 150, reload = 2.1f, zoomFov = 40f, recoil = 1f, hold = WeaponHold.Rifle,
            soundFreq = 75f, soundLength = 0.3f, soundNoise = 0.4f },
        new WeaponDef { type = WeaponType.Shotgun, name = "Shotgun", automatic = false, fireRate = 1.3f, damage = 15f, enemyDamage = 3.2f, range = 45f,
            spread = 0.065f, enemySpread = 0.09f, pellets = 9, magazine = 6, reserve = 36, reload = 2.6f, zoomFov = 52f, recoil = 4.5f, hold = WeaponHold.Rifle,
            soundFreq = 55f, soundLength = 0.45f, soundNoise = 0.3f },
        new WeaponDef { type = WeaponType.Sniper, name = "Sniper Rifle", automatic = false, fireRate = 0.8f, damage = 150f, enemyDamage = 38f, range = 320f,
            spread = 0.0004f, enemySpread = 0.012f, magazine = 5, reserve = 30, reload = 2.8f, zoomFov = 16f, recoil = 5f, hold = WeaponHold.Rifle,
            soundFreq = 50f, soundLength = 0.6f, soundNoise = 0.25f },
        new WeaponDef { type = WeaponType.LMG, name = "LMG", automatic = true, fireRate = 11f, damage = 24f, enemyDamage = 5f, range = 160f,
            spread = 0.025f, enemySpread = 0.06f, magazine = 100, reserve = 300, reload = 4f, zoomFov = 45f, recoil = 0.8f, hold = WeaponHold.Rifle,
            soundFreq = 65f, soundLength = 0.32f, soundNoise = 0.45f },
    };

    public static WeaponDef Get(WeaponType t) => Defs[(int)t];
    public static int Count => Defs.Length;

    // Builds a gun under 'parent' (origin = the hand on the grip, +Z = forward).
    public static Gun Create(WeaponType type, Transform parent, Transform owner, bool enemy)
    {
        var def = Get(type);
        var go = new GameObject(def.name);
        go.transform.SetParent(parent, false);

        var model = new GameObject("Model");
        model.transform.SetParent(go.transform, false);
        var mesh = Model(type, out var mats, out var muzzlePos);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = model.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;

        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(go.transform, false);
        muzzle.localPosition = muzzlePos;

        var gun = go.AddComponent<Gun>();
        gun.Configure(def, enemy);
        gun.muzzle = muzzle;
        gun.owner = owner;
        return gun;
    }

    // ---------------- procedural models ----------------

    static readonly Dictionary<WeaponType, (Mesh mesh, Vector3 muzzle)> models = new Dictionary<WeaponType, (Mesh, Vector3)>();
    static Material[] sharedMats;

    public static Material[] GunMaterials()
    {
        if (sharedMats == null || sharedMats[0] == null)
            sharedMats = new[]
            {
                Mats.Get(null, new Color(0.11f, 0.11f, 0.12f), 1f, 0.55f, 0.85f),          // gunmetal
                Mats.Get(ProcTex.WoodTexture(), Color.white, 6f, 0.35f),                  // wood
                Mats.Get(null, new Color(0.05f, 0.05f, 0.05f), 1f, 0.3f),                 // polymer
                Mats.Get(null, new Color(0.3f, 0.32f, 0.22f), 1f, 0.25f),                 // olive
                Mats.Get(null, new Color(0.08f, 0.12f, 0.2f), 1f, 0.95f, 0.3f),           // lens
            };
        return sharedMats;
    }

    public static Mesh Model(WeaponType type, out Material[] mats, out Vector3 muzzle)
    {
        mats = GunMaterials();
        if (models.TryGetValue(type, out var cached) && cached.mesh != null) { muzzle = cached.muzzle; return cached.mesh; }

        var b = new MeshBuilder();
        const int Metal = 0, Wood = 1, Poly = 2, Olive = 3, Lens = 4;
        void M(int i) => b.SetSubmesh(i);
        b.SetSubmesh(4); // make sure all five submeshes exist
        switch (type)
        {
            case WeaponType.Pistol:
                M(Metal);
                b.Box(new Vector3(0, 0.045f, 0.065f), new Vector3(0.03f, 0.032f, 0.19f), 8f);
                b.Box(new Vector3(0, 0.022f, 0.055f), new Vector3(0.027f, 0.02f, 0.16f), 8f);
                b.Box(new Vector3(0, 0.066f, 0.15f), new Vector3(0.006f, 0.01f, 0.008f));
                b.Box(new Vector3(0, 0.066f, -0.02f), new Vector3(0.02f, 0.01f, 0.008f));
                b.Box(new Vector3(0, -0.002f, 0.06f), new Vector3(0.008f, 0.005f, 0.05f));
                b.CylinderBetween(new Vector3(0, 0.045f, 0.16f), new Vector3(0, 0.045f, 0.165f), 0.007f, 8);
                M(Poly);
                b.Box(new Vector3(0, -0.035f, -0.005f), new Vector3(0.031f, 0.11f, 0.046f), Quaternion.Euler(14f, 0, 0), 8f);
                muzzle = new Vector3(0, 0.045f, 0.17f);
                break;

            case WeaponType.SMG:
                M(Metal);
                b.Box(new Vector3(0, 0.04f, 0.07f), new Vector3(0.045f, 0.06f, 0.26f), 8f);
                b.CylinderBetween(new Vector3(0, 0.045f, 0.2f), new Vector3(0, 0.045f, 0.3f), 0.012f, 10);
                b.Box(new Vector3(0, 0.08f, 0.17f), new Vector3(0.008f, 0.02f, 0.01f));
                b.Box(new Vector3(0, 0.078f, 0.0f), new Vector3(0.025f, 0.016f, 0.02f));
                b.Box(new Vector3(-0.015f, 0.03f, -0.13f), new Vector3(0.006f, 0.006f, 0.2f));
                b.Box(new Vector3(0.015f, 0.03f, -0.13f), new Vector3(0.006f, 0.006f, 0.2f));
                b.Box(new Vector3(0, 0.01f, -0.23f), new Vector3(0.04f, 0.07f, 0.01f));
                M(Poly);
                b.Box(new Vector3(0, -0.07f, 0.01f), new Vector3(0.03f, 0.17f, 0.04f), Quaternion.Euler(6f, 0, 0), 8f);
                muzzle = new Vector3(0, 0.045f, 0.31f);
                break;

            case WeaponType.Rifle:
                M(Metal);
                b.Box(new Vector3(0, 0.035f, 0.08f), new Vector3(0.045f, 0.06f, 0.32f), 8f);
                b.Box(new Vector3(0, 0.07f, 0.06f), new Vector3(0.04f, 0.014f, 0.26f), 8f);
                b.CylinderBetween(new Vector3(0, 0.045f, 0.24f), new Vector3(0, 0.045f, 0.6f), 0.01f, 10);
                b.CylinderBetween(new Vector3(0, 0.045f, 0.6f), new Vector3(0, 0.045f, 0.65f), 0.015f, 10);
                b.CylinderBetween(new Vector3(0, 0.075f, 0.4f), new Vector3(0, 0.075f, 0.52f), 0.008f, 8);
                b.Box(new Vector3(0, 0.078f, 0.57f), new Vector3(0.008f, 0.035f, 0.01f));
                b.Box(new Vector3(0, 0.09f, 0.2f), new Vector3(0.02f, 0.012f, 0.03f));
                {
                    var saved = b.Matrix;
                    Vector3 p = new Vector3(0, 0.0f, 0.14f);
                    float ang = 8f;
                    for (int i = 0; i < 5; i++)
                    {
                        b.Matrix = saved * Matrix4x4.TRS(p, Quaternion.Euler(ang, 0, 0), Vector3.one);
                        b.Box(new Vector3(0, -0.022f, 0), new Vector3(0.026f, 0.046f, 0.062f), 8f);
                        p += Quaternion.Euler(ang, 0, 0) * new Vector3(0, -0.042f, 0);
                        ang += 7f;
                    }
                    b.Matrix = saved;
                }
                M(Wood);
                b.Box(new Vector3(0, 0.077f, 0.33f), new Vector3(0.034f, 0.026f, 0.16f), 8f);
                b.Box(new Vector3(0, 0.035f, 0.33f), new Vector3(0.05f, 0.048f, 0.18f), 8f);
                b.Box(new Vector3(0, 0.005f, -0.2f), new Vector3(0.04f, 0.072f, 0.3f), Quaternion.Euler(-7f, 0, 0), 8f);
                b.Box(new Vector3(0, -0.04f, -0.005f), new Vector3(0.03f, 0.1f, 0.042f), Quaternion.Euler(18f, 0, 0), 8f);
                M(Poly);
                b.Box(new Vector3(0, -0.012f, -0.355f), new Vector3(0.042f, 0.105f, 0.012f), Quaternion.Euler(-7f, 0, 0));
                muzzle = new Vector3(0, 0.045f, 0.66f);
                break;

            case WeaponType.Shotgun:
                M(Metal);
                b.Box(new Vector3(0, 0.04f, 0.05f), new Vector3(0.045f, 0.07f, 0.2f), 8f);
                b.CylinderBetween(new Vector3(0, 0.058f, 0.15f), new Vector3(0, 0.058f, 0.72f), 0.012f, 10);
                b.CylinderBetween(new Vector3(0, 0.028f, 0.15f), new Vector3(0, 0.028f, 0.64f), 0.012f, 10);
                b.Box(new Vector3(0, 0.074f, 0.7f), new Vector3(0.006f, 0.008f, 0.006f));
                M(Wood);
                b.CylinderBetween(new Vector3(0, 0.03f, 0.3f), new Vector3(0, 0.03f, 0.46f), 0.022f, 12);
                b.Box(new Vector3(0, 0.0f, -0.22f), new Vector3(0.042f, 0.085f, 0.32f), Quaternion.Euler(-8f, 0, 0), 8f);
                b.Box(new Vector3(0, -0.03f, -0.035f), new Vector3(0.032f, 0.07f, 0.06f), Quaternion.Euler(25f, 0, 0), 8f);
                M(Poly);
                b.Box(new Vector3(0, -0.02f, -0.38f), new Vector3(0.044f, 0.1f, 0.015f), Quaternion.Euler(-8f, 0, 0));
                muzzle = new Vector3(0, 0.058f, 0.73f);
                break;

            case WeaponType.Sniper:
                M(Wood);
                b.Box(new Vector3(0, 0.025f, 0.12f), new Vector3(0.048f, 0.055f, 0.5f), 8f);
                b.Box(new Vector3(0, -0.01f, -0.26f), new Vector3(0.045f, 0.11f, 0.26f), Quaternion.Euler(-5f, 0, 0), 8f);
                b.Box(new Vector3(0, -0.035f, -0.02f), new Vector3(0.032f, 0.08f, 0.05f), Quaternion.Euler(22f, 0, 0), 8f);
                M(Metal);
                b.Box(new Vector3(0, 0.062f, 0.05f), new Vector3(0.034f, 0.034f, 0.2f), 8f);
                b.CylinderBetween(new Vector3(0, 0.062f, 0.15f), new Vector3(0, 0.062f, 0.9f), 0.012f, 10, true, 0.009f);
                b.CylinderBetween(new Vector3(0.02f, 0.062f, -0.03f), new Vector3(0.06f, 0.045f, -0.03f), 0.005f, 6);
                b.Sphere(new Vector3(0.062f, 0.044f, -0.03f), Vector3.one * 0.01f, 8, 6);
                b.Box(new Vector3(0, 0.09f, 0.0f), new Vector3(0.02f, 0.025f, 0.02f));
                b.Box(new Vector3(0, 0.09f, 0.18f), new Vector3(0.02f, 0.025f, 0.02f));
                M(Poly);
                b.CylinderBetween(new Vector3(0, 0.115f, -0.04f), new Vector3(0, 0.115f, 0.24f), 0.018f, 12);
                b.CylinderBetween(new Vector3(0, 0.115f, -0.08f), new Vector3(0, 0.115f, -0.03f), 0.024f, 12);
                b.CylinderBetween(new Vector3(0, 0.115f, 0.23f), new Vector3(0, 0.115f, 0.29f), 0.026f, 12);
                b.Box(new Vector3(0, 0.0f, 0.08f), new Vector3(0.03f, 0.04f, 0.07f));
                M(Lens);
                b.CylinderBetween(new Vector3(0, 0.115f, 0.288f), new Vector3(0, 0.115f, 0.292f), 0.022f, 12);
                muzzle = new Vector3(0, 0.062f, 0.91f);
                break;

            default: // LMG
                M(Metal);
                b.Box(new Vector3(0, 0.045f, 0.08f), new Vector3(0.06f, 0.085f, 0.34f), 8f);
                b.CylinderBetween(new Vector3(0, 0.05f, 0.25f), new Vector3(0, 0.05f, 0.56f), 0.024f, 12);
                b.CylinderBetween(new Vector3(0, 0.05f, 0.56f), new Vector3(0, 0.05f, 0.8f), 0.012f, 10);
                b.CylinderBetween(new Vector3(0, 0.05f, 0.78f), new Vector3(0, 0.05f, 0.83f), 0.017f, 10);
                b.Box(new Vector3(0, 0.115f, 0.12f), new Vector3(0.015f, 0.012f, 0.13f));
                b.Box(new Vector3(0, 0.1f, 0.06f), new Vector3(0.012f, 0.03f, 0.012f));
                b.Box(new Vector3(0, 0.1f, 0.18f), new Vector3(0.012f, 0.03f, 0.012f));
                b.CylinderBetween(new Vector3(-0.012f, 0.02f, 0.55f), new Vector3(-0.012f, 0.02f, 0.3f), 0.005f, 6);
                b.CylinderBetween(new Vector3(0.012f, 0.02f, 0.55f), new Vector3(0.012f, 0.02f, 0.3f), 0.005f, 6);
                M(Olive);
                b.Box(new Vector3(-0.01f, -0.035f, 0.13f), new Vector3(0.09f, 0.1f, 0.11f), 8f);
                M(Poly);
                b.Box(new Vector3(0, -0.04f, -0.02f), new Vector3(0.032f, 0.1f, 0.042f), Quaternion.Euler(16f, 0, 0), 8f);
                b.Box(new Vector3(0, 0.025f, -0.2f), new Vector3(0.046f, 0.09f, 0.26f), 8f);
                muzzle = new Vector3(0, 0.05f, 0.84f);
                break;
        }
        var mesh = b.ToMesh("Gun_" + type, false);
        models[type] = (mesh, muzzle);
        return mesh;
    }
}
