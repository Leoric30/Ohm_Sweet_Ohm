using UnityEngine;

// Puerta de una casa: al acercarse aparece "[E] Entrar a la casa" y el electricista se coloca adentro;
// adentro, junto a la puerta, aparece "[E] Salir de la casa".
// Funciona por cercanía (no hay que apuntarle). Si el electricista está mirando otro objeto
// interactuable (por ejemplo el socket), la tecla E es para ese objeto y no para la puerta.
//   Puerta_<Casa>        <- este script, en el centro de la puerta
//   ├── PuntoExterior    <- donde aparece al salir (afuera, frente a la puerta)
//   └── PuntoInterior    <- donde aparece al entrar (adentro, frente a la puerta)
public class PuertaCasa : MonoBehaviour
{
    [Header("Puntos")]
    [Tooltip("Lugar afuera de la puerta. Ahí aparece el electricista al salir.")]
    public Transform puntoExterior;
    [Tooltip("Lugar adentro de la casa. Ahí aparece el electricista al entrar.")]
    public Transform puntoInterior;

    [Header("Interacción")]
    [Tooltip("Nombre que aparece en el aviso, por ejemplo 'la casa' o 'la casa de piedra'.")]
    public string nombreCasa = "la casa";
    [Tooltip("Distancia (metros reales) a cada punto para que aparezca la opción de entrar o salir.")]
    public float radio = 2f;
    [Tooltip("Oscurece la pantalla un instante al cruzar la puerta.")]
    public bool fundidoANegro = true;

    [Header("Escala de la escena")]
    [Tooltip("Tamaño de una persona en la escena / 1.75 m. Con la ciudad a tamaño real es 1.")]
    public float escala = 1f;

    enum Zona { Ninguna, Afuera, Adentro }

    PlayerMovement jugador;
    PlayerInteractor interactor;
    PlayerInputReader entrada;
    Zona zona;
    float fundido;
    GUIStyle estilo;

    public bool JugadorAdentro { get; private set; }

    void Start() => BuscarJugador();

    void BuscarJugador()
    {
        jugador = FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        if (jugador == null) return;
        interactor = jugador.GetComponent<PlayerInteractor>();
        entrada = jugador.GetComponent<PlayerInputReader>();
    }

    void Update()
    {
        fundido = Mathf.MoveTowards(fundido, 0f, Time.deltaTime * 2.5f);
        zona = CalcularZona();
        if (zona == Zona.Ninguna || entrada == null || !entrada.InteractPressed) return;
        if (MirandoOtroObjeto()) return;

        if (zona == Zona.Afuera) Entrar();
        else Salir();
    }

    Zona CalcularZona()
    {
        if (jugador == null) BuscarJugador();
        // A pie, con control (no en la camioneta ni arriba de la escalera).
        if (jugador == null || !jugador.isActiveAndEnabled || !jugador.CanMove) return Zona.Ninguna;
        if (puntoExterior == null || puntoInterior == null) return Zona.Ninguna;

        Vector3 p = jugador.transform.position;
        if (Cerca(p, puntoExterior.position)) return Zona.Afuera;
        if (Cerca(p, puntoInterior.position)) return Zona.Adentro;
        return Zona.Ninguna;
    }

    bool Cerca(Vector3 jugadorPos, Vector3 punto)
    {
        Vector3 d = jugadorPos - punto;
        if (Mathf.Abs(d.y) > 2f * escala) return false; // otro piso
        d.y = 0f;
        return d.magnitude <= radio * escala;
    }

    bool MirandoOtroObjeto() => interactor != null && interactor.CurrentPrompt != null;

    public void Entrar()
    {
        Cruzar(puntoInterior, puntoInterior.position - puntoExterior.position);
        JugadorAdentro = true;
    }

    public void Salir()
    {
        Cruzar(puntoExterior, puntoExterior.position - puntoInterior.position);
        JugadorAdentro = false;
    }

    void Cruzar(Transform destino, Vector3 mirarHacia)
    {
        if (jugador == null || destino == null) return;
        mirarHacia.y = 0f;
        Quaternion giro = mirarHacia.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(mirarHacia.normalized) : jugador.transform.rotation;
        jugador.Teleport(destino.position + Vector3.up * 0.02f * escala, giro);
        if (fundidoANegro) fundido = 1f;
    }

    void OnGUI()
    {
        if (fundido > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, fundido);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (zona == Zona.Ninguna || PlayerInputReader.Blocked || MirandoOtroObjeto()) return;

        if (estilo == null)
        {
            estilo = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
            estilo.normal.textColor = Color.white;
        }

        string tecla = entrada != null ? entrada.InteractKeyName : "E";
        string texto = zona == Zona.Afuera ? $"[{tecla}] Entrar a {nombreCasa}" : $"[{tecla}] Salir de {nombreCasa}";
        var rect = new Rect(0f, Screen.height * 0.5f + 30f, Screen.width, 40f);

        var sombra = new GUIStyle(estilo);
        sombra.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), texto, sombra);
        GUI.Label(rect, texto, estilo);
    }

    void OnDrawGizmos()
    {
        if (puntoExterior == null || puntoInterior == null) return;
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(puntoExterior.position, radio * escala);
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        Gizmos.DrawWireSphere(puntoInterior.position, radio * escala);
        Gizmos.color = Color.white;
        Gizmos.DrawLine(puntoExterior.position, puntoInterior.position);
    }
}
