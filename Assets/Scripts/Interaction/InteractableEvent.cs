using UnityEngine;
using UnityEngine.Events;

// Interactuable genérico: ejecuta lo que conectes en el Inspector (abrir puerta, prender luz de prueba...).
// Sirve para probar el movimiento e interacción antes de tener los scripts eléctricos.
// El objeto (o un hijo) necesita un Collider.
public class InteractableEvent : MonoBehaviour, IInteractable
{
    [SerializeField] string prompt = "Usar";
    [SerializeField] bool singleUse;
    [SerializeField] UnityEvent onInteract = new UnityEvent();

    bool used;

    public string Prompt => prompt;

    public bool CanInteract(PlayerInteractor interactor) => isActiveAndEnabled && !(singleUse && used);

    public void Interact(PlayerInteractor interactor)
    {
        used = true;
        onInteract.Invoke();
    }
}
