using UnityEngine;

// The construction fence in front of the Tower Site. It opens once the other zones are liberated.
public class ZoneGate : MonoBehaviour
{
    public GameObject barrier;
    public int zonesRequired = 5;

    public static ZoneGate Instance { get; private set; }
    public bool IsOpen { get; private set; }

    void Awake() => Instance = this;

    void Update()
    {
        if (IsOpen) return;
        if (Zone.LiberatedCount(true) >= zonesRequired)
        {
            IsOpen = true;
            if (barrier != null) barrier.SetActive(false);
            GameHUD.Notify("The Tower Site gate is open. Finish this.");
        }
    }
}
