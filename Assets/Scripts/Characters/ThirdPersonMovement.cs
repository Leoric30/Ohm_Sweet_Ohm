using UnityEngine;

// Control del NPC con teclado en tercera persona.
//   WASD / stick izq.: caminar (relativo a la cámara)   Shift: correr
//   Espacio: saltar                                     E: gesto de interactuar (trigger "Interact")
// Las velocidades están en metros reales; unitScale las ajusta al tamaño del modelo en la escena.
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInputReader))]
public class ThirdPersonMovement : MonoBehaviour
{
    [Header("Velocidad (m/s reales)")]
    [SerializeField] float walkSpeed = 1.6f;
    [SerializeField] float runSpeed = 4f;
    [SerializeField] float acceleration = 10f;
    [Tooltip("Tiempo para girar hacia la dirección de movimiento.")]
    [SerializeField] float turnSmoothTime = 0.12f;

    [Header("Salto y gravedad")]
    [SerializeField] float jumpHeight = 0.6f;
    [SerializeField] float gravity = -20f;

    [Header("Escala")]
    [Tooltip("Altura del modelo en la escena / 1.75 m. Lo calcula el menú Electricista.")]
    [SerializeField] float unitScale = 1f;

    [Header("Referencias")]
    [Tooltip("Cámara que define 'adelante'. Vacío = Camera.main.")]
    [SerializeField] Transform cameraTransform;
    [SerializeField] CharacterAnimatorBridge animatorBridge;

    CharacterController controller;
    PlayerInputReader input;
    float speed;
    float verticalVelocity;
    float turnVelocity;

    public bool CanMove { get; set; } = true;
    public float UnitScale { get => unitScale; set => unitScale = Mathf.Max(0.0001f, value); }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        input = GetComponent<PlayerInputReader>();
        if (animatorBridge == null) animatorBridge = GetComponent<CharacterAnimatorBridge>();
    }

    void Update()
    {
        Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);

        Vector2 move = CanMove ? input.Move : Vector2.zero;
        Vector3 direction = Vector3.zero;

        if (move.sqrMagnitude > 0.01f)
        {
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            if (cam != null)
            {
                // Con cámara cenital (mirando hacia abajo) el "adelante" de la pantalla es cam.up.
                Vector3 screenUp = Mathf.Abs(Vector3.Dot(cam.forward, Vector3.up)) > 0.95f ? cam.up : cam.forward;
                forward = Vector3.ProjectOnPlane(screenUp, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            }
            direction = forward * move.y + right * move.x;
            if (direction.sqrMagnitude > 1f) direction.Normalize();

            float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref turnVelocity, turnSmoothTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        float targetSpeed = (input.SprintHeld ? runSpeed : walkSpeed) * direction.magnitude;
        speed = Mathf.MoveTowards(speed, targetSpeed, acceleration * Time.deltaTime);

        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f) verticalVelocity = -2f;

            if (CanMove && input.JumpPressed)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                if (animatorBridge != null) animatorBridge.TriggerJump();
            }
        }
        verticalVelocity += gravity * Time.deltaTime;

        if (CanMove && input.InteractPressed && animatorBridge != null)
            animatorBridge.TriggerInteract();

        // Se mueve en la dirección hacia donde mira para que el giro se vea natural.
        Vector3 horizontal = (direction.sqrMagnitude > 0.01f ? transform.forward : Vector3.zero) * speed;
        controller.Move((horizontal + Vector3.up * verticalVelocity) * unitScale * Time.deltaTime);
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        speed = 0f;
        verticalVelocity = 0f;
    }
}
