using UnityEngine;

// Camioneta tipo arcade: se maneja con el teclado o la mueve VehicleRouteFollower.
//   W/S: acelerar / frenar y reversa   A/D: girar   Espacio: freno de mano
// Se pega al piso con un rayo hacia abajo (el terreno necesita collider) y se detiene ante obstáculos.
// Las velocidades están en metros reales; unitScale las ajusta al tamaño del modelo en la escena.
[RequireComponent(typeof(PlayerInputReader))]
public class VehicleController : MonoBehaviour
{
    [Header("Velocidad (m/s reales)")]
    [SerializeField] float maxSpeed = 12f;
    [SerializeField] float reverseSpeed = 4f;
    [SerializeField] float acceleration = 5f;
    [SerializeField] float brakeDeceleration = 12f;
    [Tooltip("Frenado al soltar el acelerador.")]
    [SerializeField] float coastDeceleration = 3f;

    [Header("Dirección")]
    [Tooltip("Grados por segundo al girar a buena velocidad.")]
    [SerializeField] float turnRate = 70f;
    [Tooltip("Velocidad (m/s) a partir de la cual el giro es completo.")]
    [SerializeField] float fullTurnSpeed = 4f;

    [Header("Piso y obstáculos")]
    [SerializeField] LayerMask groundMask = ~0;
    [SerializeField] LayerMask obstacleMask = ~0;
    [SerializeField] bool alignToGround = true;
    [Tooltip("Medio tamaño de la caja de choque (metros de la escena). Cero = se calcula del modelo.")]
    [SerializeField] Vector3 halfExtents = Vector3.zero;
    [Tooltip("Altura libre (metros reales) bajo la caja de choque: banquetas y bordes más bajos no detienen la camioneta.")]
    [SerializeField] float alturaLibre = 0.35f;

    [Header("Carrocería (solo visual)")]
    [Tooltip("Modelo de la camioneta, hijo de este objeto. Se inclina al girar y frenar.")]
    [SerializeField] Transform body;
    [SerializeField] float maxRoll = 3f;
    [SerializeField] float maxPitch = 2f;

    [Header("Escala")]
    [Tooltip("Largo del modelo en la escena / 5.5 m. Lo calcula el menú Electricista.")]
    [SerializeField] float unitScale = 1f;

    [Header("Orientación del modelo")]
    [Tooltip("Actívalo si al presionar W la camioneta avanza en reversa. El modelo de Meshy de la camioneta " +
             "tiene el frente al revés, por eso viene activado. Se aplica al iniciar el juego.")]
    [SerializeField] bool invertirFrente = true;

    PlayerInputReader input;
    float speed;
    float lastSpeed;
    Quaternion bodyBaseRotation;
    Collider[] ownColliders;
    readonly RaycastHit[] hits = new RaycastHit[16];

    // true = lo maneja el jugador con el teclado. false = lo maneja ExternalInput (IA).
    public bool PlayerDriving { get; set; } = true;
    public Vector2 ExternalInput { get; set; }
    public bool ExternalBrake { get; set; }

    public float Speed => speed;                 // m/s reales
    public float MaxSpeed => maxSpeed;
    public bool InvertirFrente => invertirFrente;

    // Velocidad máxima (m/s reales) y aceleración (m/s²). La reversa queda a un tercio de la máxima.
    public void ConfigurarVelocidad(float maxima, float aceleracion)
    {
        maxSpeed = Mathf.Max(1f, maxima);
        reverseSpeed = maxSpeed / 3f;
        acceleration = Mathf.Max(0.5f, aceleracion);
        brakeDeceleration = Mathf.Max(brakeDeceleration, acceleration * 1.5f);
    }
    public float UnitScale { get => unitScale; set => unitScale = Mathf.Max(0.0001f, value); }

    void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        ownColliders = GetComponentsInChildren<Collider>(true);

        // Gira la raíz (la que avanza) 180° y regresa el modelo, que queda igual en el mundo.
        // Así "adelante" coincide con el frente visible de la camioneta (W avanza, A/D giran bien).
        if (invertirFrente)
        {
            transform.Rotate(0f, 180f, 0f, Space.World);
            if (body != null) body.RotateAround(transform.position, Vector3.up, 180f);
        }

        if (body != null) bodyBaseRotation = body.localRotation;
        if (halfExtents == Vector3.zero) halfExtents = ComputeHalfExtents();
    }

    void Update()
    {
        Vector2 control = PlayerDriving ? input.Move : ExternalInput;
        bool handbrake = PlayerDriving ? input.JumpHeld : ExternalBrake;
        float dt = Time.deltaTime;

        float throttle = Mathf.Clamp(control.y, -1f, 1f);
        float steer = Mathf.Clamp(control.x, -1f, 1f);

        if (handbrake)
            speed = Mathf.MoveTowards(speed, 0f, brakeDeceleration * 1.5f * dt);
        else if (throttle > 0.01f)
            speed = speed < 0f ? Mathf.MoveTowards(speed, 0f, brakeDeceleration * dt)
                               : Mathf.MoveTowards(speed, maxSpeed * throttle, acceleration * dt);
        else if (throttle < -0.01f)
            speed = speed > 0f ? Mathf.MoveTowards(speed, 0f, brakeDeceleration * dt)
                               : Mathf.MoveTowards(speed, -reverseSpeed * -throttle, acceleration * dt);
        else
            speed = Mathf.MoveTowards(speed, 0f, coastDeceleration * dt);

        // Solo gira si se mueve; en reversa el giro se invierte como en un auto real.
        float turnFactor = Mathf.Clamp(speed / Mathf.Max(fullTurnSpeed, 0.01f), -1f, 1f);
        transform.Rotate(0f, steer * turnRate * turnFactor * dt, 0f, Space.World);

        Vector3 delta = Flat(transform.forward) * speed * unitScale * dt;
        if (delta.sqrMagnitude > 0f && Blocked(delta))
        {
            speed = 0f;
            delta = Vector3.zero;
        }

        transform.position += delta;
        SnapToGround(dt);
        UpdateBody(steer, dt);
        lastSpeed = speed;
    }

    bool Blocked(Vector3 delta)
    {
        float distance = delta.magnitude + 0.05f * unitScale;
        // La caja va de 'alturaLibre' hasta el techo de la camioneta.
        float libre = Mathf.Min(alturaLibre * unitScale, halfExtents.y);
        float mitadAlto = Mathf.Max(halfExtents.y - libre * 0.5f, 0.01f * unitScale);
        Vector3 center = transform.position + Vector3.up * (libre + mitadAlto);
        Vector3 caja = new Vector3(halfExtents.x * 0.95f, mitadAlto * 0.95f, halfExtents.z * 0.95f);
        int count = Physics.BoxCastNonAlloc(center, caja, delta.normalized, hits,
            Quaternion.LookRotation(Flat(transform.forward)), distance, obstacleMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (IsOwn(hits[i].collider)) continue;
            // Ignora el piso: solo cuentan superficies casi verticales.
            if (Vector3.Dot(hits[i].normal, Vector3.up) > 0.6f) continue;
            return true;
        }
        return false;
    }

    void SnapToGround(float dt)
    {
        float rayHeight = Mathf.Max(halfExtents.y * 4f, 1f * unitScale);
        Vector3 origin = transform.position + Vector3.up * rayHeight;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, rayHeight * 3f, groundMask, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        RaycastHit ground = default;
        for (int i = 0; i < count; i++)
        {
            if (IsOwn(hits[i].collider)) continue;
            if (hits[i].distance < best) { best = hits[i].distance; ground = hits[i]; }
        }
        if (best == float.MaxValue) return;

        Vector3 p = transform.position;
        p.y = ground.point.y;
        transform.position = p;

        if (alignToGround)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, ground.normal).normalized;
            if (forward.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(forward, ground.normal);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, 8f * dt);
            }
        }
    }

    void UpdateBody(float steer, float dt)
    {
        if (body == null) return;
        float speedFactor = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(maxSpeed, 0.01f));
        float accel = (speed - lastSpeed) / Mathf.Max(dt, 0.0001f);
        float roll = -steer * speedFactor * maxRoll;
        float pitch = Mathf.Clamp(-accel * 0.3f, -maxPitch, maxPitch);
        Quaternion target = Quaternion.Euler(pitch, 0f, roll) * bodyBaseRotation;
        body.localRotation = Quaternion.Slerp(body.localRotation, target, 5f * dt);
    }

    bool IsOwn(Collider c)
    {
        if (c.transform.IsChildOf(transform)) return true;
        foreach (var own in ownColliders) if (own == c) return true;
        return false;
    }

    Vector3 ComputeHalfExtents()
    {
        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return Vector3.one * 0.5f * unitScale;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        // Aproximación en ejes del mundo; suficiente para detectar paredes.
        return new Vector3(Mathf.Min(b.extents.x, b.extents.z), b.extents.y, Mathf.Max(b.extents.x, b.extents.z)) * 0.9f;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }

    // Detiene el vehículo de golpe (al estacionarse para un trabajo).
    public void Stop() => speed = 0f;
}
