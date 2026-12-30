using UnityEngine;

// A marker placed by the level builder. Creates its pickup when the game starts.
public class PickupSpot : MonoBehaviour
{
    public Pickup.Kind kind = Pickup.Kind.Ammo;
    public WeaponType weapon = WeaponType.SMG;

    void Start()
    {
        if (kind == Pickup.Kind.Weapon) Pickup.SpawnWeapon(weapon, transform.position);
        else if (kind == Pickup.Kind.Rod) Pickup.SpawnRod(transform.position);
        else Pickup.Spawn(kind, transform.position);
        Destroy(gameObject);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = kind == Pickup.Kind.Ammo ? new Color(0.9f, 0.75f, 0.2f) : kind == Pickup.Kind.Health ? new Color(0.9f, 0.2f, 0.2f) : Color.cyan;
        Gizmos.DrawWireCube(transform.position, new Vector3(0.5f, 0.3f, 0.3f));
    }
}
