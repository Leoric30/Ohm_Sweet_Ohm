using UnityEngine;
using UnityEngine.InputSystem;

// Mirar con mouse o stick derecho. El cuerpo gira en horizontal (yaw) y la cámara en vertical (pitch).
// Bloquea el cursor mientras se juega y lo libera cuando PlayerInputReader.Blocked es true (menús).
[RequireComponent(typeof(PlayerInputReader))]
public class FirstPersonLook : MonoBehaviour
{
    [Tooltip("Objeto que contiene la cámara. Es el que gira hacia arriba y abajo.")]
    [SerializeField] Transform cameraRoot;

    [Header("Sensibilidad")]
    [Tooltip("Grados por píxel de movimiento del mouse.")]
    [SerializeField] float mouseSensitivity = 0.08f;
    [Tooltip("Grados por segundo con el stick al máximo.")]
    [SerializeField] float stickSensitivity = 160f;
    [SerializeField] bool invertY;

    [Header("Límites")]
    [SerializeField] float minPitch = -80f;
    [SerializeField] float maxPitch = 80f;

    [Header("Cursor")]
    [SerializeField] bool lockCursor = true;

    PlayerInputReader input;
    float pitch;
    bool cursorLocked;

    // Lo apagan otros sistemas (por ejemplo, al hacer zoom sobre un contacto para cablearlo).
    public bool CanLook { get; set; } = true;

    void Awake()
    {
        input = GetComponent<PlayerInputReader>();

        if (cameraRoot == null)
        {
            var cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraRoot = cam.transform.parent != transform ? cam.transform.parent : cam.transform;
        }

        if (cameraRoot != null)
        {
            pitch = cameraRoot.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
        }
    }

    void OnEnable() => SetCursorLocked(!PlayerInputReader.Blocked);

    void OnDisable()
    {
        if (lockCursor) SetCursorLocked(false);
    }

    void Update()
    {
        UpdateCursor();

        if (!CanLook || PlayerInputReader.Blocked || cameraRoot == null) return;

        Vector2 delta = input.Look;
        delta *= input.LookFromPointer ? mouseSensitivity : stickSensitivity * Time.deltaTime;
        if (invertY) delta.y = -delta.y;

        transform.Rotate(0f, delta.x, 0f, Space.Self);

        pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
        cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void UpdateCursor()
    {
        if (!lockCursor) return;

        bool shouldLock = !PlayerInputReader.Blocked;
        if (shouldLock != cursorLocked)
        {
            SetCursorLocked(shouldLock);
        }
        else if (shouldLock && Cursor.lockState != CursorLockMode.Locked)
        {
            // En el editor, Esc libera el cursor; un clic en la vista de juego lo vuelve a bloquear.
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) SetCursorLocked(true);
        }
    }

    void SetCursorLocked(bool locked)
    {
        cursorLocked = locked;
        if (!lockCursor) return;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
