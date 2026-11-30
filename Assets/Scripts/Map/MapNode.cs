using UnityEngine;

// Nodo de nivel en el mapa. Muestra si está bloqueado, disponible o completado.
public class MapNode : MonoBehaviour
{
    public enum NodeState { Locked, Available, Completed }

    [SerializeField] LevelDefinition level;
    [SerializeField] GameObject lockedVisual;     // candado
    [SerializeField] GameObject completedVisual;  // marca de completado

    public LevelDefinition Level => level;
    public NodeState State { get; private set; } = NodeState.Locked;

    // Punto al que llega el vehículo.
    public Vector3 Anchor => transform.position;

    public void SetState(NodeState newState)
    {
        State = newState;
        if (lockedVisual != null) lockedVisual.SetActive(newState == NodeState.Locked);
        if (completedVisual != null) completedVisual.SetActive(newState == NodeState.Completed);
    }
}
