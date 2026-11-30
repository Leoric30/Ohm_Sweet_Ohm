using UnityEngine;

// Maneja la camioneta sola siguiendo un WaypointPath (para verla circular por la ciudad).
// Se desactiva automáticamente cuando el jugador toma el control (ControlTarget lo apaga).
[RequireComponent(typeof(VehicleController))]
public class VehicleRouteFollower : MonoBehaviour
{
    [SerializeField] WaypointPath route;
    [Tooltip("Distancia para dar por alcanzado un punto (metros reales).")]
    [SerializeField] float arriveDistance = 3f;
    [Tooltip("Ángulo a partir del cual baja la velocidad para dar la vuelta.")]
    [SerializeField] float slowDownAngle = 35f;
    [Range(0.1f, 1f)] [SerializeField] float cruiseThrottle = 0.6f;

    VehicleController vehicle;
    int index;
    bool finished;

    public WaypointPath Route { get => route; set { route = value; index = route != null ? route.ClosestIndex(transform.position) : 0; finished = false; } }

    void Awake() => vehicle = GetComponent<VehicleController>();

    void OnEnable()
    {
        vehicle.PlayerDriving = false;
        if (route != null) index = route.ClosestIndex(transform.position);
        finished = false;
    }

    void OnDisable()
    {
        if (vehicle == null) return;
        vehicle.ExternalInput = Vector2.zero;
        vehicle.ExternalBrake = false;
        vehicle.PlayerDriving = true;
    }

    void Update()
    {
        if (route == null || route.Count == 0 || finished)
        {
            vehicle.ExternalInput = Vector2.zero;
            vehicle.ExternalBrake = true;
            return;
        }

        Vector3 target = route.GetPoint(index);
        Vector3 toTarget = target - transform.position;
        toTarget.y = 0f;

        if (toTarget.magnitude < arriveDistance * vehicle.UnitScale)
        {
            if (route.IsLast(index)) { finished = true; return; }
            index = route.NextIndex(index);
            return;
        }

        float angle = Vector3.SignedAngle(Flat(transform.forward), toTarget.normalized, Vector3.up);
        float steer = Mathf.Clamp(angle / 30f, -1f, 1f);
        float throttle = Mathf.Abs(angle) > slowDownAngle ? cruiseThrottle * 0.4f : cruiseThrottle;

        vehicle.ExternalBrake = false;
        vehicle.ExternalInput = new Vector2(steer, throttle);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }
}
