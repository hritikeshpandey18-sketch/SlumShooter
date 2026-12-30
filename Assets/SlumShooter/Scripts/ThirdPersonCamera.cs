using UnityEngine;

// Over-the-shoulder camera that zooms in when aiming, slides forward instead of
// clipping through walls in narrow lanes, and pulls back to a chase view when driving.
public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;
    public float shoulderHeight = 1.65f;
    public float shoulderSide = 0.75f;
    public float distance = 3.8f;
    public float aimDistance = 1.6f;
    public float aimFieldOfView = 45f;
    public float vehicleDistance = 7f;
    public float vehicleHeight = 2.2f;
    public float sensitivity = 2f;
    public float minPitch = -35f;
    public float maxPitch = 70f;

    float yaw, pitch = 8f, currentDistance, currentSide, normalFov;
    bool inVehicle;
    Transform player;
    Camera cam;

    float shake;

    public float Pitch => pitch;
    public void SetYaw(float value) => yaw = value;
    public bool IsAiming { get; private set; }

    // Kicks the view up a little when a gun fires.
    public void AddRecoil(float degrees)
    {
        pitch = Mathf.Clamp(pitch - degrees, minPitch, maxPitch);
        yaw += Random.Range(-0.35f, 0.35f) * degrees;
        shake = Mathf.Min(1f, shake + degrees * 0.08f);
    }

    void Start()
    {
        cam = GetComponent<Camera>();
        normalFov = cam != null ? cam.fieldOfView : 60f;
        player = target;
        if (target != null) yaw = target.eulerAngles.y;
        currentDistance = distance;
        currentSide = shoulderSide;
    }

    public void FollowVehicle(Transform vehicle)
    {
        target = vehicle;
        inVehicle = true;
    }

    public void FollowPlayer(Transform p)
    {
        target = p;
        inVehicle = false;
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector2 look = GameFlow.IsPlaying ? GameInput.Look : Vector2.zero;
        yaw += look.x * sensitivity;
        pitch = Mathf.Clamp(pitch - look.y * sensitivity, minPitch, maxPitch);

        // While driving with no mouse input, swing gently behind the vehicle.
        if (inVehicle && look.sqrMagnitude < 0.0001f)
            yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, 2f * Time.deltaTime);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        bool aiming = !inVehicle && GameFlow.IsPlaying && GameInput.AimHeld;
        IsAiming = aiming;

        float wantDistance = inVehicle ? vehicleDistance : (aiming ? aimDistance : distance);
        currentDistance = Mathf.Lerp(currentDistance, wantDistance, 8f * Time.deltaTime);
        currentSide = Mathf.Lerp(currentSide, inVehicle ? 0f : shoulderSide, 8f * Time.deltaTime);
        if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, aiming ? aimFieldOfView : normalFov, 10f * Time.deltaTime);

        float height = inVehicle ? vehicleHeight : shoulderHeight;
        Vector3 pivot = target.position + Vector3.up * height + rotation * Vector3.right * currentSide;
        Vector3 back = -(rotation * Vector3.forward);
        float d = currentDistance;
        Transform ignore = inVehicle ? target : player;
        if (PhysicsUtil.SphereCast(pivot, 0.2f, back, currentDistance, ignore, out var hit) &&
            (player == null || !hit.collider.transform.IsChildOf(player)))
            d = Mathf.Max(0.3f, hit.distance - 0.05f);

        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 4f);
        Vector3 jitter = shake > 0f ? Random.insideUnitSphere * shake * 0.03f : Vector3.zero;
        transform.SetPositionAndRotation(pivot + back * d + jitter, rotation);
    }
}
