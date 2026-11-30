using System;
using UnityEngine;

// Lanza un rayo desde el centro de la cámara. Si toca un IInteractable dentro del alcance,
// lo marca como objetivo y lo usa al presionar Interact (E).
[RequireComponent(typeof(PlayerInputReader))]
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] Camera viewCamera;
    [Tooltip("Alcance del brazo en metros.")]
    [SerializeField] float range = 2.2f;
    [SerializeField] LayerMask mask = ~0;
    [Tooltip("Ignore = los triggers (zonas invisibles) no bloquean el rayo.")]
    [SerializeField] QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
    [Tooltip("Apaga el rayo automático de Unity para OnMouseDown/OnMouseOver (eventMask = 0). " +
             "El juego no lo usa, y con modelos de Meshy muy pesados puede cerrar Unity.")]
    [SerializeField] bool desactivarEventosMouseDeCamara = true;

    PlayerInputReader input;

    public IInteractable Current { get; private set; }
    public Vector3 CurrentPoint { get; private set; }
    public PlayerInputReader Input => input;

    // Se dispara cuando cambia el objeto enfocado (para resaltar o mostrar el aviso).
    public event Action<IInteractable> FocusChanged;

    public string CurrentPrompt =>
        IsAlive(Current) && Current.CanInteract(this) ? Current.Prompt : null;

    void Awake()
    {
        input = GetComponent<PlayerInputReader>();
        if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
        if (viewCamera != null && desactivarEventosMouseDeCamara) viewCamera.eventMask = 0;
    }

    void Update()
    {
        if (PlayerInputReader.Blocked || viewCamera == null)
        {
            SetFocus(null);
            return;
        }

        IInteractable found = null;
        Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out RaycastHit hit, range, mask, triggers))
        {
            found = hit.collider.GetComponentInParent<IInteractable>();
            CurrentPoint = hit.point;
        }

        SetFocus(found);

        if (IsAlive(Current) && input.InteractPressed && Current.CanInteract(this))
            Current.Interact(this);
    }

    void SetFocus(IInteractable target)
    {
        if (!IsAlive(target)) target = null;
        if (ReferenceEquals(target, Current)) return;

        Current = target;
        FocusChanged?.Invoke(Current);
    }

    // Un MonoBehaviour destruido no es null para C#, pero sí para Unity.
    static bool IsAlive(IInteractable i) =>
        i != null && !(i is UnityEngine.Object o && o == null);
}
