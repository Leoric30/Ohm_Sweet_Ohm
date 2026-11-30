using UnityEngine;

// Componente pequeño para cada objeto de la misión que el electricista puede tocar con E
// (el foco nuevo, la escalera y el socket). No tiene lógica propia: le pregunta a MisionFoco
// qué texto mostrar y qué hacer. Necesita un Collider en este objeto o en sus hijos.
public class InteraccionMision : MonoBehaviour, IInteractable
{
    [Tooltip("Misión que controla este objeto.")]
    public MisionFoco mision;
    [Tooltip("Qué objeto de la misión es este.")]
    public MisionFoco.Objetivo objetivo;

    public string Prompt => mision != null ? mision.TextoPara(objetivo) : "";

    public bool CanInteract(PlayerInteractor interactor) =>
        mision != null && isActiveAndEnabled && mision.PuedeInteractuar(objetivo);

    public void Interact(PlayerInteractor interactor)
    {
        if (mision != null) mision.Interactuar(objetivo, interactor);
    }
}
