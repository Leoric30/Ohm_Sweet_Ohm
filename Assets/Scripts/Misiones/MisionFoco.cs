using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Misión: cambiar el foco del socket colgante de la casa.
//   1. Tomar un foco nuevo (junto a la camioneta).
//   2. Tomar la escalera (junto a la camioneta).
//   3. Colocar la escalera debajo del socket (mirar el socket y presionar E).
//   4. Subir a la escalera (E sobre la escalera).
//   5. Enroscar el foco (mirar el socket y presionar E): animación de enroscado.
//   6. El foco enciende. Bajar de la escalera con Espacio.
// La lógica vive aquí; los objetos tocables solo tienen InteraccionMision.
public class MisionFoco : MonoBehaviour
{
    public enum Objetivo { Foco, Escalera, Socket }

    [Header("Objetos de la misión")]
    [Tooltip("Foco nuevo que el electricista recoge (se oculta al tomarlo).")]
    public GameObject focoParaRecoger;
    [Tooltip("Escalera completa (raíz con collider). Se oculta al cargarla y aparece al colocarla.")]
    public GameObject escalera;
    [Tooltip("Punto en el piso, debajo del socket, donde se coloca la escalera.")]
    public Transform puntoEscalera;
    [Tooltip("Foco ya colocado en el socket (empieza oculto; aparece con la animación de enroscar).")]
    public Transform focoInstalado;
    [Tooltip("Luz que se enciende al terminar de enroscar.")]
    public Light luz;

    [Header("Escalera (metros reales)")]
    [Tooltip("Altura del peldaño donde se para el electricista al subir.")]
    public float alturaPeldano = 0.9f;

    [Header("Animación de enroscar")]
    [Tooltip("Segundos que tarda en enroscarse el foco.")]
    public float duracionEnroscado = 2.5f;
    [Tooltip("Vueltas que da el foco al enroscarse.")]
    public float vueltas = 3f;
    [Tooltip("Cuánto sube el foco mientras se enrosca (metros reales).")]
    public float recorridoEnroscado = 0.04f;

    [Header("Luz")]
    public Color colorLuz = new Color(1f, 0.82f, 0.55f);
    [Tooltip("Intensidad de la luz del foco encendido.")]
    public float intensidadLuz = 3f;
    [Tooltip("Brillo del vidrio del foco encendido.")]
    public float brilloFoco = 4f;

    [Header("Interfaz")]
    public string titulo = "Misión: cambiar el foco";
    [Tooltip("Muestra la instrucción del paso actual arriba a la izquierda.")]
    public bool mostrarInstrucciones = true;

    [Header("Al completar")]
    public UnityEvent alCompletar = new UnityEvent();

    [Header("Escala de la escena")]
    [Tooltip("Tamaño de una persona en la escena / 1.75 m. Con la ciudad a tamaño real es 1.")]
    public float escala = 1f;

    bool llevaFoco, llevaEscalera, escaleraColocada, enEscalera, enroscando, focoPuesto;
    PlayerMovement jugador;
    PlayerInputReader entradaJugador;
    Vector3 posicionAntesDeSubir;
    Collider[] collidersEscalera;
    GUIStyle estiloTitulo, estiloTexto;

    public bool Completada => focoPuesto;

    void Start()
    {
        if (focoInstalado != null) focoInstalado.gameObject.SetActive(false);
        if (luz != null) luz.enabled = false;
        if (escalera != null) collidersEscalera = escalera.GetComponentsInChildren<Collider>(true);
    }

    void Update()
    {
        // Bajar de la escalera con Espacio (o C). Mientras está arriba no hay gravedad ni movimiento.
        if (!enEscalera || enroscando || entradaJugador == null) return;
        if (entradaJugador.JumpPressed || entradaJugador.CrouchPressed) BajarEscalera();
    }

    // ---------- Lo que pregunta InteraccionMision ----------

    public string TextoPara(Objetivo o)
    {
        switch (o)
        {
            case Objetivo.Foco: return "Tomar foco nuevo";
            case Objetivo.Escalera: return escaleraColocada ? "Subir a la escalera" : "Tomar la escalera";
            case Objetivo.Socket: return enEscalera ? "Enroscar el foco" : "Colocar la escalera aquí";
        }
        return "";
    }

    public bool PuedeInteractuar(Objetivo o)
    {
        if (enroscando) return false;
        switch (o)
        {
            case Objetivo.Foco: return !llevaFoco && !focoPuesto;
            case Objetivo.Escalera: return !llevaEscalera && !enEscalera;
            case Objetivo.Socket:
                if (enEscalera) return llevaFoco && !focoPuesto;
                return llevaEscalera && !escaleraColocada;
        }
        return false;
    }

    public void Interactuar(Objetivo o, PlayerInteractor quien)
    {
        if (!PuedeInteractuar(o)) return;
        var mov = quien != null ? quien.GetComponent<PlayerMovement>() : null;

        switch (o)
        {
            case Objetivo.Foco:
                llevaFoco = true;
                if (focoParaRecoger != null) focoParaRecoger.SetActive(false);
                break;

            case Objetivo.Escalera:
                if (escaleraColocada) SubirEscalera(mov);
                else
                {
                    llevaEscalera = true;
                    escalera.SetActive(false);
                }
                break;

            case Objetivo.Socket:
                if (enEscalera) StartCoroutine(Enroscar());
                else ColocarEscalera();
                break;
        }
    }

    // ---------- Pasos ----------

    void ColocarEscalera()
    {
        if (escalera == null || puntoEscalera == null) return;
        escalera.transform.position = puntoEscalera.position;
        escalera.SetActive(true);
        llevaEscalera = false;
        escaleraColocada = true;
    }

    void SubirEscalera(PlayerMovement mov)
    {
        if (mov == null || puntoEscalera == null) return;
        jugador = mov;
        entradaJugador = mov.GetComponent<PlayerInputReader>();
        posicionAntesDeSubir = mov.transform.position;

        // Sin colisión de la escalera mientras está arriba (el electricista queda "parado" en el peldaño).
        foreach (var c in collidersEscalera) c.enabled = false;

        Vector3 peldano = puntoEscalera.position + Vector3.up * alturaPeldano * escala;
        mov.Teleport(peldano, mov.transform.rotation);
        mov.CanMove = false;
        mov.Gravedad = false;
        enEscalera = true;
    }

    void BajarEscalera()
    {
        if (jugador == null) return;
        jugador.Teleport(posicionAntesDeSubir, jugador.transform.rotation);
        jugador.CanMove = true;
        jugador.Gravedad = true;
        foreach (var c in collidersEscalera) c.enabled = true;
        enEscalera = false;
    }

    IEnumerator Enroscar()
    {
        if (focoInstalado == null) yield break;
        enroscando = true;

        // Posición y giro finales (dentro del socket); empieza un poco más abajo y sube girando.
        Vector3 posFinal = focoInstalado.position;
        Quaternion rotFinal = focoInstalado.rotation;
        Vector3 posInicio = posFinal - Vector3.up * recorridoEnroscado * escala;
        focoInstalado.gameObject.SetActive(true);

        for (float t = 0f; t < duracionEnroscado; t += Time.deltaTime)
        {
            float k = t / duracionEnroscado;
            float suave = k * k * (3f - 2f * k); // empieza y termina despacio
            focoInstalado.position = Vector3.Lerp(posInicio, posFinal, suave);
            focoInstalado.rotation = Quaternion.AngleAxis(vueltas * 360f * suave, Vector3.up) * rotFinal;
            yield return null;
        }
        focoInstalado.SetPositionAndRotation(posFinal, rotFinal);

        llevaFoco = false;
        focoPuesto = true;
        enroscando = false;

        yield return Encender();
        alCompletar.Invoke();
    }

    IEnumerator Encender()
    {
        // Pequeño parpadeo antes de quedarse encendido.
        float[] parpadeo = { 0.08f, 0.06f, 0.1f };
        for (int i = 0; i < parpadeo.Length; i++)
        {
            AplicarLuz(i % 2 == 0);
            yield return new WaitForSeconds(parpadeo[i]);
        }
        AplicarLuz(true);
    }

    void AplicarLuz(bool encendido)
    {
        if (luz != null)
        {
            luz.color = colorLuz;
            luz.intensity = intensidadLuz;
            luz.enabled = encendido;
        }

        if (focoInstalado == null) return;
        foreach (var r in focoInstalado.GetComponentsInChildren<Renderer>())
        {
            var mat = r.material; // copia propia del foco
            if (encendido)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", colorLuz * brilloFoco);
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
            }
        }
    }

    // ---------- Instrucciones en pantalla ----------

    string Instruccion()
    {
        if (focoPuesto) return enEscalera ? "¡El foco enciende! Baja de la escalera con Espacio." : "¡Misión completada! El foco funciona.";
        if (enroscando) return "Enroscando el foco...";
        if (!llevaFoco && !focoPuesto) return "Toma un foco nuevo (está junto a la camioneta).";
        if (!escaleraColocada && !llevaEscalera) return "Toma la escalera (está junto a la camioneta).";
        if (llevaEscalera) return "Entra a la casa, mira el socket del techo y presiona E para colocar la escalera.";
        if (!enEscalera) return "Mira la escalera y presiona E para subir.";
        return "Mira el socket y presiona E para enroscar el foco.  (Espacio: bajar)";
    }

    void OnGUI()
    {
        if (!mostrarInstrucciones || PlayerInputReader.Blocked) return;

        if (estiloTitulo == null)
        {
            estiloTitulo = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            estiloTitulo.normal.textColor = new Color(1f, 0.85f, 0.3f);
            estiloTexto = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            estiloTexto.normal.textColor = Color.white;
        }

        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(10, 10, 520, 86), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(20, 14, 500, 28), titulo, estiloTitulo);
        GUI.Label(new Rect(20, 42, 500, 50), Instruccion(), estiloTexto);

        string inventario = (llevaFoco ? "Foco  " : "") + (llevaEscalera ? "Escalera" : "");
        if (inventario.Length > 0) GUI.Label(new Rect(20, 100, 500, 24), "Llevas: " + inventario, estiloTexto);
    }

    void OnDrawGizmosSelected()
    {
        if (puntoEscalera == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(puntoEscalera.position, 0.3f * escala);
        Gizmos.DrawLine(puntoEscalera.position, puntoEscalera.position + Vector3.up * alturaPeldano * escala);
    }
}
