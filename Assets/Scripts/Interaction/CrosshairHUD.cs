using UnityEngine;

// Mira y aviso de interacción ("[E] Cambiar foco") dibujados con IMGUI.
// Es temporal: funciona sin Canvas ni fuentes. Después se puede reemplazar por UI con Canvas.
public class CrosshairHUD : MonoBehaviour
{
    [SerializeField] PlayerInteractor interactor;
    [SerializeField] Color crosshairColor = new Color(1f, 1f, 1f, 0.8f);
    [SerializeField] Color focusColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] int fontSize = 22;

    GUIStyle promptStyle;

    void Awake()
    {
        if (interactor == null) interactor = GetComponentInParent<PlayerInteractor>();
    }

    void OnGUI()
    {
        if (interactor == null || PlayerInputReader.Blocked) return;

        string prompt = interactor.CurrentPrompt;
        bool focused = prompt != null;

        float size = focused ? 8f : 4f;
        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        var old = GUI.color;
        GUI.color = focused ? focusColor : crosshairColor;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), Texture2D.whiteTexture);
        GUI.color = old;

        if (!focused) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold
            };
            promptStyle.normal.textColor = Color.white;
        }

        string text = $"[{interactor.Input.InteractKeyName}] {prompt}";
        var rect = new Rect(0f, center.y + 30f, Screen.width, 40f);

        // Sombra para que se lea sobre paredes claras.
        var shadow = new GUIStyle(promptStyle);
        shadow.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, shadow);
        GUI.Label(rect, text, promptStyle);
    }
}
