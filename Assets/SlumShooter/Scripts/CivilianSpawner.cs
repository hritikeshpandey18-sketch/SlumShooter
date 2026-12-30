using UnityEngine;

// Fills the slum with residents when the game starts (fewer on phones, to keep it smooth).
// Every resident gets a generated look: men in shirts, kurtas, vests and lungis, women in
// saris and salwar kameez, children in shorts.
public class CivilianSpawner : MonoBehaviour
{
    public int desktopCount = 18;
    public int mobileCount = 10;
    public Rect[] areas; // x, z, width, depth in world units

    System.Random rng;

    void Start()
    {
        if (areas == null || areas.Length == 0) return;
        rng = new System.Random(1234);
        // Capped in code (the saved level may still hold an older, larger number).
        int count = Mathf.Min(Application.isMobilePlatform ? mobileCount : desktopCount, Application.isMobilePlatform ? 10 : 18);
        int spawned = 0;
        for (int tries = 0; tries < count * 15 && spawned < count; tries++)
        {
            var a = areas[Random.Range(0, areas.Length)];
            var pos = new Vector3(Random.Range(a.xMin, a.xMax), 0.05f, Random.Range(a.yMin, a.yMax));
            if (Physics.CheckCapsule(pos + Vector3.up * 0.75f, pos + Vector3.up * 1.5f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
            Spawn(pos, spawned);
            spawned++;
        }
    }

    void Spawn(Vector3 pos, int index)
    {
        var go = new GameObject("Civilian");
        go.layer = PlayerController.CivilianLayer; // the player walks through the crowd instead of getting stuck
        go.transform.SetParent(transform, true);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.excludeLayers = 1 << PlayerController.PlayerLayer;

        var rig = go.AddComponent<CharacterRig>();
        rig.armed = false;
        rig.look = CharacterLook.RandomCivilian(rng, index % 7 == 0); // a few children
        cc.height = 1.8f * rig.look.height;
        cc.center = new Vector3(0f, 0.9f * rig.look.height, 0f);

        var ai = go.AddComponent<CivilianAI>();
        ai.walkSpeed = Random.Range(1.0f, 1.5f);
    }
}
