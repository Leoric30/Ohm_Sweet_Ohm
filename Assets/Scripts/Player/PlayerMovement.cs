using UnityEngine;

// Movimiento en primera persona dentro de las casas: caminar, correr, agacharse y saltar.
// El pivote del objeto Player debe estar en los pies. Usa CharacterController (no Rigidbody)
// para que el jugador no se empuje con los muebles ni se caiga por escaleras.
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInputReader))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Velocidad (m/s)")]
    [SerializeField] float walkSpeed = 2.5f;
    [SerializeField] float sprintSpeed = 4.5f;
    [SerializeField] float crouchSpeed = 1.2f;
    [Tooltip("Qué tan rápido acelera y frena (m/s²).")]
    [SerializeField] float acceleration = 14f;

    [Header("Salto y gravedad")]
    [SerializeField] float jumpHeight = 0.8f;
    [SerializeField] float gravity = -20f;

    [Header("Agacharse (para revisar contactos bajos)")]
    [Tooltip("true = C alterna; false = mantener C presionada.")]
    [SerializeField] bool crouchIsToggle = true;
    [SerializeField] float standingHeight = 1.75f;
    [SerializeField] float crouchHeight = 1.1f;
    [SerializeField] float crouchTransitionSpeed = 6f;
    [Tooltip("Capas que cuentan como techo al intentar ponerse de pie.")]
    [SerializeField] LayerMask ceilingMask = ~0;

    [Header("Cámara")]
    [Tooltip("Objeto que contiene la cámara. Se mueve con la altura del jugador.")]
    [SerializeField] Transform cameraRoot;
    [Tooltip("Distancia de los ojos a la parte superior de la cabeza.")]
    [SerializeField] float eyeOffsetFromTop = 0.15f;

    [Header("Escala de la escena")]
    [Tooltip("Tamaño del personaje en la escena / 1.75 m. 1 = escena a tamaño real (interiores). " +
             "En la ciudad en miniatura lo calcula el menú Electricista > Ciudad.")]
    [SerializeField] float unitScale = 1f;

    CharacterController controller;
    PlayerInputReader input;

    Vector3 horizontalVelocity;
    float verticalVelocity;
    float currentHeight;
    bool crouching;
    bool crouchToggled;

    // Lo apagan otros sistemas (escalera, cinemática, minijuego de cableado).
    public bool CanMove { get; set; } = true;
    // false = sin gravedad (por ejemplo, parado arriba de la escalera).
    public bool Gravedad { get; set; } = true;
    public bool IsGrounded => controller.isGrounded;
    public bool IsCrouching => crouching;
    public float Speed => horizontalVelocity.magnitude;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        input = GetComponent<PlayerInputReader>();

        // Todos los valores del Inspector están en metros reales; se pasan a unidades de la escena una vez.
        float s = Mathf.Max(0.00001f, unitScale);
        walkSpeed *= s; sprintSpeed *= s; crouchSpeed *= s; acceleration *= s;
        jumpHeight *= s; gravity *= s;
        standingHeight *= s; crouchHeight *= s; crouchTransitionSpeed *= s; eyeOffsetFromTop *= s;

        if (cameraRoot == null)
        {
            var cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraRoot = cam.transform.parent != transform ? cam.transform.parent : cam.transform;
        }

        currentHeight = standingHeight;
        ApplyHeight();
    }

    void Update()
    {
        UpdateCrouch();

        Vector2 move = CanMove ? input.Move : Vector2.zero;
        float speed = crouching ? crouchSpeed : (input.SprintHeld ? sprintSpeed : walkSpeed);

        Vector3 wish = transform.right * move.x + transform.forward * move.y;
        if (wish.sqrMagnitude > 1f) wish.Normalize();

        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wish * speed, acceleration * Time.deltaTime);

        if (controller.isGrounded)
        {
            // Pequeña fuerza hacia abajo para que isGrounded no parpadee en rampas.
            if (verticalVelocity < 0f) verticalVelocity = -2f * Mathf.Max(0.00001f, unitScale);

            if (CanMove && !crouching && input.JumpPressed)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        if (Gravedad) verticalVelocity += gravity * Time.deltaTime;
        else verticalVelocity = 0f;

        controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    void UpdateCrouch()
    {
        bool want;
        if (crouchIsToggle)
        {
            if (CanMove && input.CrouchPressed) crouchToggled = !crouchToggled;
            want = crouchToggled;
        }
        else
        {
            want = CanMove && input.CrouchHeld;
        }

        // No se levanta si hay algo encima (mesa, repisa, techo bajo).
        if (!want && crouching && !CanStandUp()) want = true;
        crouching = want;

        float target = crouching ? crouchHeight : standingHeight;
        if (!Mathf.Approximately(currentHeight, target))
        {
            currentHeight = Mathf.MoveTowards(currentHeight, target, crouchTransitionSpeed * Time.deltaTime);
            ApplyHeight();
        }
    }

    bool CanStandUp()
    {
        float radius = controller.radius * 0.95f;
        Vector3 start = transform.position + Vector3.up * (currentHeight - radius);
        float distance = standingHeight - currentHeight;
        return !Physics.SphereCast(start, radius, Vector3.up, out _, distance, ceilingMask, QueryTriggerInteraction.Ignore);
    }

    void ApplyHeight()
    {
        controller.height = currentHeight;
        controller.center = Vector3.up * (currentHeight * 0.5f);

        if (cameraRoot != null && cameraRoot != transform)
        {
            Vector3 p = cameraRoot.localPosition;
            p.y = currentHeight - eyeOffsetFromTop;
            cameraRoot.localPosition = p;
        }
    }

    // Mueve al jugador sin que el CharacterController lo regrese a su posición anterior.
    // Úsalo al entrar a una casa o reaparecer tras un fallo.
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
    }
}
