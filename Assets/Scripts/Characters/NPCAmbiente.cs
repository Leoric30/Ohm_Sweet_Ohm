using UnityEngine;
using UnityEngine.AI;

// NPC de ambiente que se mueve solo por la ciudad con NavMeshAgent.
//   Paseo:  elige un punto aleatorio alcanzable dentro de un radio y camina hacia él.
//   Espera: se queda quieto un tiempo aleatorio y luego vuelve a pasear.
// La animación la maneja CharacterAnimatorBridge (envía "Velocidad" al Animator si existe).
// El electricista NUNCA debe tener este componente: lo controla el jugador.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(CharacterAnimatorBridge))]
public class NPCAmbiente : MonoBehaviour
{
    public enum Estado { Espera, Paseo }

    [Header("Paseo")]
    [Tooltip("Radio (en metros reales) alrededor del punto de inicio donde el NPC elige destinos.")]
    public float radioPaseo = 25f;
    [Tooltip("Velocidad al caminar en metros reales por segundo. Una persona camina a ~1.3 m/s.")]
    public float velocidadCaminata = 1.3f;
    [Tooltip("Intentos para encontrar un punto alcanzable antes de rendirse y volver a esperar.")]
    public int intentosPorDestino = 15;
    [Tooltip("Si está activo, el NPC pasea alrededor de donde está ahora, no del punto de inicio.")]
    public bool pasearDesdePosicionActual;

    [Header("Espera")]
    [Tooltip("Tiempo mínimo (segundos) que el NPC se queda quieto entre paseos.")]
    public float esperaMinima = 2f;
    [Tooltip("Tiempo máximo (segundos) que el NPC se queda quieto entre paseos.")]
    public float esperaMaxima = 6f;

    [Header("Seguridad")]
    [Tooltip("Si tarda más que esto (segundos) en llegar, abandona el destino. Evita NPC atorados.")]
    public float tiempoMaximoPaseo = 40f;

    [Header("Escala de la escena")]
    [Tooltip("Tamaño del NPC en la escena / 1.75 m. Lo calcula el menú Electricista > Ciudad. " +
             "Convierte metros reales a unidades de la escena.")]
    public float escala = 1f;

    NavMeshAgent agente;
    Vector3 origen;
    float finEspera;
    float inicioPaseo;
    bool avisoSinNavMesh;
    NavMeshPath ruta; // se crea en Awake: Unity no permite crearlo al declarar la variable

    public Estado EstadoActual { get; private set; } = Estado.Espera;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        origen = transform.position;
        ruta = new NavMeshPath();
    }

    void Start()
    {
        agente.speed = velocidadCaminata * escala;
        agente.acceleration = 8f * escala;
        agente.angularSpeed = 360f;
        agente.stoppingDistance = 0.3f * escala;
        agente.autoBraking = true;
        EntrarEnEspera();
    }

    void OnValidate()
    {
        esperaMaxima = Mathf.Max(esperaMinima, esperaMaxima);
        radioPaseo = Mathf.Max(0.5f, radioPaseo);
        escala = Mathf.Max(0.00001f, escala);
    }

    void Update()
    {
        if (!agente.isOnNavMesh)
        {
            if (!avisoSinNavMesh)
            {
                Debug.LogWarning($"NPCAmbiente '{name}': no está sobre el NavMesh. Hornea el NavMeshSurface de la ciudad.", this);
                avisoSinNavMesh = true;
            }
            return;
        }

        switch (EstadoActual)
        {
            case Estado.Espera:
                if (Time.time >= finEspera) IntentarPasear();
                break;

            case Estado.Paseo:
                if (Llego() || Time.time - inicioPaseo > tiempoMaximoPaseo) EntrarEnEspera();
                break;
        }
    }

    void IntentarPasear()
    {
        if (BuscarDestino(out Vector3 destino) && agente.SetDestination(destino))
        {
            EstadoActual = Estado.Paseo;
            inicioPaseo = Time.time;
            agente.isStopped = false;
        }
        else
        {
            EntrarEnEspera(); // no encontró destino: vuelve a intentar después
        }
    }

    void EntrarEnEspera()
    {
        EstadoActual = Estado.Espera;
        if (agente.isOnNavMesh)
        {
            agente.isStopped = true;
            agente.ResetPath();
        }
        finEspera = Time.time + Random.Range(esperaMinima, esperaMaxima);
    }

    bool Llego()
    {
        if (agente.pathPending) return false;
        if (agente.pathStatus == NavMeshPathStatus.PathInvalid) return true;
        return agente.remainingDistance <= agente.stoppingDistance + 0.05f * escala;
    }

    // Solo acepta puntos con ruta completa: evita techos de edificios o islas sin conexión.
    bool BuscarDestino(out Vector3 destino)
    {
        Vector3 centro = pasearDesdePosicionActual ? transform.position : origen;
        float radio = radioPaseo * escala;

        for (int i = 0; i < intentosPorDestino; i++)
        {
            Vector2 r = Random.insideUnitCircle * radio;
            Vector3 candidato = centro + new Vector3(r.x, 0f, r.y);

            if (!NavMesh.SamplePosition(candidato, out NavMeshHit punto, 2f * escala, agente.areaMask)) continue;
            if (!agente.CalculatePath(punto.position, ruta) || ruta.status != NavMeshPathStatus.PathComplete) continue;

            destino = punto.position;
            return true;
        }

        destino = transform.position;
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
        Vector3 centro = Application.isPlaying && !pasearDesdePosicionActual ? origen : transform.position;
        Gizmos.DrawWireSphere(centro, radioPaseo * escala);
    }
}
