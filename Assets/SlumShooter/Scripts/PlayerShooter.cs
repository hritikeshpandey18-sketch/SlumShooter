using UnityEngine;

// The player's arsenal: all six guns are built at start, but only owned ones can be used.
// Aim from the centre of the screen, shoot, reload, switch with 1-6, Q or the mouse wheel.
// Pick up new guns from fallen gang members and weapon crates.
public class PlayerShooter : MonoBehaviour
{
    public Camera cam;
    public WeaponType[] startingWeapons = { WeaponType.Pistol };

    Gun[] guns;
    bool[] owned;
    int current;
    Health health;
    PlayerController controller;
    CharacterRig rig;
    ThirdPersonCamera tpc;

    public Gun[] Guns => guns;
    public bool Owns(WeaponType t) => owned != null && owned[(int)t];
    public Gun Current => guns != null ? guns[current] : null;
    public float HitMarkerUntil { get; private set; }
    public void ShowHitMarker() => HitMarkerUntil = Time.time + 0.2f;
    public float LastPickupTime { get; private set; } = -10f;

    void Start()
    {
        health = GetComponent<Health>();
        controller = GetComponent<PlayerController>();
        rig = GetComponent<CharacterRig>();
        if (GetComponent<PlayerStreetWeapons>() == null) gameObject.AddComponent<PlayerStreetWeapons>();
        if (cam == null) cam = Camera.main;
        if (cam != null) tpc = cam.GetComponent<ThirdPersonCamera>();

        Transform holder = rig != null && rig.weaponHolder != null ? rig.weaponHolder : transform;
        guns = new Gun[Weapons.Count];
        owned = new bool[Weapons.Count];
        for (int i = 0; i < Weapons.Count; i++)
        {
            guns[i] = Weapons.Create((WeaponType)i, holder, transform, false);
            guns[i].OnShot += hitTarget => { if (hitTarget) HitMarkerUntil = Time.time + 0.15f; };
            guns[i].gameObject.SetActive(false);
        }
        foreach (var w in startingWeapons) owned[(int)w] = true;
        Select((int)startingWeapons[0]);
    }

    void Select(int index)
    {
        if (guns == null || index < 0 || index >= guns.Length || !owned[index]) return;
        current = index;
        for (int i = 0; i < guns.Length; i++) guns[i].gameObject.SetActive(i == index);
        if (rig != null)
        {
            rig.hold = Weapons.Get((WeaponType)index).hold;
            rig.activeGun = guns[index];
        }
        if (tpc != null) tpc.aimFieldOfView = guns[index].zoomFov;
    }

    void Cycle(int dir)
    {
        for (int k = 1; k <= guns.Length; k++)
        {
            int i = ((current + dir * k) % guns.Length + guns.Length) % guns.Length;
            if (owned[i]) { Select(i); return; }
        }
    }

    // Returns true if this was a new gun (it gets selected); otherwise adds ammo for it.
    public bool GiveWeapon(WeaponType t)
    {
        if (guns == null) return false;
        int i = (int)t;
        LastPickupTime = Time.time;
        if (!owned[i])
        {
            owned[i] = true;
            Select(i);
            GameHUD.Notify("Picked up: " + Weapons.Get(t).name);
            return true;
        }
        guns[i].AddAmmo(guns[i].magazineSize * 2);
        GameHUD.Notify("+ " + Weapons.Get(t).name + " ammo");
        return false;
    }

    public void AddAmmoToAll()
    {
        if (guns == null) return;
        for (int i = 0; i < guns.Length; i++)
            if (owned[i]) guns[i].AddAmmo(guns[i].magazineSize * 2);
    }

    void Update()
    {
        if (guns == null) return;
        if (rig != null && tpc != null) rig.aimPitch = tpc.Pitch;
        if (health.IsDead || !GameFlow.IsPlaying || (controller != null && controller.InVehicle)) return;

        int slot = GameInput.WeaponSlotPressed;
        if (slot >= 0) Select(slot);
        if (GameInput.SwitchPressed) Cycle(1);
        int scroll = GameInput.ScrollStep;
        if (scroll != 0) Cycle(scroll);

        var gun = Current;
        if (GameInput.ReloadPressed) gun.StartReload();

        bool trigger = gun.automatic ? GameInput.FireHeld : GameInput.FirePressed;
        if (trigger && cam != null)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 aimPoint = PhysicsUtil.Raycast(ray.origin, ray.direction, gun.range, transform, out var hit)
                ? hit.point
                : ray.origin + ray.direction * gun.range;
            if (gun.FireAt(aimPoint) && tpc != null)
                tpc.AddRecoil(gun.recoil * (GameInput.AimHeld ? 0.6f : 1f));
        }
    }
}
