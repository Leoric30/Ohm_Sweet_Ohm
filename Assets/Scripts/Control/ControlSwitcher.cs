using UnityEngine;
using UnityEngine.InputSystem;

// Cambia qué se controla con la tecla Tab (o el botón Select del control):
// electricista en primera persona -> NPC -> camioneta -> ...
// Muestra arriba a la izquierda qué se está controlando.
public class ControlSwitcher : MonoBehaviour
{
    [SerializeField] ControlTarget[] targets = new ControlTarget[0];
    [SerializeField] int startIndex;
    [SerializeField] bool showLabel = true;

    int current = -1;

    public ControlTarget Current => current >= 0 && current < targets.Length ? targets[current] : null;

    void Start()
    {
        if (targets.Length == 0) targets = FindObjectsByType<ControlTarget>();
        for (int i = 0; i < targets.Length; i++) if (targets[i] != null) targets[i].SetControlled(false);
        Select(Mathf.Clamp(startIndex, 0, Mathf.Max(0, targets.Length - 1)));
    }

    void Update()
    {
        if (PlayerInputReader.Blocked || targets.Length < 2) return;

        bool pressed = (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);
        if (pressed) Select((current + 1) % targets.Length);
    }

    public void Select(int index)
    {
        if (targets.Length == 0) return;
        if (Current != null) Current.SetControlled(false);
        current = index;
        if (Current != null) Current.SetControlled(true);
    }

    void OnGUI()
    {
        if (!showLabel || Current == null || PlayerInputReader.Blocked) return;
        GUI.Label(new Rect(12, 10, 600, 24), $"Controlando: {Current.DisplayName}   (Tab para cambiar)");
    }
}
