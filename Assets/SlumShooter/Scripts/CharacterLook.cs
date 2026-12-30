using System;
using UnityEngine;

public enum HairStyle { Bald, Buzz, Short, SidePart, Curly, Long, Balding }
public enum FacialHair { None, Stubble, Mustache, Beard, FullBeard }
public enum Headwear { None, Cap, Bandana, Headwrap, HardHat, Hood }
public enum TopKind { TShirt, Shirt, LongShirt, Vest, Kurta, Jacket, LeatherJacket, Kameez, SareeBlouse, Hoodie }
public enum BottomKind { Trousers, Jeans, Cargo, Lungi, Salwar, Saree, Shorts }
public enum Footwear { Chappal, Sneakers, Boots, Barefoot, Shoes }
public enum EnemyKind { Thug, Runner, Gunman, Bruiser, Marksman, Enforcer }

// Everything that makes one person look different: body, face, hair and outfit.
[Serializable]
public class CharacterLook
{
    [Header("Body")]
    public float height = 1f;          // 1 = about 1.75 m
    [Range(0, 1)] public float build = 0.4f;   // 0 thin, 1 heavy
    [Range(0, 1)] public float age = 0.3f;
    public bool female;
    public bool child;
    public Color skin = new Color(0.55f, 0.36f, 0.24f);

    [Header("Face")]
    public Color hairColor = new Color(0.06f, 0.05f, 0.05f);
    public HairStyle hair = HairStyle.Short;
    public FacialHair facialHair = FacialHair.None;
    [Range(0, 1)] public float jaw = 0.5f, nose = 0.5f, brows = 0.5f;
    public bool sunglasses, bindi, mask;   // mask: cloth over nose and mouth
    public Headwear headwear = Headwear.None;

    [Header("Outfit")]
    public TopKind top = TopKind.Shirt;
    public ProcTex.Fabric topFabric = ProcTex.Fabric.Plain;
    public Color topColor = new Color(0.8f, 0.75f, 0.6f), topColor2 = Color.white;
    public BottomKind bottom = BottomKind.Trousers;
    public ProcTex.Fabric bottomFabric = ProcTex.Fabric.Plain;
    public Color bottomColor = new Color(0.25f, 0.27f, 0.3f), bottomColor2 = Color.white;
    public Footwear shoes = Footwear.Chappal;
    public Color shoeColor = new Color(0.15f, 0.12f, 0.1f);
    public Color accent = new Color(0.75f, 0.1f, 0.1f);   // bandana, scarf, armband, dupatta

    [Header("Extras")]
    public bool goldChain, gamcha, chestRig, armband, belt = true, watch, dupatta;
    public bool gang;   // gang member: always shows red markers
    public int seed;    // picks which artist-made model this person uses

    // ---------------- palettes ----------------

    static readonly Color[] Skins =
    {
        new Color(0.62f, 0.43f, 0.3f), new Color(0.55f, 0.36f, 0.24f), new Color(0.48f, 0.31f, 0.2f),
        new Color(0.42f, 0.27f, 0.17f), new Color(0.35f, 0.22f, 0.14f), new Color(0.68f, 0.5f, 0.36f)
    };
    static readonly Color[] ShirtColors =
    {
        new Color(0.9f, 0.88f, 0.82f), new Color(0.55f, 0.7f, 0.85f), new Color(0.85f, 0.6f, 0.4f), new Color(0.35f, 0.45f, 0.6f),
        new Color(0.75f, 0.3f, 0.3f), new Color(0.4f, 0.55f, 0.4f), new Color(0.95f, 0.8f, 0.3f), new Color(0.6f, 0.4f, 0.65f),
        new Color(0.3f, 0.3f, 0.32f), new Color(0.8f, 0.75f, 0.6f), new Color(0.2f, 0.5f, 0.55f)
    };
    static readonly Color[] TrouserColors =
    {
        new Color(0.2f, 0.22f, 0.28f), new Color(0.3f, 0.27f, 0.22f), new Color(0.15f, 0.15f, 0.16f), new Color(0.55f, 0.5f, 0.42f),
        new Color(0.85f, 0.83f, 0.78f), new Color(0.35f, 0.33f, 0.3f)
    };
    static readonly Color[] SareeColors =
    {
        new Color(0.85f, 0.15f, 0.35f), new Color(0.95f, 0.55f, 0.1f), new Color(0.2f, 0.4f, 0.75f), new Color(0.15f, 0.55f, 0.35f),
        new Color(0.65f, 0.15f, 0.55f), new Color(0.95f, 0.8f, 0.15f), new Color(0.8f, 0.2f, 0.15f), new Color(0.1f, 0.55f, 0.6f)
    };
    static readonly Color[] HairColors = { new Color(0.05f, 0.04f, 0.04f), new Color(0.1f, 0.07f, 0.05f), new Color(0.16f, 0.1f, 0.06f) };
    static readonly Color GangRed = new Color(0.72f, 0.06f, 0.07f);

    static T Pick<T>(System.Random r, params T[] items) => items[r.Next(items.Length)];
    static float F(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
    static bool P(System.Random r, double p) => r.NextDouble() < p;

    void RandomFace(System.Random r)
    {
        skin = Pick(r, Skins);
        hairColor = Pick(r, HairColors);
        jaw = F(r, 0.2f, 0.9f);
        nose = F(r, 0.2f, 0.9f);
        brows = F(r, 0.2f, 0.9f);
        if (age > 0.65f) hairColor = Color.Lerp(hairColor, new Color(0.75f, 0.74f, 0.72f), F(r, 0.4f, 0.9f));
    }

    // ---------------- presets ----------------

    public static CharacterLook RandomCivilian(System.Random r, bool child = false)
    {
        var l = new CharacterLook { child = child, female = P(r, 0.45), age = child ? 0f : F(r, 0.1f, 0.9f), build = F(r, 0.1f, 0.8f), seed = r.Next() };
        l.RandomFace(r);
        l.height = child ? F(r, 0.6f, 0.72f) : (l.female ? F(r, 0.88f, 0.96f) : F(r, 0.94f, 1.04f));
        l.shoes = Pick(r, Footwear.Chappal, Footwear.Chappal, Footwear.Sneakers, Footwear.Barefoot, Footwear.Shoes);
        l.shoeColor = Pick(r, new Color(0.15f, 0.12f, 0.1f), new Color(0.35f, 0.22f, 0.12f), new Color(0.2f, 0.3f, 0.5f), new Color(0.8f, 0.78f, 0.72f));

        if (l.female)
        {
            l.hair = HairStyle.Long;
            l.bindi = !child && P(r, 0.6);
            l.belt = false;
            if (!child && P(r, 0.5))
            {
                l.top = TopKind.SareeBlouse; l.bottom = BottomKind.Saree;
                l.bottomColor = Pick(r, SareeColors); l.bottomColor2 = Color.Lerp(l.bottomColor, new Color(1f, 0.85f, 0.3f), 0.7f);
                l.bottomFabric = Pick(r, ProcTex.Fabric.Plain, ProcTex.Fabric.Dots, ProcTex.Fabric.StripesH);
                l.topColor = Color.Lerp(l.bottomColor, Color.black, F(r, 0.1f, 0.4f));
                l.accent = l.bottomColor;
            }
            else
            {
                l.top = TopKind.Kameez; l.bottom = BottomKind.Salwar;
                l.topColor = Pick(r, SareeColors); l.topColor2 = Pick(r, ShirtColors);
                l.topFabric = Pick(r, ProcTex.Fabric.Plain, ProcTex.Fabric.Dots, ProcTex.Fabric.Dots);
                l.bottomColor = Pick(r, new Color(0.92f, 0.9f, 0.85f), l.topColor2, Color.Lerp(l.topColor, Color.white, 0.5f));
                l.dupatta = !child && P(r, 0.7);
                l.accent = Pick(r, SareeColors);
            }
            return l;
        }

        l.hair = l.age > 0.7f ? Pick(r, HairStyle.Balding, HairStyle.Short, HairStyle.Bald) : Pick(r, HairStyle.Short, HairStyle.SidePart, HairStyle.Curly, HairStyle.Buzz);
        l.facialHair = child ? FacialHair.None : Pick(r, FacialHair.None, FacialHair.Stubble, FacialHair.Mustache, FacialHair.Mustache, FacialHair.Beard);
        l.top = Pick(r, TopKind.Shirt, TopKind.Shirt, TopKind.TShirt, TopKind.LongShirt, TopKind.Vest, TopKind.Kurta);
        l.topColor = Pick(r, ShirtColors);
        l.topColor2 = Pick(r, ShirtColors);
        l.topFabric = l.top == TopKind.Vest ? ProcTex.Fabric.Rib : Pick(r, ProcTex.Fabric.Plain, ProcTex.Fabric.Plain, ProcTex.Fabric.StripesV, ProcTex.Fabric.Checks, ProcTex.Fabric.StripesH);
        if (l.top == TopKind.Vest) l.topColor = new Color(0.92f, 0.91f, 0.86f);
        l.bottom = l.age > 0.5f && P(r, 0.5) ? BottomKind.Lungi : Pick(r, BottomKind.Trousers, BottomKind.Jeans, BottomKind.Trousers, BottomKind.Lungi, BottomKind.Shorts);
        if (child) l.bottom = Pick(r, BottomKind.Shorts, BottomKind.Shorts, BottomKind.Trousers);
        l.bottomColor = Pick(r, TrouserColors);
        if (l.bottom == BottomKind.Jeans) { l.bottomFabric = ProcTex.Fabric.Denim; l.bottomColor = Pick(r, new Color(0.22f, 0.3f, 0.45f), new Color(0.3f, 0.38f, 0.5f), new Color(0.15f, 0.17f, 0.22f)); }
        if (l.bottom == BottomKind.Lungi)
        {
            l.bottomFabric = ProcTex.Fabric.Checks;
            l.bottomColor = Pick(r, new Color(0.2f, 0.35f, 0.6f), new Color(0.6f, 0.2f, 0.2f), new Color(0.25f, 0.45f, 0.3f), new Color(0.9f, 0.88f, 0.82f));
            l.bottomColor2 = Pick(r, ShirtColors);
            l.belt = false;
        }
        if (l.top == TopKind.Kurta) { l.belt = false; l.bottom = BottomKind.Trousers; l.bottomColor = new Color(0.9f, 0.88f, 0.84f); }
        l.gamcha = P(r, 0.15);
        l.watch = P(r, 0.3);
        if (!child && P(r, 0.12)) { l.headwear = Headwear.Cap; l.accent = Pick(r, ShirtColors); }
        return l;
    }

    public static CharacterLook Player() => new CharacterLook
    {
        height = 1.02f, build = 0.45f, age = 0.3f, skin = new Color(0.52f, 0.34f, 0.22f), seed = 7,
        hair = HairStyle.SidePart, hairColor = new Color(0.05f, 0.04f, 0.04f), facialHair = FacialHair.Stubble, jaw = 0.65f, nose = 0.5f, brows = 0.6f,
        top = TopKind.Jacket, topColor = new Color(0.33f, 0.36f, 0.24f), topColor2 = new Color(0.92f, 0.91f, 0.88f), topFabric = ProcTex.Fabric.Plain,
        bottom = BottomKind.Jeans, bottomFabric = ProcTex.Fabric.Denim, bottomColor = new Color(0.18f, 0.24f, 0.36f),
        shoes = Footwear.Sneakers, shoeColor = new Color(0.85f, 0.83f, 0.8f), watch = true, belt = true
    };

    // Gang members all wear something red (bandana, cap, armband or scarf) so you can tell them from residents.
    public static CharacterLook Enemy(EnemyKind kind, System.Random r)
    {
        var l = new CharacterLook { age = F(r, 0.2f, 0.55f), build = F(r, 0.3f, 0.6f), height = F(r, 0.96f, 1.05f), accent = GangRed, gang = true, seed = r.Next() };
        l.RandomFace(r);
        l.hair = Pick(r, HairStyle.Short, HairStyle.Buzz, HairStyle.SidePart, HairStyle.Curly);
        l.facialHair = Pick(r, FacialHair.Stubble, FacialHair.Mustache, FacialHair.Beard, FacialHair.None);
        switch (kind)
        {
            case EnemyKind.Thug:
                l.top = TopKind.Vest; l.topFabric = ProcTex.Fabric.Rib; l.topColor = new Color(0.88f, 0.86f, 0.8f);
                l.bottom = BottomKind.Lungi; l.bottomFabric = ProcTex.Fabric.Checks; l.bottomColor = Pick(r, new Color(0.2f, 0.3f, 0.55f), new Color(0.25f, 0.4f, 0.28f));
                l.bottomColor2 = new Color(0.85f, 0.8f, 0.7f); l.belt = false;
                l.headwear = Headwear.Bandana; l.shoes = Footwear.Chappal; l.build = F(r, 0.2f, 0.45f);
                l.facialHair = FacialHair.Mustache;
                break;
            case EnemyKind.Runner:
                l.top = TopKind.TShirt; l.topFabric = Pick(r, ProcTex.Fabric.StripesH, ProcTex.Fabric.Plain);
                l.topColor = Pick(r, new Color(0.15f, 0.15f, 0.17f), new Color(0.85f, 0.65f, 0.15f), new Color(0.2f, 0.45f, 0.7f)); l.topColor2 = new Color(0.9f, 0.9f, 0.88f);
                l.bottom = BottomKind.Jeans; l.bottomFabric = ProcTex.Fabric.Denim; l.bottomColor = new Color(0.25f, 0.33f, 0.5f);
                l.headwear = Headwear.Cap; l.sunglasses = P(r, 0.7); l.shoes = Footwear.Sneakers; l.shoeColor = new Color(0.9f, 0.9f, 0.88f);
                l.build = F(r, 0.15f, 0.35f);
                if (P(r, 0.4))
                {
                    // "The Fighter": black tank top, cargo pants, boots, long hair under a red headband.
                    l.female = true; l.facialHair = FacialHair.None; l.hair = HairStyle.Long; l.height = F(r, 0.93f, 0.98f);
                    l.top = TopKind.Vest; l.topFabric = ProcTex.Fabric.Plain; l.topColor = new Color(0.08f, 0.08f, 0.09f);
                    l.bottom = BottomKind.Cargo; l.bottomColor = new Color(0.24f, 0.22f, 0.18f); l.bottomFabric = ProcTex.Fabric.Plain;
                    l.headwear = Headwear.Bandana; l.sunglasses = false; l.shoes = Footwear.Boots; l.watch = true; l.armband = true;
                }
                break;
            case EnemyKind.Gunman:
                l.top = TopKind.TShirt; l.topColor = new Color(0.12f, 0.12f, 0.13f);
                l.bottom = BottomKind.Cargo; l.bottomColor = new Color(0.33f, 0.35f, 0.24f);
                l.bottomFabric = P(r, 0.4) ? ProcTex.Fabric.Camo : ProcTex.Fabric.Plain; l.bottomColor2 = new Color(0.22f, 0.24f, 0.16f);
                l.chestRig = true; l.armband = true; l.headwear = P(r, 0.5) ? Headwear.Headwrap : Headwear.None;
                l.shoes = Footwear.Boots; l.facialHair = Pick(r, FacialHair.Beard, FacialHair.FullBeard, FacialHair.Stubble);
                break;
            case EnemyKind.Bruiser:
                l.top = TopKind.LeatherJacket; l.topFabric = ProcTex.Fabric.Leather; l.topColor = new Color(0.25f, 0.15f, 0.1f);
                l.topColor2 = Pick(r, new Color(0.7f, 0.1f, 0.1f), new Color(0.15f, 0.15f, 0.15f));
                l.bottom = BottomKind.Jeans; l.bottomFabric = ProcTex.Fabric.Denim; l.bottomColor = new Color(0.12f, 0.13f, 0.17f);
                l.hair = HairStyle.Bald; l.facialHair = FacialHair.FullBeard; l.goldChain = true; l.armband = true;
                l.build = F(r, 0.8f, 1f); l.height = F(r, 1.04f, 1.1f); l.shoes = Footwear.Boots;
                break;
            case EnemyKind.Marksman:
                // "The Shadow": black hoodie with the hood up, face mask, black cargos, boots.
                l.top = TopKind.Hoodie; l.topColor = new Color(0.07f, 0.07f, 0.08f); l.topColor2 = new Color(0.12f, 0.12f, 0.13f);
                l.bottom = BottomKind.Cargo; l.bottomColor = new Color(0.1f, 0.1f, 0.11f);
                l.headwear = Headwear.Hood; l.mask = true; l.armband = true; l.shoes = Footwear.Boots; l.build = F(r, 0.2f, 0.4f);
                break;
            case EnemyKind.Enforcer:
                // "The Don": loud printed shirt, dark trousers, full beard, gold chain and watch.
                l.top = TopKind.Shirt; l.topFabric = ProcTex.Fabric.Floral; l.topColor = new Color(0.16f, 0.2f, 0.32f); l.topColor2 = new Color(0.85f, 0.35f, 0.2f);
                l.bottom = BottomKind.Trousers; l.bottomColor = new Color(0.1f, 0.1f, 0.11f);
                l.hair = HairStyle.SidePart; l.hairColor = new Color(0.03f, 0.03f, 0.03f); l.facialHair = FacialHair.FullBeard;
                l.sunglasses = false; l.goldChain = true; l.watch = true; l.armband = true;
                l.build = 0.85f; l.height = 1.18f; l.age = 0.5f; l.shoes = Footwear.Shoes; l.shoeColor = new Color(0.05f, 0.05f, 0.05f);
                break;
        }
        return l;
    }
}
