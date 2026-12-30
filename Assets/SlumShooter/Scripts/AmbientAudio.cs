using UnityEngine;

// Background city sound: a low traffic-and-crowd rumble, plus auto horns honking
// from random rickshaws around the map. All generated in code.
public class AmbientAudio : MonoBehaviour
{
    public float rumbleVolume = 0.12f;
    public Vector2 hornGap = new Vector2(5f, 14f);

    AudioSource rumble;
    AudioClip honk;
    Vehicle[] autos;
    float nextHonk;

    void Start()
    {
        rumble = gameObject.AddComponent<AudioSource>();
        rumble.clip = MakeRumble();
        rumble.loop = true;
        rumble.volume = rumbleVolume;
        rumble.spatialBlend = 0f;
        rumble.Play();

        honk = MakeHonk();
        autos = FindObjectsByType<Vehicle>();
        nextHonk = Time.time + Random.Range(hornGap.x, hornGap.y);
    }

    void Update()
    {
        if (Time.time < nextHonk || autos == null || autos.Length == 0) return;
        nextHonk = Time.time + Random.Range(hornGap.x, hornGap.y);
        var v = autos[Random.Range(0, autos.Length)];
        if (v == null) return;
        AudioSource.PlayClipAtPoint(honk, v.transform.position, 0.7f);
    }

    static AudioClip MakeRumble()
    {
        const int rate = 22050;
        int len = rate * 6;
        var data = new float[len];
        var rng = new System.Random(11);
        float brown = 0f, murmur = 0f;
        for (int i = 0; i < len; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
            murmur = Mathf.Lerp(murmur, white, 0.08f);
            float t = i / (float)rate;
            float swell = 0.7f + 0.3f * Mathf.Sin(t * 0.9f) * Mathf.Sin(t * 0.37f);
            data[i] = (brown * 0.8f + murmur * 0.25f) * swell;
        }
        // Fade the ends together so the loop has no click.
        int fade = rate / 4;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            data[i] = Mathf.Lerp(data[len - fade + i], data[i], k);
        }
        var clip = AudioClip.Create("CityRumble", len, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeHonk()
    {
        const int rate = 22050;
        int len = (int)(rate * 0.7f);
        var data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)rate;
            bool on = t < 0.18f || (t > 0.26f && t < 0.62f);
            float env = on ? 1f : 0f;
            float sq = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 420f * t)) * 0.5f + Mathf.Sin(2 * Mathf.PI * 840f * t) * 0.3f;
            data[i] = sq * env * 0.3f;
        }
        var clip = AudioClip.Create("AutoHonk", len, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
