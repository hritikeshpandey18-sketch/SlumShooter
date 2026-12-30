using System.Collections.Generic;
using UnityEngine;

public enum WeaponHold { Rifle, Pistol }

// Builds a person procedurally from a CharacterLook: smooth lofted body parts, clothes
// with fabric textures, a painted face, hair, beard, headwear and accessories. Each bone
// gets one mesh. Animates procedurally: walk/run from real speed, gun poses that follow
// aim pitch, reload and hit flinch, or swinging arms when unarmed.
public class CharacterRig : MonoBehaviour
{
    public CharacterLook look = new CharacterLook();

    [Header("Pose")]
    public bool armed = true;
    public WeaponHold hold = WeaponHold.Rifle;
    public Transform weaponHolder;           // moved to the right hand each frame when armed
    [HideInInspector] public float aimPitch; // degrees, positive = looking down
    [HideInInspector] public Gun activeGun;  // for the reload pose

    Transform rig, hips, spine, head, shoulderL, shoulderR, elbowL, elbowR, handL, handR, hipL, hipR, kneeL, kneeR;
    Vector3 lastPos;
    float phase, smoothSpeed, flinch, flinchSide;
    bool built;
    readonly List<Renderer> renderers = new List<Renderer>();
    bool shadowsOn = true, nearCamera = true;
    float lodCheck;
    static Transform camT;
    public bool IsPlayer; // the player always animates and casts shadows

    public float Speed => smoothSpeed;
    public float scale => look.height;
    public Transform HandR => handR;

    void Start()
    {
        Build();
        var h = GetComponent<Health>();
        if (h != null) h.OnDamaged += (a, b) => Flinch();
    }

    public void Flinch()
    {
        flinch = 1f;
        flinchSide = Random.value < 0.5f ? -1f : 1f;
    }

    // ---------------- building ----------------

    class BoneMesh
    {
        public readonly MeshBuilder b = new MeshBuilder();
        public readonly List<Material> mats = new List<Material>();
        public MeshBuilder Use(Material m)
        {
            int i = mats.IndexOf(m);
            if (i < 0) { mats.Add(m); i = mats.Count - 1; }
            b.SetSubmesh(i);
            return b;
        }
    }

    readonly Dictionary<Transform, BoneMesh> boneMeshes = new Dictionary<Transform, BoneMesh>();
    MeshBuilder On(Transform bone, Material m)
    {
        if (!boneMeshes.TryGetValue(bone, out var bm)) { bm = new BoneMesh(); boneMeshes[bone] = bm; }
        return bm.Use(m);
    }

    static MeshBuilder.Ring R(float y, float rx, float rz, float z = 0f) => new MeshBuilder.Ring(y, rx, rz, z);

    public void Build()
    {
        if (built) return;
        built = true;
        var lib = HumanLibrary.Instance;
        if (lib != null && lib.Ready && BuildHuman(lib)) return;
        var L = look;
        bool fem = L.female;
        float bw = L.build;

        rig = new GameObject("Rig").transform;
        rig.SetParent(transform, false);
        rig.localScale = Vector3.one * L.height;

        float sw = (fem ? 0.9f : 1f) + bw * 0.06f;
        hips = Joint("Hips", rig, new Vector3(0, 0.92f, 0));
        spine = Joint("Spine", hips, new Vector3(0, 0.06f, 0));
        head = Joint("Head", spine, new Vector3(0, 0.5f, 0));
        if (L.child) head.localScale = Vector3.one * 1.16f;
        else if (fem) head.localScale = Vector3.one * 0.96f;
        shoulderL = Joint("ShoulderL", spine, new Vector3(-0.19f * sw, 0.44f, 0));
        shoulderR = Joint("ShoulderR", spine, new Vector3(0.19f * sw, 0.44f, 0));
        elbowL = Joint("ElbowL", shoulderL, new Vector3(0, -0.29f, 0));
        elbowR = Joint("ElbowR", shoulderR, new Vector3(0, -0.29f, 0));
        handL = Joint("HandL", elbowL, new Vector3(0, -0.26f, 0));
        handR = Joint("HandR", elbowR, new Vector3(0, -0.26f, 0));
        hipL = Joint("HipL", hips, new Vector3(-0.095f - bw * 0.01f, -0.05f, 0));
        hipR = Joint("HipR", hips, new Vector3(0.095f + bw * 0.01f, -0.05f, 0));
        kneeL = Joint("KneeL", hipL, new Vector3(0, -0.42f, 0));
        kneeR = Joint("KneeR", hipR, new Vector3(0, -0.42f, 0));

        // ---- materials ----
        Texture2D plainTex = ProcTex.FabricTexture(ProcTex.Fabric.Plain, Color.white, Color.white);
        Texture2D leatherTex = ProcTex.FabricTexture(ProcTex.Fabric.Leather, Color.white, Color.white);
        Material skinM = Mats.Get(ProcTex.FabricTexture(ProcTex.Fabric.Skin, Color.white, Color.white), L.skin, 4f, 0.35f);
        Material hairM = Mats.Get(ProcTex.FabricTexture(ProcTex.Fabric.Rib, Color.white, Color.white), L.hairColor, 9f, 0.3f);
        Material topM = FabricMat(L.topFabric, L.topColor, L.topColor2, L.top == TopKind.LeatherJacket ? 0.55f : 0.12f);
        Material innerM = Mats.Get(plainTex, L.topColor2, 3f, 0.1f);
        Material bottomM = FabricMat(L.bottomFabric, L.bottomColor, L.bottomColor2, 0.1f, L.bottom == BottomKind.Lungi || L.bottom == BottomKind.Saree ? 2f : 3f);
        Material shoeM = Mats.Get(leatherTex, L.shoeColor, 3f, L.shoes == Footwear.Sneakers ? 0.2f : 0.45f);
        Material soleM = Mats.Get(null, L.shoes == Footwear.Sneakers ? new Color(0.92f, 0.92f, 0.9f) : new Color(0.08f, 0.07f, 0.06f), 1f, 0.2f);
        Material accentM = Mats.Get(plainTex, L.accent, 3f, 0.1f);
        Material darkM = Mats.Get(null, new Color(0.08f, 0.08f, 0.09f), 1f, 0.6f);
        Material leatherM = Mats.Get(leatherTex, new Color(0.2f, 0.13f, 0.08f), 4f, 0.5f);
        Material goldM = Mats.Get(null, new Color(1f, 0.78f, 0.3f), 1f, 0.85f, 1f);
        Material metalM = Mats.Get(null, new Color(0.7f, 0.7f, 0.72f), 1f, 0.8f, 1f);
        Material rigM = Mats.Get(plainTex, new Color(0.22f, 0.24f, 0.16f), 3f, 0.15f);

        bool longSleeves = L.top == TopKind.LongShirt || L.top == TopKind.Jacket || L.top == TopKind.LeatherJacket || L.top == TopKind.Hoodie || L.top == TopKind.Kurta;
        bool threeQuarter = L.top == TopKind.Kameez;
        bool sleeveless = L.top == TopKind.Vest;
        bool tunic = L.top == TopKind.Kurta || L.top == TopKind.Kameez;
        bool wideLegs = L.bottom == BottomKind.Lungi || L.bottom == BottomKind.Saree;

        // ---- torso ----
        float waistX = Mathf.Lerp(0.132f, 0.18f, bw) - (fem ? 0.018f : 0f), waistZ = Mathf.Lerp(0.088f, 0.135f, bw);
        float chestX = Mathf.Lerp(0.16f, 0.19f, bw) - (fem ? 0.022f : 0f), chestZ = Mathf.Lerp(0.102f, 0.125f, bw) + (fem ? 0.01f : 0f);
        float shoulderX = Mathf.Lerp(0.178f, 0.205f, bw) * sw;
        float pelvisX = 0.158f + (fem ? 0.022f : 0f) + bw * 0.012f;
        float belly = bw * 0.02f;
        var torso = new[]
        {
            R(-0.12f, pelvisX * 0.98f, waistZ), R(0f, waistX, waistZ, belly), R(0.13f, Mathf.Lerp(waistX, chestX, 0.45f), Mathf.Lerp(waistZ, chestZ, 0.4f), belly * 0.6f),
            R(0.26f, chestX, chestZ, fem ? 0.012f : 0.004f), R(0.35f, chestX * 1.02f, chestZ * 0.97f), R(0.42f, shoulderX, chestZ * 0.84f),
            R(0.475f, shoulderX * 0.62f, 0.08f), R(0.505f, 0.066f, 0.058f)
        };
        On(spine, topM).Loft(torso, 16, true, false);

        if (L.top == TopKind.Jacket || L.top == TopKind.LeatherJacket || L.top == TopKind.Hoodie)
        {
            FrontStrip(On(spine, innerM), torso, 11f, 1.012f, 0, torso.Length - 1);
            FrontStrip(On(spine, Mats.Get(null, L.topColor * 0.75f, 1f, 0.3f)), torso, 15f, 1.02f, 3, torso.Length - 1, 11f);
            On(spine, topM).Loft(new[] { R(0.46f, 0.105f, 0.085f), R(0.53f, 0.085f, 0.075f) }, 12, false, false);
            if (L.top == TopKind.Hoodie) On(spine, topM).Sphere(new Vector3(0, 0.47f, -0.1f), new Vector3(0.12f, 0.06f, 0.07f), 10, 6);
        }
        else if (L.top == TopKind.Shirt || L.top == TopKind.LongShirt)
        {
            On(spine, topM).Loft(new[] { R(0.465f, 0.085f, 0.072f), R(0.525f, 0.075f, 0.066f) }, 12, false, false);
            FrontStrip(On(spine, Mats.Get(null, L.topColor * 0.85f, 1f, 0.15f)), torso, 2.2f, 1.006f, 0, 6);
            On(spine, topM).Box(new Vector3(-0.075f, 0.32f, chestZ * 0.98f + 0.004f), new Vector3(0.06f, 0.07f, 0.008f));
        }
        else if (tunic)
        {
            On(spine, topM).Loft(new[] { R(0.47f, 0.078f, 0.068f), R(0.52f, 0.072f, 0.064f) }, 12, false, false);
            FrontStrip(On(spine, Mats.Get(null, L.topColor * 0.8f, 1f, 0.15f)), torso, 3f, 1.006f, 3, 6);
        }
        else if (L.top == TopKind.Vest || L.top == TopKind.SareeBlouse || L.top == TopKind.TShirt)
        {
            FrontStrip(On(spine, skinM), torso, L.top == TopKind.TShirt ? 16f : 26f, 1.004f, L.top == TopKind.TShirt ? 6 : 5, 7);
        }

        // ---- pelvis ----
        var pelvis = new[] { R(-0.15f, pelvisX * 0.9f, waistZ * 0.95f), R(-0.06f, pelvisX, waistZ * 1.04f), R(0.07f, waistX * 1.03f, waistZ * 1.02f, belly) };
        On(hips, tunic ? topM : bottomM).Loft(pelvis, 14, true, true);
        if (L.belt && !tunic)
        {
            float bx = waistX * 1.06f + 0.004f, bz = waistZ * 1.05f + 0.004f;
            On(hips, leatherM).Loft(new[] { R(0.02f, bx, bz, belly), R(0.06f, bx, bz, belly) }, 14, false, false);
            On(hips, metalM).Box(new Vector3(0, 0.04f, bz + belly + 0.004f), new Vector3(0.05f, 0.035f, 0.01f));
        }
        if (L.bottom == BottomKind.Lungi) On(hips, bottomM).Sphere(new Vector3(0.03f, 0.05f, waistZ + 0.01f), new Vector3(0.035f, 0.025f, 0.02f), 8, 6);

        // ---- legs ----
        foreach (var (hip, knee, side) in new[] { (hipL, kneeL, -1f), (hipR, kneeR, 1f) })
        {
            float t = bw * 0.016f;
            if (wideLegs)
            {
                On(hip, bottomM).Loft(new[] { R(0.05f, 0.095f + t, 0.1f + t), R(-0.2f, 0.105f + t, 0.11f + t), R(-0.43f, 0.115f + t, 0.12f + t) }, 12, false, false);
                On(knee, bottomM).Loft(new[] { R(0.02f, 0.115f + t, 0.12f + t), R(-0.36f, 0.122f + t, 0.128f + t) }, 12, false, true);
                On(knee, skinM).Loft(new[] { R(-0.3f, 0.034f, 0.036f), R(-0.4f, 0.032f, 0.034f) }, 8, false, false);
            }
            else
            {
                bool shorts = L.bottom == BottomKind.Shorts;
                float loose = L.bottom == BottomKind.Salwar ? 0.018f : (L.bottom == BottomKind.Cargo ? 0.008f : 0f);
                var thigh = new[] { R(0.05f, 0.086f + t, 0.089f + t), R(-0.06f, 0.083f + t + loose, 0.086f + t + loose), R(-0.22f, 0.069f + t + loose, 0.073f + t + loose), R(-0.43f, 0.052f + t + loose, 0.055f + t + loose) };
                if (shorts)
                {
                    On(hip, bottomM).Loft(new[] { R(0.05f, 0.092f + t, 0.095f + t), R(-0.24f, 0.08f + t, 0.083f + t) }, 12, false, true);
                    On(hip, skinM).Loft(thigh, 12, false, false);
                }
                else On(hip, bottomM).Loft(thigh, 12, false, false);
                if (L.bottom == BottomKind.Cargo) On(hip, Mats.Get(null, L.bottomColor * 0.85f, 1f, 0.1f)).Box(new Vector3(side * (0.08f + t), -0.22f, 0f), new Vector3(0.03f, 0.13f, 0.1f));

                Material shinM = shorts ? skinM : bottomM;
                var shin = L.bottom == BottomKind.Salwar
                    ? new[] { R(0.02f, 0.07f, 0.073f), R(-0.15f, 0.07f, 0.072f), R(-0.33f, 0.045f, 0.047f), R(-0.39f, 0.04f, 0.042f) }
                    : new[] { R(0.02f, 0.054f + t + loose, 0.057f + t + loose), R(-0.1f, 0.053f + t + loose, 0.057f + t + loose), R(-0.3f, 0.041f + loose, 0.043f + loose), R(-0.39f, 0.037f + loose, 0.039f + loose) };
                On(knee, shinM).Loft(shin, 12, false, false);
                On(knee, shinM).Sphere(Vector3.zero, Vector3.one * (0.054f + t + loose), 10, 6);
                if (L.shoes == Footwear.Boots) On(knee, shoeM).Loft(new[] { R(-0.22f, 0.052f, 0.055f), R(-0.4f, 0.05f, 0.054f) }, 12, true, false);
            }
            if (tunic)
            {
                float len = L.top == TopKind.Kurta ? -0.32f : -0.4f;
                On(hip, topM).Loft(new[] { R(0.06f, 0.1f, 0.105f), R(len, 0.118f, 0.124f) }, 12, false, false);
            }

            switch (L.shoes)
            {
                case Footwear.Chappal:
                    On(knee, skinM).Sphere(new Vector3(0, -0.415f, 0.045f), new Vector3(0.042f, 0.028f, 0.115f), 10, 6);
                    On(knee, shoeM).Box(new Vector3(0, -0.443f, 0.045f), new Vector3(0.095f, 0.012f, 0.25f));
                    On(knee, shoeM).Box(new Vector3(0, -0.41f, 0.1f), new Vector3(0.088f, 0.012f, 0.025f));
                    break;
                case Footwear.Barefoot:
                    On(knee, skinM).Sphere(new Vector3(0, -0.425f, 0.045f), new Vector3(0.043f, 0.027f, 0.115f), 10, 6);
                    break;
                default:
                    On(knee, shoeM).Sphere(new Vector3(0, -0.41f, 0.04f), new Vector3(0.05f, 0.042f, 0.125f), 12, 8);
                    On(knee, soleM).Box(new Vector3(0, -0.442f, 0.045f), new Vector3(0.1f, 0.018f, 0.255f));
                    break;
            }
        }

        // ---- arms ----
        foreach (var (sh, el, hand, side) in new[] { (shoulderL, elbowL, handL, -1f), (shoulderR, elbowR, handR, 1f) })
        {
            float m = bw * 0.012f - (fem ? 0.006f : 0f);
            var upper = new[] { R(0.02f, 0.05f + m, 0.052f + m), R(-0.04f, 0.05f + m, 0.052f + m), R(-0.15f, 0.044f + m, 0.046f + m), R(-0.29f, 0.037f + m * 0.5f, 0.039f + m * 0.5f) };
            On(sh, sleeveless ? skinM : topM).Sphere(Vector3.zero, Vector3.one * (0.058f + m), 10, 8);
            if (longSleeves || threeQuarter)
                On(sh, topM).Loft(Grow(upper, 0.008f), 10, false, false);
            else
            {
                On(sh, skinM).Loft(upper, 10, false, false);
                if (!sleeveless) On(sh, topM).Loft(new[] { R(0.02f, 0.062f + m, 0.064f + m), R(-0.14f, 0.058f + m, 0.06f + m) }, 10, false, false);
            }
            if (L.armband && side < 0) On(sh, accentM).Loft(new[] { R(-0.08f, 0.06f + m, 0.062f + m), R(-0.12f, 0.058f + m, 0.06f + m) }, 10, false, false);

            var fore = new[] { R(0.0f, 0.039f + m * 0.5f, 0.04f + m * 0.5f), R(-0.07f, 0.04f + m * 0.5f, 0.041f + m * 0.5f), R(-0.23f, 0.028f, 0.03f), R(-0.26f, 0.026f, 0.028f) };
            On(el, longSleeves ? topM : skinM).Sphere(Vector3.zero, Vector3.one * (0.04f + m * 0.5f), 8, 6);
            On(el, skinM).Loft(fore, 10, false, false);
            if (longSleeves) On(el, topM).Loft(new[] { R(0.01f, 0.047f + m * 0.5f, 0.048f + m * 0.5f), R(-0.22f, 0.036f, 0.038f) }, 10, false, true);
            if (threeQuarter) On(el, topM).Loft(new[] { R(0.01f, 0.047f + m * 0.5f, 0.048f + m * 0.5f), R(-0.11f, 0.042f, 0.044f) }, 10, false, true);
            if (L.watch && side < 0) On(el, darkM).Loft(new[] { R(-0.205f, 0.031f, 0.033f), R(-0.225f, 0.03f, 0.032f) }, 10, false, false);

            // hand: palm, fingers, thumb (palm faces the body)
            var hb = On(hand, skinM);
            hb.Sphere(new Vector3(0, -0.045f, 0f), new Vector3(0.017f, 0.045f, 0.037f), 8, 6);
            hb.Sphere(new Vector3(-side * 0.004f, -0.098f, 0.008f), new Vector3(0.015f, 0.032f, 0.033f), 8, 6);
            hb.Sphere(new Vector3(-side * 0.01f, -0.035f, 0.036f), new Vector3(0.012f, 0.026f, 0.012f), 6, 5);
        }

        // ---- neck and head ----
        Vector3 hr = new Vector3(0.083f, 0.113f, 0.1f);
        Vector3 hc = new Vector3(0, 0.13f, 0.008f);
        On(head, skinM).Loft(new[] { R(-0.03f, 0.056f, 0.054f), R(0.09f, 0.05f, 0.048f, 0.004f) }, 10, false, false);

        float jaw = L.jaw;
        System.Func<Vector3, Vector3> deform = d =>
        {
            Vector3 q = d;
            if (d.y < -0.1f)
            {
                float t = Mathf.Clamp01((-d.y - 0.1f) / 0.9f);
                q.x *= 1f - t * (0.42f - jaw * 0.2f);
                q.z *= 1f - t * 0.12f;
                if (d.z > 0.3f && d.y < -0.5f) q.z += 0.05f + jaw * 0.03f;
            }
            if (d.z < 0f) q.z *= 1.07f;
            if (d.y > 0.45f && d.z > 0f) q.z *= 0.96f;
            return q;
        };

        var face = new ProcTex.FaceParams
        {
            skin = L.skin,
            lips = Color.Lerp(L.skin * 0.7f, new Color(0.55f, 0.2f, 0.2f), fem ? 0.55f : 0.25f),
            iris = new Color(0.16f, 0.09f, 0.05f),
            brow = Color.Lerp(L.hairColor, L.skin * 0.4f, 0.2f),
            browThickness = L.brows * (fem ? 0.4f : 1f),
            stubble = fem || L.child ? 0f : (L.facialHair == FacialHair.Stubble ? 1f : L.facialHair == FacialHair.None ? 0.15f : 0.6f),
            age = L.age,
            female = fem,
            bindi = L.bindi,
            kohl = fem
        };
        Material faceM = Mats.Get(ProcTex.FaceTexture(face, hr), Color.white, 1f, 0.32f);
        On(head, faceM).Sphere(hc, hr, 20, 16, deform);

        float front = hc.z + hr.z;
        On(head, skinM).Sphere(new Vector3(0, hc.y - 0.016f, front - 0.012f), new Vector3(0.01f + L.nose * 0.005f, 0.024f, 0.016f), 8, 6);
        On(head, skinM).Sphere(new Vector3(0, hc.y - 0.033f, front - 0.004f), new Vector3(0.011f + L.nose * 0.004f, 0.01f, 0.01f), 8, 6);
        On(head, skinM).Sphere(new Vector3(-hr.x + 0.004f, hc.y - 0.004f, hc.z - 0.008f), new Vector3(0.009f, 0.027f, 0.017f), 6, 6);
        On(head, skinM).Sphere(new Vector3(hr.x - 0.004f, hc.y - 0.004f, hc.z - 0.008f), new Vector3(0.009f, 0.027f, 0.017f), 6, 6);

        BuildHair(L, hairM, hc, hr, deform);

        if (!fem && !L.child)
        {
            if (L.facialHair == FacialHair.Mustache || L.facialHair == FacialHair.Beard || L.facialHair == FacialHair.FullBeard)
                On(head, hairM).Sphere(new Vector3(0, hc.y - 0.036f, front - 0.012f), new Vector3(0.024f, 0.0065f, 0.012f), 8, 6);
            if (L.facialHair == FacialHair.Beard || L.facialHair == FacialHair.FullBeard)
            {
                bool full = L.facialHair == FacialHair.FullBeard;
                On(head, hairM).Sphere(hc, hr * (full ? 1.07f : 1.035f), 18, 14, deform,
                    d => d.y < (full ? 0.02f : -0.15f) && d.z > (full ? -0.5f : -0.3f) && !(Mathf.Abs(d.x) < 0.3f && d.y > -0.52f && d.y < -0.25f && d.z > 0.7f));
            }
        }

        switch (L.headwear)
        {
            case Headwear.Cap:
                On(head, accentM).Sphere(hc, hr * 1.1f, 16, 12, null, d => d.y > 0.22f);
                On(head, accentM).Sphere(new Vector3(0, hc.y + 0.05f, front + 0.04f), new Vector3(0.075f, 0.008f, 0.06f), 10, 6);
                break;
            case Headwear.Bandana:
                On(head, accentM).Sphere(hc, hr * 1.08f, 16, 12, null, d => d.y > 0.2f && d.y < 0.62f);
                On(head, accentM).Sphere(new Vector3(0, hc.y + 0.04f, hc.z - hr.z - 0.01f), new Vector3(0.025f, 0.02f, 0.02f), 6, 5);
                On(head, accentM).Box(new Vector3(0.012f, hc.y - 0.01f, hc.z - hr.z - 0.015f), new Vector3(0.03f, 0.08f, 0.006f), Quaternion.Euler(10, 0, 12));
                break;
            case Headwear.Headwrap:
                On(head, accentM).Sphere(hc, hr * 1.15f, 16, 12, d => d * (1f + 0.03f * Mathf.Sin(d.y * 26f + d.x * 8f)), d => d.y > 0.12f);
                break;
            case Headwear.Hood:
            {
                // Hood up: a loose shell around the head, open at the face, falling onto the shoulders.
                var hoodM = Mats.Get(ProcTex.FabricTexture(ProcTex.Fabric.Plain, Color.white, Color.white), L.topColor * 1.15f, 3f, 0.12f);
                On(head, hoodM).Sphere(hc + new Vector3(0, 0.012f, -0.012f), hr * 1.24f, 18, 14, d => d * (1f + 0.04f * Mathf.Max(0f, -d.y)),
                    d => !(d.z > 0.45f && d.y < 0.55f && Mathf.Abs(d.x) < 0.78f));
                On(spine, hoodM).Sphere(new Vector3(0, 0.47f, -0.05f), new Vector3(0.16f, 0.07f, 0.12f), 14, 8, null, d => d.y > -0.2f);
                break;
            }
            case Headwear.HardHat:
                var hat = Mats.Get(null, new Color(0.95f, 0.75f, 0.1f), 1f, 0.6f);
                On(head, hat).Sphere(hc + Vector3.up * 0.01f, hr * 1.16f, 16, 12, null, d => d.y > 0.15f);
                On(head, hat).Cylinder(new Vector3(0, hc.y + 0.03f, hc.z), 0.125f, 0.008f, 16);
                break;
        }

        if (L.mask)
        {
            var maskM = Mats.Get(ProcTex.FabricTexture(ProcTex.Fabric.Plain, Color.white, Color.white), new Color(0.05f, 0.05f, 0.06f), 3f, 0.1f);
            On(head, maskM).Sphere(hc, hr * 1.045f, 18, 14, deform, d => d.y < -0.02f && d.y > -0.95f && d.z > -0.15f);
        }

        if (L.sunglasses)
        {
            var g = On(head, Mats.Get(null, new Color(0.02f, 0.02f, 0.03f), 1f, 0.95f));
            g.Sphere(new Vector3(-0.031f, hc.y + 0.012f, front - 0.003f), new Vector3(0.022f, 0.014f, 0.006f), 10, 6);
            g.Sphere(new Vector3(0.031f, hc.y + 0.012f, front - 0.003f), new Vector3(0.022f, 0.014f, 0.006f), 10, 6);
            g.Box(new Vector3(0, hc.y + 0.02f, front - 0.001f), new Vector3(0.11f, 0.005f, 0.006f));
            g.Box(new Vector3(-hr.x + 0.004f, hc.y + 0.016f, hc.z + 0.04f), new Vector3(0.005f, 0.005f, 0.09f));
            g.Box(new Vector3(hr.x - 0.004f, hc.y + 0.016f, hc.z + 0.04f), new Vector3(0.005f, 0.005f, 0.09f));
        }

        // ---- extras on the torso ----
        if (L.top == TopKind.SareeBlouse)
        {
            On(spine, bottomM).Box(new Vector3(0.01f, 0.2f, chestZ + 0.016f), new Vector3(0.14f, 0.62f, 0.012f), Quaternion.Euler(0, 0, -32f));
            On(spine, bottomM).Box(new Vector3(-0.13f, 0.445f, 0f), new Vector3(0.12f, 0.02f, 0.26f));
            On(spine, bottomM).Box(new Vector3(-0.1f, 0.2f, -chestZ - 0.012f), new Vector3(0.15f, 0.55f, 0.012f), Quaternion.Euler(0, 0, 6f));
        }
        if (L.dupatta)
        {
            On(spine, accentM).Box(new Vector3(-0.065f, 0.37f, chestZ + 0.006f), new Vector3(0.07f, 0.22f, 0.01f), Quaternion.Euler(0, 0, -28f));
            On(spine, accentM).Box(new Vector3(0.065f, 0.37f, chestZ + 0.006f), new Vector3(0.07f, 0.22f, 0.01f), Quaternion.Euler(0, 0, 28f));
            On(spine, accentM).Box(new Vector3(-0.13f, 0.22f, -chestZ - 0.012f), new Vector3(0.08f, 0.5f, 0.01f));
            On(spine, accentM).Box(new Vector3(0.13f, 0.22f, -chestZ - 0.012f), new Vector3(0.08f, 0.5f, 0.01f));
        }
        if (L.gamcha)
        {
            var gm = FabricMat(ProcTex.Fabric.Checks, new Color(0.8f, 0.15f, 0.12f), new Color(0.95f, 0.93f, 0.88f), 0.1f);
            On(spine, gm).Box(new Vector3(0.14f, 0.445f, 0f), new Vector3(0.1f, 0.022f, 0.27f));
            On(spine, gm).Box(new Vector3(0.14f, 0.33f, chestZ + 0.008f), new Vector3(0.09f, 0.22f, 0.01f));
            On(spine, gm).Box(new Vector3(0.14f, 0.3f, -chestZ - 0.01f), new Vector3(0.09f, 0.28f, 0.01f));
        }
        if (L.chestRig)
        {
            On(spine, rigM).Box(new Vector3(0, 0.27f, chestZ + 0.018f), new Vector3(0.3f, 0.26f, 0.04f));
            for (int i = -1; i <= 1; i++)
                On(spine, rigM).Box(new Vector3(i * 0.085f, 0.23f, chestZ + 0.052f), new Vector3(0.07f, 0.11f, 0.035f));
            On(spine, rigM).Box(new Vector3(-0.1f, 0.43f, 0f), new Vector3(0.05f, 0.02f, 0.27f));
            On(spine, rigM).Box(new Vector3(0.1f, 0.43f, 0f), new Vector3(0.05f, 0.02f, 0.27f));
            On(spine, rigM).Box(new Vector3(0, 0.27f, -chestZ - 0.012f), new Vector3(0.28f, 0.24f, 0.02f));
        }
        if (L.goldChain)
        {
            var cb = On(spine, goldM);
            var saved = cb.Matrix;
            cb.Matrix = Matrix4x4.TRS(new Vector3(0, 0.43f, 0.035f), Quaternion.Euler(-62f, 0, 0), Vector3.one);
            cb.Torus(Vector3.zero, 0.072f, 0.005f, 20, 4);
            cb.Matrix = saved;
        }

        foreach (var kv in boneMeshes)
        {
            var go = new GameObject("Mesh");
            go.transform.SetParent(kv.Key, false);
            go.AddComponent<MeshFilter>().sharedMesh = kv.Value.b.ToMesh(kv.Key.name, false);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = kv.Value.mats.ToArray();
            renderers.Add(mr);
        }
        boneMeshes.Clear();
        lastPos = transform.position;
    }

    void BuildHair(CharacterLook L, Material hairM, Vector3 hc, Vector3 hr, System.Func<Vector3, Vector3> deform)
    {
        if (L.headwear == Headwear.Headwrap || L.headwear == Headwear.HardHat) return;
        System.Func<Vector3, bool> cut = d => d.y > Mathf.Lerp(-0.3f, 0.45f, (d.z + 1f) * 0.5f);
        switch (L.hair)
        {
            case HairStyle.Buzz: On(head, hairM).Sphere(hc, hr * 1.025f, 18, 14, deform, cut); break;
            case HairStyle.Short: On(head, hairM).Sphere(hc, hr * 1.06f, 18, 14, deform, cut); break;
            case HairStyle.SidePart:
                On(head, hairM).Sphere(hc, hr * 1.075f, 18, 14, d => { var q = deform(d); if (d.x > 0f && d.y > 0.3f) q.y *= 1.04f; return q; }, cut);
                break;
            case HairStyle.Curly:
                On(head, hairM).Sphere(hc, hr * 1.12f, 18, 14, d => deform(d) * (1f + 0.035f * Mathf.Sin(d.x * 21f) * Mathf.Sin(d.y * 19f) * Mathf.Sin(d.z * 23f)), cut);
                break;
            case HairStyle.Balding:
                On(head, hairM).Sphere(hc, hr * 1.04f, 18, 14, deform, d => d.y > -0.25f && d.y < 0.3f && d.z < 0.15f);
                break;
            case HairStyle.Long:
                On(head, hairM).Sphere(hc, hr * 1.07f, 18, 14, deform, d => d.y > Mathf.Lerp(-0.85f, 0.5f, (d.z + 1f) * 0.5f));
                if (L.jaw > 0.5f)
                    On(head, hairM).Sphere(new Vector3(0, hc.y + 0.01f, hc.z - hr.z - 0.03f), new Vector3(0.045f, 0.04f, 0.04f), 10, 8);
                else
                    On(head, hairM).Loft(new[] { R(0.06f, 0.028f, 0.024f, -0.1f), R(-0.12f, 0.022f, 0.02f, -0.12f), R(-0.32f, 0.012f, 0.012f, -0.13f) }, 8, true, true);
                break;
        }
    }

    static MeshBuilder.Ring[] Grow(MeshBuilder.Ring[] rings, float by)
    {
        var r = new MeshBuilder.Ring[rings.Length];
        for (int i = 0; i < rings.Length; i++) r[i] = new MeshBuilder.Ring(rings[i].c, rings[i].rx + by, rings[i].rz + by);
        return r;
    }

    // A strip on the front of a lofted shape between angles [-half, half] (or two bands from 'inner' to 'half').
    static void FrontStrip(MeshBuilder b, MeshBuilder.Ring[] rings, float halfDeg, float radiusScale, int from, int to, float innerDeg = -1f)
    {
        void Strip(float a0, float a1)
        {
            const int steps = 3;
            for (int k = from; k < to; k++)
                for (int i = 0; i < steps; i++)
                {
                    float t0 = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad, t1 = Mathf.Lerp(a0, a1, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                    Vector3 P(MeshBuilder.Ring r, float th) => r.c + new Vector3(Mathf.Sin(th) * r.rx, 0, Mathf.Cos(th) * r.rz) * radiusScale;
                    Vector3 N(float th) => new Vector3(Mathf.Sin(th), 0, Mathf.Cos(th));
                    int a = b.Vert(P(rings[k], t0), N(t0), new Vector2(t0, rings[k].c.y));
                    int bb = b.Vert(P(rings[k + 1], t0), N(t0), new Vector2(t0, rings[k + 1].c.y));
                    int c = b.Vert(P(rings[k + 1], t1), N(t1), new Vector2(t1, rings[k + 1].c.y));
                    int d = b.Vert(P(rings[k], t1), N(t1), new Vector2(t1, rings[k].c.y));
                    b.Tri(a, c, bb); b.Tri(a, d, c);
                }
        }
        if (innerDeg < 0f) Strip(-halfDeg, halfDeg);
        else { Strip(-halfDeg, -innerDeg); Strip(innerDeg, halfDeg); }
    }

    static Material FabricMat(ProcTex.Fabric kind, Color a, Color b, float smooth, float tiling = 3f)
    {
        bool tinted = kind == ProcTex.Fabric.Plain || kind == ProcTex.Fabric.Rib || kind == ProcTex.Fabric.Leather || kind == ProcTex.Fabric.Skin;
        return Mats.Get(ProcTex.FabricTexture(kind, a, b), tinted ? a : Color.white, tiling, smooth);
    }

    static Transform Joint(string name, Transform parent, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    public void SetVisible(bool visible)
    {
        if (rig != null) rig.gameObject.SetActive(visible);
        if (weaponHolder != null) weaponHolder.gameObject.SetActive(visible);
    }

    // ---------------- artist-made people (Mixamo) ----------------

    bool human, dead;
    Animator anim;
    Transform humanChest;
    static readonly int SpeedId = Animator.StringToHash("Speed"), ForwardId = Animator.StringToHash("Forward"),
        StrafeId = Animator.StringToHash("Strafe"), ArmedId = Animator.StringToHash("Armed"),
        ReloadId = Animator.StringToHash("Reload"), HitId = Animator.StringToHash("Hit"), DeadId = Animator.StringToHash("Dead");

    bool BuildHuman(HumanLibrary lib)
    {
        var prefab = lib.Pick(look, look.seed);
        if (prefab == null) return false;
        var model = Instantiate(prefab, transform);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        if (anim.avatar == null || !anim.avatar.isHuman) { Destroy(model); return false; }
        anim.runtimeAnimatorController = lib.controller;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        // Scale to this person's height (Mixamo models are about 1.8 m).
        float targetHeight = 1.75f * look.height * (look.child ? 0.72f : 1f);
        var headBone = anim.GetBoneTransform(HumanBodyBones.Head);
        float modelHeight = headBone != null ? (headBone.position.y - model.transform.position.y) + 0.12f : 1.8f;
        model.transform.localScale = Vector3.one * (targetHeight / Mathf.Max(0.5f, modelHeight));

        rig = model.transform;
        head = headBone;
        handR = anim.GetBoneTransform(HumanBodyBones.RightHand);
        humanChest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            renderers.Add(r);
            if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = false; skinned.Add(smr); }
        }
        if (look.gang) AddGangMarkers();
        human = true;
        lastPos = transform.position;
        return true;
    }

    readonly List<SkinnedMeshRenderer> skinned = new List<SkinnedMeshRenderer>();

    // Red bandana and armbands so gang members can be told apart from civilians at a glance.
    void AddGangMarkers()
    {
        var red = Mats.Get(null, look.accent, 1f, 0.25f, 0f, Color.black);
        var headB = anim.GetBoneTransform(HumanBodyBones.Head);
        if (headB != null)
        {
            var b = new MeshBuilder();
            b.Matrix = Matrix4x4.TRS(new Vector3(0, 0.1f, 0.01f), Quaternion.Euler(-8f, 0, 0), Vector3.one);
            b.Cylinder(Vector3.zero, 0.098f, 0.05f, 18, 0.094f, false, 0.105f);
            b.Matrix = Matrix4x4.identity;
            b.Box(new Vector3(0, 0.1f, -0.11f), new Vector3(0.03f, 0.03f, 0.03f));
            b.Box(new Vector3(0.02f, 0.06f, -0.13f), new Vector3(0.04f, 0.08f, 0.01f), Quaternion.Euler(20f, 0, 15f));
            AttachMarker(headB, b, red, Vector3.zero, Quaternion.identity);
        }
        foreach (var bone in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
        {
            var arm = anim.GetBoneTransform(bone);
            var elbow = anim.GetBoneTransform(bone == HumanBodyBones.LeftUpperArm ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            if (arm == null || elbow == null) continue;
            var b = new MeshBuilder();
            Vector3 along = arm.InverseTransformPoint(elbow.position); // in the bone's own units
            b.Cylinder(new Vector3(0, -0.03f, 0), 0.058f, 0.06f, 14, 0.056f, false);
            AttachMarker(arm, b, red, along * 0.35f, Quaternion.FromToRotation(Vector3.up, along.normalized));
        }
    }

    void AttachMarker(Transform bone, MeshBuilder b, Material m, Vector3 localPos, Quaternion localRot)
    {
        var go = new GameObject("GangMarker");
        go.transform.SetParent(bone, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        // Bone scales differ per model; keep the marker in metres.
        float s = bone.lossyScale.x;
        go.transform.localScale = Vector3.one / Mathf.Max(0.0001f, s) * (rig != null ? rig.localScale.x : 1f);
        go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Marker", false);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        renderers.Add(mr);
    }

    // Plays the death animation if this person has one. Returns false for procedural bodies.
    public bool PlayDeath()
    {
        if (!human || anim == null) return false;
        dead = true;
        anim.SetBool(DeadId, true);
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return true;
    }

    void LateUpdateHuman(float speed, Vector3 delta)
    {
        if (anim == null) return;
        Vector3 local = transform.InverseTransformDirection(delta / Mathf.Max(Time.deltaTime, 0.0001f));
        anim.SetFloat(SpeedId, smoothSpeed, 0.1f, Time.deltaTime);
        anim.SetFloat(ForwardId, local.z, 0.12f, Time.deltaTime);
        anim.SetFloat(StrafeId, local.x, 0.12f, Time.deltaTime);
        anim.SetInteger(ArmedId, !armed ? 0 : hold == WeaponHold.Pistol ? 2 : 1);
        anim.SetBool(ReloadId, activeGun != null && activeGun.IsReloading);
        if (flinch >= 0.99f) anim.SetTrigger(HitId);
        flinch = Mathf.MoveTowards(flinch, 0f, Time.deltaTime * 4f);
        if (dead) return;

        // Lean the chest up or down to where the gun is aiming.
        if (armed && humanChest != null)
        {
            float pitch = Mathf.Clamp(aimPitch, -60f, 60f);
            humanChest.rotation = Quaternion.AngleAxis(pitch * 0.8f, transform.right) * humanChest.rotation;
        }
        if (armed && weaponHolder != null && handR != null)
        {
            float h = Mathf.Max(0.5f, look.height);
            float pitch = Mathf.Clamp(aimPitch, -60f, 60f);
            Quaternion aimRot = transform.rotation * Quaternion.Euler(pitch, 0, 0);
            if (activeGun != null && activeGun.IsReloading) aimRot *= Quaternion.Euler(22f, 0, -25f);
            weaponHolder.rotation = aimRot;
            weaponHolder.position = handR.position + aimRot * new Vector3(-0.02f, 0.03f, 0.04f) * h;
        }
    }

    // ---------------- animation ----------------

    public const int CharacterRenderLayer = 12; // the camera stops drawing these beyond a set distance
    bool layered;

    void LateUpdate()
    {
        if (built && !layered)
        {
            layered = true;
            if (!IsPlayer) foreach (var r in renderers) if (r != null) r.gameObject.layer = CharacterRenderLayer;
        }
        if (!built || Time.deltaTime <= 0f) return;

        // Level of detail: every 0.3 s decide whether this person casts a shadow and animates.
        if (!IsPlayer && Time.time >= lodCheck)
        {
            lodCheck = Time.time + 0.3f + (GetHashCode() & 7) * 0.01f;
            if (camT == null && Camera.main != null) camT = Camera.main.transform;
            float d = camT != null ? Vector3.Distance(camT.position, transform.position) : 0f;
            bool wantShadows = d < GraphicsQuality.CharacterShadowDistance;
            if (wantShadows != shadowsOn)
            {
                shadowsOn = wantShadows;
                var mode = shadowsOn ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var r in renderers) if (r != null) r.shadowCastingMode = mode;
            }
            bool seen = false;
            foreach (var r in renderers) if (r != null && r.isVisible) { seen = true; break; }
            nearCamera = d < 12f || (seen && d < GraphicsQuality.CharacterAnimDistance);
        }
        if (!nearCamera && !human) { lastPos = transform.position; return; }

        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        delta.y = 0f;
        float speed = delta.magnitude / Time.deltaTime;
        if (speed > 20f) { speed = 0f; delta = Vector3.zero; } // teleport or respawn
        smoothSpeed = Mathf.Lerp(smoothSpeed, speed, 10f * Time.deltaTime);
        if (human) { LateUpdateHuman(speed, delta); return; }

        float h = Mathf.Max(0.5f, look.height);
        float run = Mathf.Clamp01((smoothSpeed / h - 2.5f) / 3f);
        float move = Mathf.Clamp01(smoothSpeed / 1.5f);
        phase += delta.magnitude / h * (Mathf.PI * 2f / Mathf.Lerp(1.35f, 2.1f, run));
        if (move < 0.05f) phase = Mathf.Lerp(phase, Mathf.Round(phase / Mathf.PI) * Mathf.PI, 5f * Time.deltaTime);

        float s = Mathf.Sin(phase);
        float legAmp = Mathf.Lerp(0f, Mathf.Lerp(30f, 46f, run), move);
        if (look.bottom == BottomKind.Lungi || look.bottom == BottomKind.Saree) legAmp *= 0.75f;

        hipL.localRotation = Quaternion.Euler(-s * legAmp, 0, -1.5f);
        hipR.localRotation = Quaternion.Euler(s * legAmp, 0, 1.5f);
        kneeL.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(phase + 1.2f)) * legAmp * 1.4f, 0, 0);
        kneeR.localRotation = Quaternion.Euler(Mathf.Max(0f, -Mathf.Sin(phase + 1.2f)) * legAmp * 1.4f, 0, 0);

        float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.04f * move;
        float idSeed = (GetHashCode() & 255) * 0.1f;
        float breathe = Mathf.Sin(Time.time * 1.6f + idSeed) * 0.005f;
        hips.localPosition = new Vector3(0, 0.92f - 0.03f * move + bob + breathe, 0);
        hips.localRotation = Quaternion.Euler(0, s * 7f * move, s * 2f * move);

        flinch = Mathf.MoveTowards(flinch, 0f, Time.deltaTime * 4f);
        float f = flinch * flinch;
        spine.localRotation = Quaternion.Euler(Mathf.Lerp(3f, 13f, run) * move - f * 14f, -s * 5f * move + f * 18f * flinchSide, f * 6f * flinchSide);

        bool reloading = activeGun != null && activeGun.IsReloading;
        if (armed)
        {
            float pitch = Mathf.Clamp(aimPitch, -60f, 60f);
            float sway = Mathf.Sin(Time.time * 1.3f + idSeed) * 1.2f + s * 2.5f * move;
            if (hold == WeaponHold.Pistol)
            {
                shoulderR.localRotation = Quaternion.Euler(-84f + pitch + sway, -14f, 0);
                elbowR.localRotation = Quaternion.Euler(-6f, 0, 0);
                shoulderL.localRotation = Quaternion.Euler(-78f + pitch + sway, 32f, 0);
                elbowL.localRotation = Quaternion.Euler(-24f, 0, 0);
            }
            else
            {
                shoulderR.localRotation = Quaternion.Euler(-70f + pitch + sway, -22f, -12f);
                elbowR.localRotation = Quaternion.Euler(-48f, 0, 0);
                shoulderL.localRotation = Quaternion.Euler(-72f + pitch + sway, 34f, 0);
                elbowL.localRotation = Quaternion.Euler(-30f, 0, 0);
            }
            if (reloading)
            {
                shoulderL.localRotation = Quaternion.Euler(-35f, 28f, 0);
                elbowL.localRotation = Quaternion.Euler(-75f + Mathf.Sin(Time.time * 9f) * 10f, 0, 0);
            }
            head.localRotation = Quaternion.Euler(pitch * 0.5f - f * 10f, 0, 0);

            if (weaponHolder != null)
            {
                weaponHolder.position = handR.position + handR.rotation * new Vector3(0f, -0.05f, 0f) * h;
                Quaternion aim = transform.rotation * Quaternion.Euler(pitch - f * 12f, 0, 0);
                if (reloading) aim *= Quaternion.Euler(22f, 0, -25f);
                weaponHolder.rotation = aim;
            }
        }
        else
        {
            float armAmp = legAmp * 0.8f;
            shoulderL.localRotation = Quaternion.Euler(s * armAmp - f * 20f, 0, -5f);
            shoulderR.localRotation = Quaternion.Euler(-s * armAmp - f * 20f, 0, 5f);
            elbowL.localRotation = Quaternion.Euler(-12f - 25f * run, 0, 0);
            elbowR.localRotation = Quaternion.Euler(-12f - 25f * run, 0, 0);
            head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 0.4f + idSeed) * 4f, Mathf.Sin(Time.time * 0.23f + idSeed) * 12f * (1f - move), 0);
        }
    }
}
