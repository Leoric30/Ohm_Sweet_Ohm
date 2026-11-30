using UnityEngine;
using UnityEngine.InputSystem;

// Lee el mapa "Player" de InputSystem_Actions: Move, Look, Jump, Sprint, Crouch, Interact, Attack, Previous, Next.
// Si no se asigna un asset, usa las acciones del proyecto (Edit > Project Settings > Input System Package).
// Los demás scripts del jugador leen de aquí en lugar de tocar el Input System directamente.
[DisallowMultipleComponent]
public class PlayerInputReader : MonoBehaviour
{
    [Tooltip("Opcional. Vacío = acciones del proyecto (InputSystem_Actions).")]
    [SerializeField] InputActionAsset actionsAsset;

    // Cuando hay un menú abierto (briefing, examen, pausa) se bloquea el control del jugador
    // y se libera el cursor. Lo activa/desactiva la UI.
    public static bool Blocked { get; set; }

    InputAction move, look, jump, sprint, crouch, interact, attack, previous, next;

    public Vector2 Move => Blocked ? Vector2.zero : ReadVector(move);
    public Vector2 Look => Blocked ? Vector2.zero : ReadVector(look);

    // true si el último movimiento de cámara vino del mouse (delta en píxeles) y no de un stick.
    public bool LookFromPointer
    {
        get
        {
            var device = look?.activeControl?.device;
            return !(device is Gamepad || device is Joystick);
        }
    }

    public bool SprintHeld => !Blocked && IsHeld(sprint);
    public bool CrouchHeld => !Blocked && IsHeld(crouch);
    public bool CrouchPressed => !Blocked && WasPressed(crouch);
    public bool JumpPressed => !Blocked && WasPressed(jump);
    public bool JumpHeld => !Blocked && IsHeld(jump);              // freno de mano de la camioneta
    public bool InteractPressed => !Blocked && WasPressed(interact);
    public bool UsePressed => !Blocked && WasPressed(attack);       // clic izquierdo: usar herramienta
    public bool PreviousPressed => !Blocked && WasPressed(previous); // herramienta anterior
    public bool NextPressed => !Blocked && WasPressed(next);         // herramienta siguiente

    // Texto de la tecla de interactuar para mostrar en pantalla, p. ej. "E".
    public string InteractKeyName => interact != null ? interact.GetBindingDisplayString() : "E";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Blocked = false;

    void Awake()
    {
        var asset = actionsAsset != null ? actionsAsset : InputSystem.actions;
        if (asset == null)
        {
            Debug.LogError("PlayerInputReader: no hay acciones asignadas ni acciones de proyecto configuradas.", this);
            enabled = false;
            return;
        }

        var map = asset.FindActionMap("Player", throwIfNotFound: false);
        if (map == null)
        {
            Debug.LogError($"PlayerInputReader: el asset '{asset.name}' no tiene un mapa 'Player'.", this);
            enabled = false;
            return;
        }

        move = map.FindAction("Move");
        look = map.FindAction("Look");
        jump = map.FindAction("Jump");
        sprint = map.FindAction("Sprint");
        crouch = map.FindAction("Crouch");
        interact = map.FindAction("Interact");
        attack = map.FindAction("Attack");
        previous = map.FindAction("Previous");
        next = map.FindAction("Next");

        map.Enable();
    }

    static Vector2 ReadVector(InputAction a) => a != null ? a.ReadValue<Vector2>() : Vector2.zero;
    static bool IsHeld(InputAction a) => a != null && a.IsPressed();
    static bool WasPressed(InputAction a) => a != null && a.WasPressedThisFrame();
}
