using UnityEngine;

// Algo que el jugador puede controlar: el electricista en primera persona, un NPC o la camioneta.
// ControlSwitcher activa uno a la vez: prende sus scripts de control y su cámara, y apaga los demás.
public class ControlTarget : MonoBehaviour
{
    [SerializeField] string displayName = "Personaje";
    [Tooltip("Cámara de este objetivo (se activa solo cuando está controlado).")]
    [SerializeField] Camera controlCamera;
    [Tooltip("Scripts que solo deben correr cuando el jugador lo controla (movimiento, mirar, interactuar).")]
    [SerializeField] Behaviour[] whenControlled = new Behaviour[0];
    [Tooltip("Scripts que corren cuando NO lo controla el jugador (ruta automática, paseo del NPC).")]
    [SerializeField] Behaviour[] whenIdle = new Behaviour[0];

    public string DisplayName => displayName;
    public bool IsControlled { get; private set; }

    public void SetControlled(bool controlled)
    {
        IsControlled = controlled;

        foreach (var b in whenControlled) if (b != null) b.enabled = controlled;
        foreach (var b in whenIdle) if (b != null) b.enabled = !controlled;

        if (controlCamera != null) controlCamera.gameObject.SetActive(controlled);

        // La camioneta sin conductor no responde al teclado.
        var vehicle = GetComponent<VehicleController>();
        if (vehicle != null)
        {
            var follower = GetComponent<VehicleRouteFollower>();
            vehicle.PlayerDriving = controlled;
            if (!controlled && (follower == null || !follower.enabled)) vehicle.Stop();
        }
    }
}
