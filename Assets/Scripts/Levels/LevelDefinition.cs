using UnityEngine;

// Datos de un nivel. Se crea como asset desde Create > Juego > Nivel.
[CreateAssetMenu(menuName = "Juego/Nivel", fileName = "Nivel")]
public class LevelDefinition : ScriptableObject
{
    public string levelId = "nivel_01";
    public string displayName = "Cambio de foco";
    [TextArea] public string briefing = "Reseña del cliente...";
    [Range(1, 5)] public int difficulty = 1;

    [Tooltip("Certificación requerida. Vacío = sin requisito.")]
    public string requiredCertification = "";

    [Tooltip("Herramientas necesarias (ids). Ej: multimetro_basico")]
    public string[] requiredTools = System.Array.Empty<string>();

    [Tooltip("Watts que se cobran al desbloquear el nivel.")]
    public int wattsCost = 0;

    [Tooltip("Monedas que paga el trabajo al completarlo.")]
    public int coinReward = 50;

    [Tooltip("Herramienta que se entrega como recompensa. Vacío = ninguna.")]
    public string toolReward = "";
}
