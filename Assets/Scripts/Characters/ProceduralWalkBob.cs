using UnityEngine;

// Movimiento "falso" para modelos SIN rig: rebote al caminar y balanceo lateral.
// Se apaga solo cuando el modelo ya tiene un Animator con controller (rig de Meshy).
// Debe apuntar al objeto visual (hijo), no a la raíz que se mueve.
public class ProceduralWalkBob : MonoBehaviour
{
    [Tooltip("Objeto visual del personaje (el modelo FBX, hijo de la raíz).")]
    [SerializeField] Transform visual;
    [SerializeField] CharacterAnimatorBridge source;

    [Header("Rebote (en metros reales)")]
    [SerializeField] float bobHeight = 0.04f;
    [Tooltip("Pasos por segundo a 1 m/s.")]
    [SerializeField] float stepsPerMeter = 1.8f;
    [Tooltip("Balanceo lateral en grados.")]
    [SerializeField] float swayAngle = 3f;
    [Tooltip("Inclinación hacia adelante al correr (grados por m/s).")]
    [SerializeField] float leanPerSpeed = 1.2f;
    [SerializeField] float unitScale = 1f;

    Vector3 basePosition;
    Quaternion baseRotation;
    float phase;
    float weight;

    public float UnitScale { get => unitScale; set => unitScale = Mathf.Max(0.0001f, value); }

    void Awake()
    {
        if (source == null) source = GetComponentInParent<CharacterAnimatorBridge>();
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        if (visual != null)
        {
            basePosition = visual.localPosition;
            baseRotation = visual.localRotation;
        }
    }

    void LateUpdate()
    {
        if (visual == null || source == null) return;

        if (source.HasAnimator)
        {
            // Ya hay animación real: deja el modelo en su pose original.
            visual.localPosition = basePosition;
            visual.localRotation = baseRotation;
            return;
        }

        float speed = source.CurrentSpeed;
        weight = Mathf.MoveTowards(weight, speed > 0.05f ? 1f : 0f, Time.deltaTime * 4f);
        phase += speed * stepsPerMeter * Mathf.PI * Time.deltaTime;

        // Factor de escala del padre para que el rebote esté en metros del mundo.
        float parentScale = visual.parent != null ? visual.parent.lossyScale.y : 1f;
        float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * unitScale / Mathf.Max(parentScale, 0.0001f);

        visual.localPosition = basePosition + Vector3.up * bob * weight;
        visual.localRotation =
            Quaternion.Euler(Mathf.Min(speed, 5f) * leanPerSpeed * weight, 0f, Mathf.Sin(phase) * swayAngle * weight) * baseRotation;
    }
}
