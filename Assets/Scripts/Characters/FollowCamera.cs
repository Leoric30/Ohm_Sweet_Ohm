using UnityEngine;
using UnityEngine.InputSystem;

// Cámara en tercera persona que sigue a un NPC o a la camioneta y gira con el mouse.
// Va en el objeto Camera. No atraviesa paredes: se acerca si hay algo entre ella y el objetivo.
public class FollowCamera : MonoBehaviour
{
    [SerializeField] Transform target;
    [Tooltip("Lectura del mouse/stick. Vacío = se busca en el objetivo.")]
    [SerializeField] PlayerInputReader input;

    [Header("Posición (metros reales)")]
    [SerializeField] Vector3 targetOffset = new Vector3(0f, 1.5f, 0f);
    [SerializeField] float distance = 4f;
    [SerializeField] float collisionRadius = 0.2f;
    [SerializeField] LayerMask collisionMask = ~0;

    [Header("Giro")]
    [Tooltip("Desactivado = cámara estable: siempre detrás del objetivo y el mouse no la mueve.")]
    [SerializeField] bool girarConMouse = true;
    [SerializeField] float mouseSensitivity = 0.12f;
    [SerializeField] float stickSensitivity = 120f;
    [SerializeField] float minPitch = -10f;
    [SerializeField] float maxPitch = 65f;
    [SerializeField] float startPitch = 15f;
    [Tooltip("Para vehículos: vuelve detrás del objetivo si no mueves el mouse.")]
    [SerializeField] bool autoFollowBehind;
    [SerializeField] float autoFollowDelay = 1.5f;
    [SerializeField] float autoFollowSpeed = 2f;

    [Header("Escala")]
    [SerializeField] float unitScale = 1f;
    [SerializeField] bool lockCursor = true;

    float yaw, pitch, lastLookTime;
    readonly RaycastHit[] hits = new RaycastHit[16];

    public Transform Target { get => target; set { target = value; input = null; } }

    // Cámara estable detrás del objetivo: sin mouse y siguiendo su giro con suavidad.
    public void UsarCamaraFija(bool fija, float suavidad = 5f)
    {
        girarConMouse = !fija;
        if (!fija) return;
        autoFollowBehind = true;
        autoFollowDelay = 0f;
        autoFollowSpeed = suavidad;
        pitch = startPitch;
    }
    public float UnitScale { get => unitScale; set => unitScale = Mathf.Max(0.0001f, value); }

    void OnEnable()
    {
        if (target != null) yaw = target.eulerAngles.y;
        pitch = startPitch;
        if (lockCursor && !PlayerInputReader.Blocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (input == null) input = target.GetComponentInParent<PlayerInputReader>();

        if (girarConMouse && input != null && !PlayerInputReader.Blocked)
        {
            Vector2 look = input.Look;
            if (look.sqrMagnitude > 0.0001f) lastLookTime = Time.time;
            look *= input.LookFromPointer ? mouseSensitivity : stickSensitivity * Time.deltaTime;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        }

        if (autoFollowBehind && Time.time - lastLookTime > autoFollowDelay)
            yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, autoFollowSpeed * Time.deltaTime);

        if (lockCursor && !PlayerInputReader.Blocked && Cursor.lockState != CursorLockMode.Locked
            && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + targetOffset * unitScale;
        float wanted = distance * unitScale;
        float actual = wanted;

        int count = Physics.SphereCastNonAlloc(pivot, collisionRadius * unitScale, rotation * Vector3.back, hits, wanted,
            collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(target)) continue;
            if (hits[i].distance > 0f) actual = Mathf.Min(actual, hits[i].distance);
        }

        transform.SetPositionAndRotation(pivot + rotation * Vector3.back * actual, rotation);
    }
}
