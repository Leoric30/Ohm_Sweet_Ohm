using UnityEngine;

// Permite al electricista subir a la camioneta, manejarla por la ciudad y bajarse.
//   Junto a la camioneta: [E] Subir a la camioneta   (lo detecta PlayerInteractor)
//   Manejando: W acelerar · S frenar/reversa · A/D girar · Espacio freno · E bajar
//   La cámara se queda estable detrás de la camioneta (camaraFija).
// Al subir, el electricista se oculta y viaja dentro de la camioneta (su posición la sigue,
// así los indicadores de las casas también detectan cuando llega en camioneta).
// Al bajar, aparece a un costado de la camioneta, en un lugar libre.
[RequireComponent(typeof(VehicleController))]
[RequireComponent(typeof(PlayerInputReader))]
public class ConducirCamioneta : MonoBehaviour, IInteractable
{
    [Header("Referencias")]
    [Tooltip("Cámara que sigue a la camioneta mientras se maneja. Debe empezar desactivada.")]
    public Camera camaraConduccion;
    [Tooltip("Electricista (objeto con PlayerMovement). Vacío = se busca en la escena.")]
    public PlayerMovement electricista;

    [Header("Subir y bajar")]
    [Tooltip("Texto que aparece al mirar la camioneta.")]
    public string textoSubir = "Subir a la camioneta";
    [Tooltip("Velocidad máxima (m/s reales) a la que se permite bajar. Más rápido hay que frenar primero.")]
    public float velocidadMaximaParaBajar = 1.5f;
    [Tooltip("Espacio libre (metros reales) entre la camioneta y el electricista al bajar.")]
    public float separacionAlBajar = 0.8f;
    [Tooltip("Tiempo (segundos) tras subir en el que E no baja, para que la misma tecla no lo saque de inmediato.")]
    public float esperaTrasSubir = 0.4f;

    [Header("Manejo")]
    [Tooltip("Velocidad máxima en km/h. El electricista camina a ~9 km/h.")]
    public float velocidadMaximaKmh = 80f;
    [Tooltip("Aceleración en m/s². Más alto = arranca más rápido.")]
    public float aceleracion = 9f;
    [Tooltip("Activado = la cámara se queda estable detrás de la camioneta y el mouse no la mueve.")]
    public bool camaraFija = true;

    [Header("Interfaz")]
    [Tooltip("Muestra los controles en pantalla mientras se maneja.")]
    public bool mostrarAyuda = true;

    [Header("Escala de la escena")]
    [Tooltip("Tamaño de una persona en la escena / 1.75 m. Con la ciudad a tamaño real es 1.")]
    public float escala = 1f;

    VehicleController vehiculo;
    PlayerInputReader entrada;
    Transform padreOriginal;
    float horaSubida;
    float medioAncho, medioLargo;
    string aviso;
    float finAviso;
    GUIStyle estilo;

    public bool Conduciendo { get; private set; }

    public string Prompt => textoSubir;

    public bool CanInteract(PlayerInteractor interactor) => isActiveAndEnabled && !Conduciendo;

    public void Interact(PlayerInteractor interactor)
    {
        var jugador = interactor.GetComponent<PlayerMovement>();
        if (jugador != null) Subir(jugador);
    }

    void Awake()
    {
        vehiculo = GetComponent<VehicleController>();
        entrada = GetComponent<PlayerInputReader>();

        // Estacionada hasta que alguien suba.
        vehiculo.PlayerDriving = false;
        vehiculo.Stop();
        vehiculo.ConfigurarVelocidad(velocidadMaximaKmh / 3.6f, aceleracion);

        if (camaraConduccion != null)
        {
            camaraConduccion.eventMask = 0; // sin rayo automático de OnMouse* (evita cierres con modelos pesados)
            var seguir = camaraConduccion.GetComponent<FollowCamera>();
            if (seguir != null) seguir.UsarCamaraFija(camaraFija);
            camaraConduccion.gameObject.SetActive(false);
        }

        // Tamaño de la camioneta en el piso (la raíz está alineada con su largo).
        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            medioAncho = Mathf.Min(b.extents.x, b.extents.z);
            medioLargo = Mathf.Max(b.extents.x, b.extents.z);
        }
    }

    void Start()
    {
        if (electricista == null) electricista = FindAnyObjectByType<PlayerMovement>();
    }

    void Update()
    {
        if (!Conduciendo || Time.time - horaSubida < esperaTrasSubir) return;
        if (!entrada.InteractPressed) return;

        if (Mathf.Abs(vehiculo.Speed) > velocidadMaximaParaBajar)
            Avisar("Frena (Espacio) para poder bajar");
        else
            Bajar();
    }

    public void Subir(PlayerMovement jugador)
    {
        if (Conduciendo || jugador == null) return;

        electricista = jugador;
        padreOriginal = jugador.transform.parent;
        jugador.transform.SetParent(transform, true);   // viaja con la camioneta
        jugador.gameObject.SetActive(false);             // oculta su modelo, cámara y control

        if (camaraConduccion != null) camaraConduccion.gameObject.SetActive(true);
        vehiculo.PlayerDriving = true;

        Conduciendo = true;
        horaSubida = Time.time;
    }

    public void Bajar()
    {
        if (!Conduciendo || electricista == null) return;

        vehiculo.PlayerDriving = false;
        vehiculo.Stop();

        Vector3 destino = BuscarLugarParaBajar();
        Vector3 adelante = transform.forward; adelante.y = 0f;
        Quaternion mirada = adelante.sqrMagnitude > 0.001f ? Quaternion.LookRotation(adelante.normalized) : Quaternion.identity;

        electricista.transform.SetParent(padreOriginal, true);
        electricista.gameObject.SetActive(true);
        electricista.Teleport(destino, mirada);

        if (camaraConduccion != null) camaraConduccion.gameObject.SetActive(false);
        Conduciendo = false;
    }

    // Prueba a la izquierda (lado del conductor), derecha, atrás y adelante; usa el primer lugar libre.
    Vector3 BuscarLugarParaBajar()
    {
        var cc = electricista.GetComponent<CharacterController>();
        float altura = cc != null ? cc.height * electricista.transform.lossyScale.y : 1.75f * escala;
        float radio = cc != null ? cc.radius * electricista.transform.lossyScale.x : 0.3f * escala;
        float separacion = separacionAlBajar * escala + radio;

        var opciones = new[]
        {
            -transform.right * (medioAncho + separacion),
             transform.right * (medioAncho + separacion),
            -transform.forward * (medioLargo + separacion),
             transform.forward * (medioLargo + separacion),
        };

        Vector3 primera = transform.position + opciones[0];
        foreach (var desplazamiento in opciones)
        {
            Vector3 p = transform.position + desplazamiento;

            // Apoya en el piso.
            if (Physics.Raycast(p + Vector3.up * altura * 2f, Vector3.down, out RaycastHit piso, altura * 5f, ~0, QueryTriggerInteraction.Ignore)
                && !piso.collider.transform.IsChildOf(transform))
                p.y = piso.point.y;

            // ¿Cabe el electricista sin tocar paredes ni la camioneta?
            Vector3 abajo = p + Vector3.up * (radio + 0.05f * altura);
            Vector3 arriba = p + Vector3.up * (altura - radio);
            if (!Physics.CheckCapsule(abajo, arriba, radio, ~0, QueryTriggerInteraction.Ignore))
                return p + Vector3.up * 0.02f * altura;

            if (desplazamiento == opciones[0]) primera = p;
        }

        return primera + Vector3.up * 0.02f * altura; // sin lugar libre: lado del conductor
    }

    void Avisar(string texto)
    {
        aviso = texto;
        finAviso = Time.time + 1.5f;
    }

    void OnGUI()
    {
        if (!Conduciendo || !mostrarAyuda || PlayerInputReader.Blocked) return;

        if (estilo == null)
        {
            estilo = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            estilo.normal.textColor = Color.white;
        }

        string texto = $"Camioneta  {Mathf.Abs(vehiculo.Speed) * 3.6f:0} km/h\n" +
                       "W acelerar · S frenar/reversa · A/D girar · Espacio freno de mano · E bajar";
        GUI.Label(new Rect(16, Screen.height - 70, 700, 60), texto, estilo);

        if (aviso != null && Time.time < finAviso)
            GUI.Label(new Rect(16, Screen.height - 100, 700, 30), aviso, estilo);
    }
}
