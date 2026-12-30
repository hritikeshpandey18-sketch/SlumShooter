using UnityEngine;

// The artist-made people (Mixamo characters + motion-captured animations) the game uses
// when they have been set up (menu SlumShooter > Set up Mixamo characters). Lives in
// Resources so CharacterRig can find it at runtime. If it is missing or empty, characters
// fall back to the procedural bodies.
[CreateAssetMenu(menuName = "SlumShooter/Human Library")]
public class HumanLibrary : ScriptableObject
{
    public GameObject[] models;
    public bool[] female;
    public RuntimeAnimatorController controller;

    static HumanLibrary cached;
    static bool looked;

    public static HumanLibrary Instance
    {
        get
        {
            if (!looked) { cached = Resources.Load<HumanLibrary>("HumanLibrary"); looked = true; }
            return cached;
        }
    }

    public bool Ready => models != null && models.Length > 0 && controller != null;

    // A model for this person: women get female models when there are any, and the same look
    // always gets the same model.
    public GameObject Pick(CharacterLook look, int seed)
    {
        int count = models.Length, fem = 0;
        for (int i = 0; i < count; i++) if (female != null && i < female.Length && female[i]) fem++;
        bool wantFemale = look.female && fem > 0;
        bool wantMale = !look.female && fem < count;
        int pool = wantFemale ? fem : wantMale ? count - fem : count;
        int k = Mathf.Abs(seed) % Mathf.Max(1, pool);
        for (int i = 0; i < count; i++)
        {
            bool isF = female != null && i < female.Length && female[i];
            if (wantFemale && !isF) continue;
            if (wantMale && isF) continue;
            if (k-- == 0) return models[i];
        }
        return models[Mathf.Abs(seed) % count];
    }
}
