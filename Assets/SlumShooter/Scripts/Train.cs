using UnityEngine;

// A local train that thunders along the Railway Edge every so often.
// It sounds its horn first. Anything on the tracks when it passes is flattened.
public class Train : MonoBehaviour
{
    public Transform[] cars;
    public float startZ = -150f;     // front of the train when it sets off
    public float endZ = 90f;         // front of the train when the run ends
    public float speed = 18f;
    public float interval = 45f;
    public float firstDelay = 25f;
    public float hornLead = 4f;
    public float visibleMinZ = -119f; // hidden behind the boundary wall below this
    public float visibleMaxZ = -12f;  // hidden inside the tunnel above this
    public float carLength = 14f;

    public static Train Instance { get; private set; }
    public bool HornSounding { get; private set; }
    public float TrackX => transform.position.x;

    float nextRun, hornAt;
    bool running, horned;
    AudioSource audioSource;
    static AudioClip hornClip;
    readonly Collider[] hits = new Collider[16];

    void Awake()
    {
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0.6f;
        audioSource.maxDistance = 200f;
        if (hornClip == null) hornClip = MakeHorn();
        nextRun = Time.time + firstDelay;
        hornAt = nextRun - hornLead;
        SetFront(startZ);
    }

    void SetFront(float z)
    {
        var p = transform.position;
        transform.position = new Vector3(p.x, p.y, z);
        foreach (var car in cars)
        {
            float cz = car.position.z;
            bool visible = cz - carLength * 0.5f > visibleMinZ && cz + carLength * 0.5f < visibleMaxZ;
            if (car.gameObject.activeSelf != visible) car.gameObject.SetActive(visible);
        }
    }

    void Update()
    {
        HornSounding = !running && Time.time >= hornAt && Time.time < nextRun;
        if (!running && !horned && Time.time >= hornAt)
        {
            horned = true;
            audioSource.PlayOneShot(hornClip, 1f);
        }

        if (!running && Time.time >= nextRun) running = true;
        if (!running) return;

        SetFront(transform.position.z + speed * Time.deltaTime);
        CrushAnythingOnTracks();

        if (transform.position.z >= endZ)
        {
            running = false;
            horned = false;
            nextRun = Time.time + interval;
            hornAt = nextRun - hornLead;
            SetFront(startZ);
        }
    }

    void CrushAnythingOnTracks()
    {
        foreach (var car in cars)
        {
            if (!car.gameObject.activeSelf) continue;
            int n = Physics.OverlapBoxNonAlloc(car.position + Vector3.up * 1.5f, new Vector3(1.7f, 1.5f, carLength * 0.5f), hits,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                var h = hits[i].GetComponentInParent<Health>();
                if (h != null && !h.IsDead) h.TakeDamage(9999f, transform);
            }
        }
    }

    static AudioClip MakeHorn()
    {
        const int rate = 44100;
        int len = (int)(rate * 2.2f);
        var data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((2.2f - t) * 4f) * (t > 1.0f && t < 1.25f ? 0.1f : 1f);
            float tone = Mathf.Sin(2 * Mathf.PI * 311f * t) + 0.8f * Mathf.Sin(2 * Mathf.PI * 370f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 622f * t);
            data[i] = Mathf.Clamp(tone * 0.25f * env, -1f, 1f);
        }
        var clip = AudioClip.Create("TrainHorn", len, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
