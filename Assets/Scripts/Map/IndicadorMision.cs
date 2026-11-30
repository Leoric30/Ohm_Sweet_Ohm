using UnityEngine;
using UnityEngine.Events;

// Indicador flotante sobre la casa donde hay un trabajo eléctrico.
// Estructura esperada:
//   Indicador_<Casa>        <- este script (raíz: posición fija, sin giro ni escala)
//   └── Modelo              <- el FBX del marcador de Meshy (con su giro y escala propios)
// Anima solo al hijo "Modelo": flota, gira y pulsa. Cuando el electricista se acerca,
// dispara "alLlegar" y (opcionalmente) se oculta.
public class IndicadorMision : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Modelo visual del indicador (hijo). Vacío = primer hijo.")]
    public Transform modelo;
    [Tooltip("Casa a la que apunta este indicador (solo informativo y para el gizmo).")]
    public Transform casaObjetivo;
    [Tooltip("Nivel que se juega en esta casa. Opcional: se usará al iniciar la misión.")]
    public LevelDefinition nivel;

    [Header("Animación (metros reales)")]
    [Tooltip("Cuánto sube y baja el indicador.")]
    public float alturaFlotacion = 0.5f;
    [Tooltip("Ciclos de subida y bajada por segundo.")]
    public float velocidadFlotacion = 0.6f;
    [Tooltip("Grados por segundo que gira sobre su eje vertical. 0 = no gira.")]
    public float velocidadGiro = 60f;
    [Tooltip("Cuánto crece y se encoge (0.1 = ±10 %). 0 = sin pulso.")]
    [Range(0f, 0.5f)] public float pulso = 0.08f;

    [Header("Llegada del electricista")]
    [Tooltip("Distancia horizontal (metros reales) a la que se considera que el electricista llegó.")]
    public float radioLlegada = 4f;
    [Tooltip("Si está activo, el indicador se oculta cuando el electricista llega.")]
    public bool ocultarAlLlegar = true;
    [Tooltip("Se ejecuta una vez cuando el electricista llega (por ejemplo, mostrar el briefing del nivel).")]
    public UnityEvent alLlegar = new UnityEvent();

    [Header("Escala de la escena")]
    [Tooltip("Tamaño de una persona en la escena / 1.75 m. Con la ciudad a tamaño real es 1.")]
    public float escala = 1f;

    Vector3 posicionBase;
    Quaternion rotacionBase;
    Vector3 escalaBase;
    float anguloGiro;
    Transform electricista;
    bool llego;

    public bool Llego => llego;

    void Awake()
    {
        if (modelo == null && transform.childCount > 0) modelo = transform.GetChild(0);
        if (modelo != null)
        {
            posicionBase = modelo.localPosition;
            rotacionBase = modelo.localRotation;
            escalaBase = modelo.localScale;
        }
    }

    void Start()
    {
        // El electricista es el único con PlayerMovement en la escena.
        var jugador = FindAnyObjectByType<PlayerMovement>();
        if (jugador != null) electricista = jugador.transform;
    }

    void OnValidate()
    {
        escala = Mathf.Max(0.00001f, escala);
        radioLlegada = Mathf.Max(0f, radioLlegada);
    }

    void Update()
    {
        Animar();
        RevisarLlegada();
    }

    void Animar()
    {
        if (modelo == null) return;

        float t = Time.time;
        float subida = Mathf.Sin(t * velocidadFlotacion * Mathf.PI * 2f) * alturaFlotacion * escala;
        modelo.localPosition = posicionBase + Vector3.up * subida;

        anguloGiro = (anguloGiro + velocidadGiro * Time.deltaTime) % 360f;
        modelo.localRotation = Quaternion.AngleAxis(anguloGiro, Vector3.up) * rotacionBase;

        float factor = 1f + Mathf.Sin(t * 2f * Mathf.PI) * pulso;
        modelo.localScale = escalaBase * factor;
    }

    void RevisarLlegada()
    {
        if (llego || electricista == null) return;

        Vector3 diferencia = electricista.position - transform.position;
        diferencia.y = 0f;
        if (diferencia.magnitude > radioLlegada * escala) return;

        llego = true;
        alLlegar.Invoke();
        if (ocultarAlLlegar && modelo != null) modelo.gameObject.SetActive(false);
    }

    // Vuelve a mostrar el indicador (por ejemplo, si el jugador sale sin terminar el trabajo).
    public void Reiniciar()
    {
        llego = false;
        if (modelo != null) modelo.gameObject.SetActive(true);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, radioLlegada * escala);
        if (casaObjetivo != null) Gizmos.DrawLine(transform.position, casaObjetivo.position);
    }
}
