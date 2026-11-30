// Todo objeto con el que el jugador puede interactuar (foco, apagador, contacto, interruptor,
// herramienta en el piso, puerta...). PlayerInteractor lo busca en el collider que está mirando
// o en cualquiera de sus padres.
public interface IInteractable
{
    // Texto corto que aparece junto a la tecla, p. ej. "Cambiar foco".
    string Prompt { get; }

    // false = se ve el objeto pero no se muestra el aviso ni se puede usar ahora.
    bool CanInteract(PlayerInteractor interactor);

    void Interact(PlayerInteractor interactor);
}
