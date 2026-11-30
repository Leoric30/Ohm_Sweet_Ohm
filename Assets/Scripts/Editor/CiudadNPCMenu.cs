using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Menú Electricista > Ciudad. Solo trabaja sobre la escena principal "SampleScene".
//  1. Configurar NPC: el electricista queda controlado con WASD (ThirdPersonMovement);
//     todos los demás NPC quedan autónomos (NavMeshAgent + NPCAmbiente).
//  2. Preparar navegación: ajusta el agente a la escala de la ciudad, crea el NavMeshSurface,
//     marca edificios y vehículos como obstáculos y crea las áreas "Calle" y "Cruce".
//  3. Volúmenes de calle y cruce para que los NPC caminen por aceras, parques y plazas.
// No mueve, escala ni renombra edificios, terreno, vehículos ni modelos.
// A cada NPC lo mete en un objeto raíz sin rotación (sus FBX vienen girados -90° en X),
// conservando su posición en el mundo. Sin esa raíz, NavMeshAgent y CharacterController
// enderezarían o acostarían el modelo.
public static class CiudadNPCMenu
{
    const string EscenaPermitida = "SampleScene";
    const string ClaveElectricista = "npc_electrician";
    const string ClaveNPC = "npc_";
    const string NombreSuperficie = "NavMesh_Ciudad";
    const string NombreZonas = "ZonasNavegacion";
    public const string AreaCalle = "Calle";   // índice 3: los NPC no la pisan
    public const string AreaCruce = "Cruce";   // índice 4: gana sobre Calle donde se enciman
    const int IndiceCalle = 3;
    const int IndiceCruce = 4;

    // ---------- 1. NPC ----------

    [MenuItem("Electricista/Ciudad/1. Configurar NPC (electricista y ambiente)", false, 100)]
    static void ConfigurarNPC()
    {
        if (!EscenaCorrecta(out Scene escena)) return;

        var modelos = BuscarModelosNPC(escena);
        var electricistas = modelos.Where(EsElectricista).ToList();
        var ambiente = modelos.Where(m => !EsElectricista(m)).ToList();

        if (electricistas.Count == 0)
        {
            EditorUtility.DisplayDialog("Electricista", $"No encontré ningún objeto con '{ClaveElectricista}' en {EscenaPermitida}.", "OK");
            return;
        }

        var reporte = new List<string>();
        reporte.Add(AgregarColisiones(escena)); // antes del electricista, para apoyarlo en el piso

        var jugador = ConfigurarElectricista(electricistas[0]);
        reporte.Add($"Electricista (WASD): {jugador.name}");
        foreach (var extra in electricistas.Skip(1))
            reporte.Add($"AVISO: hay otro electricista ('{extra.name}'); no lo toqué. Solo uno puede ser el jugador.");

        foreach (var m in ambiente)
            reporte.Add($"Ambiente (autónomo): {ConfigurarAmbiente(m).name}");

        reporte.AddRange(QuitarCambioDeControl(escena));

        EditorSceneManager.MarkSceneDirty(escena);
        Mostrar(reporte, "Guarda la escena (Ctrl+S) y dale Play: WASD para caminar, mouse para mirar, Shift para correr.\n" +
                         "Para los NPC autónomos sigue con: Electricista > Ciudad > 2. Preparar navegación.");
    }

    internal static GameObject ConfigurarElectricista(GameObject modelo)
    {
        var raiz = UtilidadesEditor.Wrap(modelo, "NPC", out Bounds b, alignToLongestAxis: false);
        float altura = b.size.y;
        float escala = altura / UtilidadesEditor.HumanHeight;

        // Nunca autónomo: se quitan los componentes de IA (primero los que dependen del agente)
        // y el control en tercera persona, que se reemplaza por primera persona.
        Quitar<NPCAmbiente>(raiz);
        Quitar<NavMeshAgent>(raiz);
        Quitar<ControlTarget>(raiz);
        Quitar<ThirdPersonMovement>(raiz);
        Quitar<ProceduralWalkBob>(raiz);

        var cc = UtilidadesEditor.GetOrAdd<CharacterController>(raiz);
        cc.height = altura;
        cc.radius = altura * 0.17f;
        cc.center = new Vector3(0f, altura * 0.5f, 0f);
        cc.skinWidth = cc.radius * 0.1f;
        cc.minMoveDistance = 0f;
        cc.stepOffset = altura * 0.17f;
        cc.slopeLimit = 45f;

        // Apoya al electricista sobre el piso: si empieza hundido en el collider, se cae.
        Physics.SyncTransforms();
        if (Physics.Raycast(raiz.transform.position + Vector3.up * altura, Vector3.down, out RaycastHit piso,
                altura * 3f, ~0, QueryTriggerInteraction.Ignore) && !piso.collider.transform.IsChildOf(raiz.transform))
        {
            Undo.RecordObject(raiz.transform, "Apoyar en el piso");
            raiz.transform.position = piso.point + Vector3.up * (altura * 0.02f);
        }

        UtilidadesEditor.GetOrAdd<PlayerInputReader>(raiz);
        var puente = UtilidadesEditor.GetOrAdd<CharacterAnimatorBridge>(raiz);
        UtilidadesEditor.Set(puente, "unitScale", escala);
        var animator = modelo.GetComponentInChildren<Animator>(true);
        if (animator != null) UtilidadesEditor.Set(puente, "animator", animator);

        // Cámara en los ojos: CameraRoot (gira arriba/abajo) > CamaraElectricista.
        var ojos = raiz.transform.Find("CameraRoot");
        if (ojos == null)
        {
            ojos = new GameObject("CameraRoot").transform;
            Undo.RegisterCreatedObjectUndo(ojos.gameObject, "Cámara");
            ojos.SetParent(raiz.transform, false);
        }
        ojos.localPosition = new Vector3(0f, altura * 0.92f, 0f); // altura de los ojos (PlayerMovement la mantiene)
        ojos.localRotation = Quaternion.identity;

        var camGo = ojos.Find("CamaraElectricista")?.gameObject;
        if (camGo == null)
        {
            camGo = new GameObject("CamaraElectricista");
            Undo.RegisterCreatedObjectUndo(camGo, "Cámara");
            camGo.transform.SetParent(ojos, false);
        }
        camGo.tag = "MainCamera";
        var cam = UtilidadesEditor.GetOrAdd<Camera>(camGo);
        cam.nearClipPlane = Mathf.Max(0.0001f, 0.05f * escala);
        cam.farClipPlane = Mathf.Max(100f, 2000f * escala);
        cam.fieldOfView = 70f;
        UtilidadesEditor.GetOrAdd<AudioListener>(camGo);

        var movimiento = UtilidadesEditor.GetOrAdd<PlayerMovement>(raiz);
        UtilidadesEditor.Set(movimiento, "unitScale", escala);
        UtilidadesEditor.Set(movimiento, "cameraRoot", ojos);
        UtilidadesEditor.Set(movimiento, "standingHeight", UtilidadesEditor.HumanHeight);
        UtilidadesEditor.Set(movimiento, "eyeOffsetFromTop", UtilidadesEditor.HumanHeight * 0.08f);

        var mirar = UtilidadesEditor.GetOrAdd<FirstPersonLook>(raiz);
        UtilidadesEditor.Set(mirar, "cameraRoot", ojos);

        var interactor = UtilidadesEditor.GetOrAdd<PlayerInteractor>(raiz);
        UtilidadesEditor.Set(interactor, "viewCamera", cam);
        UtilidadesEditor.Set(interactor, "range", 2.2f * escala);
        UtilidadesEditor.Set(UtilidadesEditor.GetOrAdd<CrosshairHUD>(raiz), "interactor", interactor);

        UtilidadesEditor.GetOrAdd<OcultarCuerpoPrimeraPersona>(raiz);

        // La cámara cenital de la escena se apaga (no se borra) para que se vea lo que ve el electricista.
        foreach (var otra in raiz.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()))
        {
            if (otra == cam) continue;
            Undo.RecordObject(otra.gameObject, "Desactivar cámara");
            otra.gameObject.SetActive(false);
            Debug.Log($"Electricista: desactivé la cámara '{otra.name}'. Para volver a la vista cenital, actívala y apaga CamaraElectricista.", otra);
        }

        ExcluirDelNavMesh(raiz);
        return raiz;
    }

    internal static GameObject ConfigurarAmbiente(GameObject modelo)
    {
        var raiz = UtilidadesEditor.Wrap(modelo, "NPC", out Bounds b, alignToLongestAxis: false);
        float altura = b.size.y;
        float escala = altura / UtilidadesEditor.HumanHeight;

        // Un NPC autónomo no responde al teclado (primero el script, luego lo que requiere).
        Quitar<ThirdPersonMovement>(raiz);
        Quitar<ControlTarget>(raiz);
        Quitar<CharacterController>(raiz);
        Quitar<PlayerInputReader>(raiz);

        var agente = UtilidadesEditor.GetOrAdd<NavMeshAgent>(raiz);
        agente.agentTypeID = 0;
        agente.height = altura;
        agente.radius = altura * 0.17f;
        agente.baseOffset = 0f;
        agente.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
        agente.areaMask = MascaraPeatonal();

        var puente = UtilidadesEditor.GetOrAdd<CharacterAnimatorBridge>(raiz);
        UtilidadesEditor.Set(puente, "unitScale", escala);
        var animator = modelo.GetComponentInChildren<Animator>(true);
        if (animator != null) UtilidadesEditor.Set(puente, "animator", animator);

        var ambiente = UtilidadesEditor.GetOrAdd<NPCAmbiente>(raiz);
        Undo.RecordObject(ambiente, "NPCAmbiente");
        ambiente.escala = escala;
        EditorUtility.SetDirty(ambiente);

        ExcluirDelNavMesh(raiz);
        return raiz;
    }

    // Todas las áreas menos "Calle". Si el área aún no existe, se excluye el índice 3.
    static int MascaraPeatonal()
    {
        int calle = NavMesh.GetAreaFromName(AreaCalle);
        if (calle < 0) calle = IndiceCalle;
        return NavMesh.AllAreas & ~(1 << calle);
    }

    // ---------- 2. Navegación ----------

    [MenuItem("Electricista/Ciudad/2. Preparar navegación (NavMesh, obstáculos y áreas)", false, 101)]
    static void PrepararNavegacion()
    {
        if (!EscenaCorrecta(out Scene escena)) return;

        float altura = AlturaNPC(escena);
        if (altura <= 0f)
        {
            EditorUtility.DisplayDialog("Electricista", "Primero usa '1. Configurar NPC'.", "OK");
            return;
        }

        var terreno = BuscarTerreno(escena);
        if (terreno == null)
        {
            EditorUtility.DisplayDialog("Electricista", "No encontré el terreno (objeto con 'City_Terrain' en el nombre).", "OK");
            return;
        }

        var reporte = new List<string>();
        float radio = altura * 0.17f;
        reporte.Add(AgregarColisiones(escena)); // el NavMesh se hornea a partir de estos colliders

        ConfigurarAgenteYAreas(altura, radio, reporte);

        // Superficie de navegación en un objeto propio (no se toca el terreno).
        var go = escena.GetRootGameObjects().FirstOrDefault(g => g.name == NombreSuperficie);
        if (go == null)
        {
            go = new GameObject(NombreSuperficie);
            Undo.RegisterCreatedObjectUndo(go, "NavMesh");
            SceneManager.MoveGameObjectToScene(go, escena);
        }
        var superficie = UtilidadesEditor.GetOrAdd<NavMeshSurface>(go);
        Undo.RecordObject(superficie, "NavMesh");
        superficie.agentTypeID = 0;
        superficie.collectObjects = CollectObjects.All;
        // Colliders (terreno + cajas de edificios), no las mallas visibles de millones de triángulos.
        superficie.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        superficie.layerMask = ~0;
        superficie.defaultArea = 0;
        superficie.overrideVoxelSize = true;
        superficie.voxelSize = radio / 3f;
        superficie.overrideTileSize = true;
        superficie.tileSize = 256;
        superficie.minRegionArea = altura * altura; // el valor por defecto (2 m²) borraría toda la ciudad
        superficie.ignoreNavMeshAgent = true;
        superficie.ignoreNavMeshObstacle = true;
        EditorUtility.SetDirty(superficie);
        reporte.Add($"NavMeshSurface en '{NombreSuperficie}' (vóxel {superficie.voxelSize:0.#####}).");

        // Edificios y vehículos: su geometría no es caminable (techos incluidos) y bloquea el paso.
        int obstaculos = 0;
        foreach (var obj in BuscarRaicesMeshy(escena))
        {
            string n = obj.name.ToLowerInvariant();
            if (n.Contains(ClaveNPC) || n.Contains("map_marker") || obj == terreno) continue;
            if (obj.GetComponentInParent<VehicleController>() != null) continue; // se mueve: usa NavMeshObstacle
            var mod = UtilidadesEditor.GetOrAdd<NavMeshModifier>(obj);
            Undo.RecordObject(mod, "Obstáculo");
            mod.overrideArea = true;
            mod.area = 1; // Not Walkable
            mod.applyToChildren = true;
            EditorUtility.SetDirty(mod);
            obstaculos++;
        }
        reporte.Add($"{obstaculos} edificio(s)/vehículo(s) marcados como obstáculo (NavMeshModifier: Not Walkable).");

        foreach (var npc in Object.FindObjectsByType<CharacterAnimatorBridge>(FindObjectsInactive.Include).Where(p => p.gameObject.scene == escena))
            ExcluirDelNavMesh(npc.gameObject);

        var zonas = ObtenerZonas(escena, crear: true);
        int calles = zonas.GetComponentsInChildren<NavMeshModifierVolume>().Count(v => v.area == IndiceCalle);
        reporte.Add($"Zonas: {calles} volumen(es) de calle en '{NombreZonas}'.");

        // Validación de Unity para la escala tan pequeña.
        var ajustes = NavMesh.GetSettingsByID(0);
        ajustes.overrideVoxelSize = true;
        ajustes.voxelSize = superficie.voxelSize;
        foreach (var problema in ajustes.ValidationReport(UtilidadesEditor.Bounds(terreno)))
            reporte.Add("Unity advierte: " + problema);

        EditorSceneManager.MarkSceneDirty(escena);
        Selection.activeGameObject = go;
        Mostrar(reporte,
            "Siguiente: agrega volúmenes sobre las calles (3. Agregar volumen de calle / cruce) y luego, " +
            $"en '{NombreSuperficie}', presiona Bake en el componente NavMeshSurface.");
    }

    static void ConfigurarAgenteYAreas(float altura, float radio, List<string> reporte)
    {
        var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").FirstOrDefault();
        if (asset == null)
        {
            reporte.Add("AVISO: no pude abrir ProjectSettings/NavMeshAreas.asset; ajusta el agente a mano.");
            return;
        }

        var so = new SerializedObject(asset);
        var areas = so.FindProperty("areas");
        void Area(int i, string nombre, float costo)
        {
            var a = areas.GetArrayElementAtIndex(i);
            a.FindPropertyRelative("name").stringValue = nombre;
            a.FindPropertyRelative("cost").floatValue = costo;
        }
        Area(IndiceCalle, AreaCalle, 1f);
        Area(IndiceCruce, AreaCruce, 3f);

        // Agente "Humanoid" (id 0) al tamaño de los NPC de esta ciudad en miniatura.
        var agente = so.FindProperty("m_Settings").GetArrayElementAtIndex(0);
        agente.FindPropertyRelative("agentRadius").floatValue = radio;
        agente.FindPropertyRelative("agentHeight").floatValue = altura;
        agente.FindPropertyRelative("agentClimb").floatValue = altura * 0.15f;   // banquetas
        agente.FindPropertyRelative("agentSlope").floatValue = 45f;
        agente.FindPropertyRelative("minRegionArea").floatValue = altura * altura;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        reporte.Add($"Áreas: {IndiceCalle} = {AreaCalle} (prohibida para NPC), {IndiceCruce} = {AreaCruce} (costo 3).");
        reporte.Add($"Agente Humanoid: radio {radio:0.#####}, altura {altura:0.#####}.");
    }

    // ---------- 3. Volúmenes ----------

    [MenuItem("Electricista/Ciudad/3. Agregar volumen de calle (prohibido para NPC)", false, 120)]
    static void AgregarCalle() => AgregarVolumen("Calle", IndiceCalle, largoMetros: 60f, anchoMetros: 12f);

    [MenuItem("Electricista/Ciudad/3. Agregar volumen de cruce peatonal", false, 121)]
    static void AgregarCruce() => AgregarVolumen("Cruce", IndiceCruce, largoMetros: 12f, anchoMetros: 4f);

    static void AgregarVolumen(string prefijo, int area, float largoMetros, float anchoMetros)
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        float altura = AlturaNPC(escena);
        if (altura <= 0f) altura = UtilidadesEditor.HumanHeight;
        float escala = altura / UtilidadesEditor.HumanHeight;

        var zonas = ObtenerZonas(escena, crear: true);
        var vista = SceneView.lastActiveSceneView;
        Vector3 p = vista != null ? vista.pivot : zonas.transform.position;
        if (Physics.Raycast(p + Vector3.up * 1000f, Vector3.down, out RaycastHit hit, 5000f)) p = hit.point;

        int n = zonas.GetComponentsInChildren<NavMeshModifierVolume>().Count(v => v.area == area) + 1;
        var go = new GameObject($"{prefijo}_{n:00}");
        Undo.RegisterCreatedObjectUndo(go, "Volumen");
        go.transform.SetParent(zonas.transform, true);
        go.transform.position = p;

        var vol = go.AddComponent<NavMeshModifierVolume>();
        vol.area = area;
        vol.size = new Vector3(anchoMetros, 4f, largoMetros) * escala;
        vol.center = Vector3.zero;

        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(escena);
        SceneView.lastActiveSceneView?.FrameSelected();
    }

    // ---------- 4. Animación ----------

    // Cambia el modelo sin rig (_optimized) de cada NPC por su versión con rig de Meshy
    // (Models/NPC_*/Rig/*rigged*.fbx) y le pone el Animator con el parámetro "Velocidad".
    // El modelo viejo se DESACTIVA (no se borra ni se renombra); para volver atrás, actívalo
    // y desactiva el nuevo, o usa Ctrl+Z.
    [MenuItem("Electricista/Ciudad/4. Poner modelos con rig (animación de caminar)", false, 103)]
    static void PonerModelosConRig()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }

        var raices = Object.FindObjectsByType<CharacterAnimatorBridge>(FindObjectsInactive.Include)
            .Where(p => p.gameObject.scene == escena).Select(p => p.gameObject).ToList();
        if (raices.Count == 0)
        {
            EditorUtility.DisplayDialog("Electricista", "Primero usa '1. Configurar NPC'.", "OK");
            return;
        }

        // Todos los FBX con rig de las carpetas NPC_*. Si después descargas de Meshy otra animación
        // (por ejemplo Idle) y la guardas en la carpeta Rig con "rigged" en el nombre, vuelve a usar este menú.
        var fbxConRig = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(NPCRigImporter.IsRiggedNpc)
            .ToList();
        if (fbxConRig.Count == 0)
        {
            EditorUtility.DisplayDialog("Electricista", "No encontré FBX con 'rigged' en Assets/Models/NPC_*.", "OK");
            return;
        }

        var clips = fbxConRig.SelectMany(UtilidadesEditor.ClipsAt).ToList();
        var controller = UtilidadesEditor.BuildLocomotionController(clips, UtilidadesEditor.ControllerPath, out string resumen);
        if (controller == null) return;

        var reporte = new List<string> { resumen };
        bool hayIdle = clips.Any(c => c.name.ToLowerInvariant().Contains("idle"));

        foreach (var raiz in raices)
        {
            string clave = ClaveDeTipo(raiz);
            if (clave == null) { reporte.Add($"{raiz.name}: no reconocí el tipo de NPC; lo dejé igual."); continue; }

            // De los FBX de este personaje, el modelo es el que trae la caminata.
            var propios = fbxConRig.Where(p => p.ToLowerInvariant().Contains("rigged_" + clave)).ToList();
            string fbx = propios.FirstOrDefault(p => UtilidadesEditor.ClipsAt(p).Any(c => c.name.ToLowerInvariant().Contains("walk")))
                         ?? propios.FirstOrDefault();
            if (fbx == null) { reporte.Add($"{raiz.name}: no hay FBX 'rigged_{clave}' en Assets/Models."); continue; }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            UtilidadesEditor.ReplaceVisual(raiz, prefab, controller);
            reporte.Add($"{raiz.name}: usa {System.IO.Path.GetFileNameWithoutExtension(fbx)} con animación.");
        }

        EditorSceneManager.MarkSceneDirty(escena);
        Mostrar(reporte, "Guarda (Ctrl+S) y dale Play." + (hayIdle ? "" :
            " Al detenerse, la caminata se pausa porque no hay animación Idle. Cuando la descargues de Meshy, " +
            "guárdala en la carpeta Rig con 'rigged' en el nombre y vuelve a usar este menú."));
    }

    // ---------- 6. Camioneta ----------

    // Deja la camioneta lista para que el electricista suba (E), maneje y baje (E):
    //   Vehiculo_Camioneta         (raíz sin giro ni escala: VehicleController, ConducirCamioneta,
    //   │                           PlayerInputReader, NavMeshObstacle)
    //   ├── <modelo de la van>     (el FBX, con su giro y escala de Meshy; se inclina al girar)
    //   └── CamaraCamioneta        (FollowCamera; solo activa mientras se maneja)
    // No mueve ni escala la camioneta: solo la mete en la raíz conservando su posición.
    [MenuItem("Electricista/Ciudad/6. Configurar camioneta para manejar", false, 105)]
    static void ConfigurarCamioneta()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }

        var van = BuscarRaicesMeshy(escena).FirstOrDefault(g => g.name.ToLowerInvariant().Contains("utility_van"));
        if (van == null)
        {
            EditorUtility.DisplayDialog("Electricista", "No encontré la camioneta (electrician_utility_van) en la escena.", "OK");
            return;
        }

        float altura = AlturaNPC(escena);
        float escala = altura > 0f ? altura / UtilidadesEditor.HumanHeight : 1f;

        var raiz = UtilidadesEditor.Wrap(van, "Vehiculo", out Bounds b, alignToLongestAxis: true);
        float largo = Mathf.Max(b.size.x, b.size.z);
        float ancho = Mathf.Min(b.size.x, b.size.z);
        float alto = b.size.y;

        UtilidadesEditor.GetOrAdd<PlayerInputReader>(raiz);
        var vehiculo = UtilidadesEditor.GetOrAdd<VehicleController>(raiz);
        UtilidadesEditor.Set(vehiculo, "unitScale", escala);
        UtilidadesEditor.Set(vehiculo, "body", van.transform);
        UtilidadesEditor.Set(vehiculo, "halfExtents", new Vector3(ancho, alto, largo) * 0.5f);

        // Cámara que sigue a la camioneta desde atrás.
        var camTr = raiz.transform.Find("CamaraCamioneta");
        var camGo = camTr != null ? camTr.gameObject : new GameObject("CamaraCamioneta");
        if (camTr == null)
        {
            Undo.RegisterCreatedObjectUndo(camGo, "Cámara camioneta");
            camGo.transform.SetParent(raiz.transform, false);
        }
        camGo.tag = "MainCamera";
        var cam = UtilidadesEditor.GetOrAdd<Camera>(camGo);
        cam.nearClipPlane = Mathf.Max(0.0001f, 0.05f * escala);
        cam.farClipPlane = Mathf.Max(100f, 2000f * escala);
        cam.fieldOfView = 60f;
        cam.eventMask = 0;
        UtilidadesEditor.GetOrAdd<AudioListener>(camGo);
        var seguir = UtilidadesEditor.GetOrAdd<FollowCamera>(camGo);
        UtilidadesEditor.Set(seguir, "target", raiz.transform);
        UtilidadesEditor.Set(seguir, "unitScale", escala);
        UtilidadesEditor.Set(seguir, "targetOffset", new Vector3(0f, alto / escala + 0.5f, 0f)); // metros reales
        UtilidadesEditor.Set(seguir, "distance", largo / escala * 1.8f);
        UtilidadesEditor.Set(seguir, "autoFollowBehind", true);
        camGo.transform.position = raiz.transform.position - raiz.transform.forward * largo * 1.8f + Vector3.up * alto * 1.5f;
        camGo.transform.LookAt(raiz.transform.position + Vector3.up * alto);
        camGo.SetActive(false);

        var conducir = UtilidadesEditor.GetOrAdd<ConducirCamioneta>(raiz);
        Undo.RecordObject(conducir, "Camioneta");
        conducir.camaraConduccion = cam;
        conducir.escala = escala;
        EditorUtility.SetDirty(conducir);

        // NavMesh: la camioneta se mueve, así que no se hornea como hoyo fijo; los NPC la esquivan con NavMeshObstacle.
        foreach (var mod in raiz.GetComponentsInChildren<NavMeshModifier>(true)) Undo.DestroyObjectImmediate(mod);
        ExcluirDelNavMesh(raiz);
        var obstaculo = UtilidadesEditor.GetOrAdd<NavMeshObstacle>(raiz);
        Undo.RecordObject(obstaculo, "Camioneta");
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.size = new Vector3(ancho, alto, largo);
        obstaculo.center = new Vector3(0f, alto * 0.5f, 0f);
        obstaculo.carving = true;
        obstaculo.carveOnlyStationary = true;

        // Colisión: la van necesita su caja para que el electricista la vea con PlayerInteractor.
        string colisiones = AgregarColisiones(escena);

        Selection.activeGameObject = raiz;
        EditorSceneManager.MarkSceneDirty(escena);
        Mostrar(new List<string>
            {
                $"Camioneta lista en '{raiz.name}' (largo {largo / escala:0.#} m, escala {escala:0.###}).",
                colisiones,
                "NavMesh: quité el obstáculo fijo y agregué NavMeshObstacle (los NPC la esquivan donde se estacione).",
            },
            "1) Selecciona NavMesh_Ciudad y presiona Bake otra vez.\n2) Guarda (Ctrl+S) y dale Play: acércate a la camioneta y presiona E.\n" +
            "Si avanza en reversa, cambia 'Invertir Frente' en el componente VehicleController.");
    }

    // ---------- 7. Misión del foco ----------

    // Arma la misión "cambiar el foco" en la casa que tiene el socket colgante (Hanging_Lamp_Socket):
    //   Mision_Foco                (MisionFoco)
    //   ├── FocoNuevo              (InteraccionMision: Foco)      junto a la camioneta
    //   ├── Escalera               (InteraccionMision: Escalera)  junto a la camioneta
    //   ├── PuntoEscalera          (piso debajo del socket)
    //   └── FocoInstalado          (aparece al enroscar)
    //       └── LuzFoco            (Point Light, apagada)
    // Al socket le agrega InteraccionMision: Socket. No mueve la casa ni el socket.
    [MenuItem("Electricista/Ciudad/7. Crear misión: cambiar el foco", false, 107)]
    static void CrearMisionFoco()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }

        var meshy = BuscarRaicesMeshy(escena).ToList();
        var socket = meshy.FirstOrDefault(g => g.name.Contains("Lamp_Socket"));
        string rutaFoco = BuscarModelo("Light_Bulb", preferirCarpeta: "/foco/");
        string rutaEscalera = BuscarModelo("Stepladder", preferirCarpeta: "/escalera/");
        if (socket == null || rutaFoco == null || rutaEscalera == null)
        {
            EditorUtility.DisplayDialog("Electricista",
                "Faltan piezas:\n" +
                (socket == null ? "- Socket (Hanging_Lamp_Socket) en la escena\n" : "") +
                (rutaFoco == null ? "- Modelo del foco (Light_Bulb) en Assets/Models\n" : "") +
                (rutaEscalera == null ? "- Modelo de la escalera (Stepladder) en Assets/Models\n" : ""), "OK");
            return;
        }

        var reporte = new List<string> { AgregarColisiones(escena) }; // la casa necesita piso con collider
        Physics.SyncTransforms();

        float altura = AlturaNPC(escena);
        float escala = altura > 0f ? altura / UtilidadesEditor.HumanHeight : 1f;

        // Rehacer desde cero si ya existía.
        var anterior = escena.GetRootGameObjects().FirstOrDefault(g => g.name == "Mision_Foco");
        if (anterior != null) Undo.DestroyObjectImmediate(anterior);

        var raiz = new GameObject("Mision_Foco");
        Undo.RegisterCreatedObjectUndo(raiz, "Misión foco");
        SceneManager.MoveGameObjectToScene(raiz, escena);
        var mision = raiz.AddComponent<MisionFoco>();
        mision.escala = escala;

        // --- Socket: collider para mirarlo y componente de interacción.
        var bSocket = UtilidadesEditor.Bounds(socket);
        if (socket.GetComponentInChildren<Collider>() == null)
        {
            var f = socket.GetComponentInChildren<MeshFilter>();
            var caja = Undo.AddComponent<BoxCollider>(f.gameObject);
            caja.center = f.sharedMesh.bounds.center;
            caja.size = f.sharedMesh.bounds.size;
        }
        var interSocket = UtilidadesEditor.GetOrAdd<InteraccionMision>(socket);
        Undo.RecordObject(interSocket, "Misión foco");
        interSocket.mision = mision;
        interSocket.objetivo = MisionFoco.Objetivo.Socket;

        // --- Punto de la escalera: piso debajo del socket.
        Vector3 bajoSocket = new Vector3(bSocket.center.x, bSocket.min.y, bSocket.center.z);
        float pisoY = bajoSocket.y - 3f * escala;
        bool hayPiso = false;
        foreach (var hit in Physics.RaycastAll(bajoSocket, Vector3.down, 50f * escala, ~0, QueryTriggerInteraction.Ignore)
                                   .OrderBy(h => h.distance))
        {
            if (hit.collider.transform.IsChildOf(socket.transform)) continue;
            pisoY = hit.point.y;
            hayPiso = true;
            break;
        }
        var punto = new GameObject("PuntoEscalera").transform;
        punto.SetParent(raiz.transform, false);
        punto.position = new Vector3(bajoSocket.x, pisoY, bajoSocket.z);
        mision.puntoEscalera = punto;
        float alturaSocket = (bajoSocket.y - pisoY) / escala;

        // --- Lugar de recogida: detrás de la camioneta (o junto al electricista si no hay camioneta).
        Vector3 origen, lado, atras;
        var vehiculo = Object.FindObjectsByType<VehicleController>(FindObjectsInactive.Include).FirstOrDefault(v => v.gameObject.scene == escena);
        if (vehiculo != null)
        {
            var bv = UtilidadesEditor.Bounds(vehiculo.gameObject);
            float medioLargo = Mathf.Max(bv.extents.x, bv.extents.z);
            // En el editor la raíz aún no está volteada; si 'invertirFrente' está activo, la parte trasera es +forward.
            atras = vehiculo.InvertirFrente ? vehiculo.transform.forward : -vehiculo.transform.forward;
            lado = vehiculo.transform.right;
            origen = vehiculo.transform.position + atras * (medioLargo + 1.5f * escala);
        }
        else
        {
            var jugador = Object.FindAnyObjectByType<PlayerMovement>();
            origen = jugador != null ? jugador.transform.position + jugador.transform.forward * 2f * escala : punto.position;
            atras = Vector3.forward; lado = Vector3.right;
        }

        // --- Escalera (1.8 m) junto a la camioneta.
        var escalera = CrearObjetoMision("Escalera", rutaEscalera, raiz.transform, 1.8f * escala,
                                         Piso(origen + lado * 0.8f * escala, escala), mision, MisionFoco.Objetivo.Escalera, cajaMinima: 0f);
        mision.escalera = escalera;

        // --- Foco nuevo (12 cm) junto a la camioneta, con caja de 40 cm para poder apuntarle.
        var focoNuevo = CrearObjetoMision("FocoNuevo", rutaFoco, raiz.transform, 0.12f * escala,
                                          Piso(origen - lado * 0.8f * escala, escala), mision, MisionFoco.Objetivo.Foco, cajaMinima: 0.4f * escala);
        mision.focoParaRecoger = focoNuevo;

        // --- Foco instalado: boca abajo (rosca arriba), con la punta de la rosca dentro del socket.
        var prefabFoco = AssetDatabase.LoadAssetAtPath<GameObject>(rutaFoco);
        var instalado = (GameObject)PrefabUtility.InstantiatePrefab(prefabFoco, escena);
        Undo.RegisterCreatedObjectUndo(instalado, "Misión foco");
        var raizInstalado = new GameObject("FocoInstalado");
        raizInstalado.transform.SetParent(raiz.transform, false);
        instalado.transform.SetParent(raizInstalado.transform, false);
        UtilidadesEditor.AjustarModelo(instalado, 0.12f * escala, Vector3.zero);
        instalado.transform.Rotate(180f, 0f, 0f, Space.World); // rosca hacia arriba
        var bi = UtilidadesEditor.Bounds(instalado);
        instalado.transform.position += new Vector3(bajoSocket.x - bi.center.x, (bajoSocket.y + 0.02f * escala) - bi.max.y, bajoSocket.z - bi.center.z);
        bi = UtilidadesEditor.Bounds(instalado);
        // La raíz queda en el centro del foco para que gire sobre su eje al enroscar.
        Vector3 centroFoco = bi.center;
        instalado.transform.SetParent(raiz.transform, true);
        raizInstalado.transform.position = centroFoco;
        instalado.transform.SetParent(raizInstalado.transform, true);
        mision.focoInstalado = raizInstalado.transform;

        var luzGo = new GameObject("LuzFoco");
        luzGo.transform.SetParent(raizInstalado.transform, false);
        var luz = luzGo.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.range = 8f * escala;
        luz.color = mision.colorLuz;
        luz.intensity = mision.intensidadLuz;
        luz.shadows = LightShadows.Soft;
        luz.enabled = false;
        mision.luz = luz;

        EditorUtility.SetDirty(mision);
        EditorUtility.SetDirty(interSocket);
        Selection.activeGameObject = raiz;
        EditorSceneManager.MarkSceneDirty(escena);

        reporte.Add($"Misión creada: socket a {alturaSocket:0.0} m del piso{(hayPiso ? "" : " (NO encontré piso debajo del socket)")}.");
        reporte.Add("Foco nuevo y escalera colocados detrás de la camioneta.");
        if (!hayPiso)
            reporte.Add("AVISO: debajo del socket no hay piso con collider. Revisa que la casa interior tenga MeshCollider.");
        else if (alturaSocket > 3.3f)
            reporte.Add($"AVISO: el socket está muy alto ({alturaSocket:0.0} m). Parado en la escalera el electricista alcanza hasta ~3.3 m. " +
                        "Baja el socket en la escena y vuelve a usar este paso.");
        else if (alturaSocket < 2f)
            reporte.Add($"AVISO: el socket está muy bajo ({alturaSocket:0.0} m); la escalera chocará con él.");

        Mostrar(reporte, "Guarda (Ctrl+S) y dale Play: sigue las instrucciones de arriba a la izquierda.\n" +
                         "Si el foco instalado se ve con la rosca hacia abajo, gira 'FocoInstalado' 180° en X.");
    }

    // ---------- 8. Puerta de la casa ----------

    // Crea una puerta para cada casa con interior (nombre con "Interior"):
    //   Puerta_<Casa>      (PuertaCasa)  en el centro de la puerta
    //   ├── PuntoExterior  (afuera, donde aparece al salir)
    //   └── PuntoInterior  (adentro, donde aparece al entrar)
    // La puerta se busca sola: rayos a la altura de las rodillas contra las 4 paredes; el hueco más ancho
    // (al menos 70 cm) es la puerta. Si no hay hueco, usa la pared que mira hacia la camioneta.
    [MenuItem("Electricista/Ciudad/8. Crear puerta para entrar a la casa", false, 108)]
    static void CrearPuertas()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }

        var casas = BuscarRaicesMeshy(escena).Where(g => g.name.ToLowerInvariant().Contains("interior")).ToList();
        if (casas.Count == 0)
        {
            EditorUtility.DisplayDialog("Electricista", "No encontré casas con interior (modelos con 'Interior' en el nombre).", "OK");
            return;
        }

        var reporte = new List<string> { AgregarColisiones(escena) }; // la casa necesita su MeshCollider
        Physics.SyncTransforms();

        float altura = AlturaNPC(escena);
        float escala = altura > 0f ? altura / UtilidadesEditor.HumanHeight : 1f;

        // Dirección preferida: hacia la camioneta (o el electricista).
        Vector3 referencia;
        var vehiculo = Object.FindObjectsByType<VehicleController>(FindObjectsInactive.Include).FirstOrDefault(v => v.gameObject.scene == escena);
        var jugador = Object.FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        referencia = vehiculo != null ? vehiculo.transform.position : jugador != null ? jugador.transform.position : Vector3.zero;

        foreach (var casa in casas)
        {
            string nombre = "Puerta_" + NombreCorto(casa.name);
            var anterior = escena.GetRootGameObjects().FirstOrDefault(g => g.name == nombre);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior);

            var colliders = casa.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0)
            {
                reporte.Add($"{casa.name}: no tiene collider; no pude crear la puerta.");
                continue;
            }

            var b = UtilidadesEditor.Bounds(casa);
            if (!PisoDeCasa(casa, b, out float pisoY))
            {
                reporte.Add($"{casa.name}: no encontré el piso de la casa.");
                continue;
            }

            bool detectada = BuscarPuerta(casa, b, pisoY, escala, referencia, out Vector3 centro, out Vector3 afuera, out float ancho);
            CrearPuertaEn(escena, casa, centro, afuera, pisoY, escala);

            reporte.Add(detectada
                ? $"{nombre}: encontré la puerta (hueco de {ancho / escala:0.0} m) en la pared que mira hacia {Direccion(afuera)}."
                : $"{nombre}: NO encontré un hueco de puerta; la puse en la pared que mira hacia la camioneta ({Direccion(afuera)}). " +
                  "Usa '8. Colocar la puerta donde apunta la vista de escena' para ponerla en la puerta real.");
        }

        EditorSceneManager.MarkSceneDirty(escena);
        Mostrar(reporte, "Guarda (Ctrl+S) y dale Play: camina a la puerta y presiona E para entrar; adentro, junto a la puerta, E para salir.\n" +
                         "En la vista Scene: círculo verde = afuera, naranja = adentro. Puedes mover PuntoExterior y PuntoInterior.");
    }

    // Coloca la puerta exactamente donde apunta el centro de la vista de escena.
    // Uso: en la vista Scene, mira la puerta de la casa (desde afuera o desde adentro) de modo que
    // quede en el CENTRO de la vista, y usa este menú. Funciona aunque el modelo tenga la puerta cerrada.
    [MenuItem("Electricista/Ciudad/8. Colocar la puerta donde apunta la vista de escena", false, 109)]
    static void ColocarPuertaConVista()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }

        var vista = SceneView.lastActiveSceneView;
        if (vista == null || vista.camera == null)
        {
            EditorUtility.DisplayDialog("Electricista", "Abre la pestaña Scene y mira la puerta de la casa.", "OK");
            return;
        }

        string colisiones = AgregarColisiones(escena);
        Physics.SyncTransforms();

        var casas = BuscarRaicesMeshy(escena).Where(g => g.name.ToLowerInvariant().Contains("interior")).ToList();
        Ray rayo = vista.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        GameObject casa = null;
        RaycastHit golpe = default;
        foreach (var hit in Physics.RaycastAll(rayo, 10000f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
        {
            casa = casas.FirstOrDefault(c => hit.collider.transform.IsChildOf(c.transform));
            if (casa != null) { golpe = hit; break; }
        }
        if (casa == null)
        {
            EditorUtility.DisplayDialog("Electricista",
                "El centro de la vista de escena no apunta a una casa con interior.\n\n" +
                "Acerca la vista Scene a la puerta (doble clic en la casa en la Hierarchy y luego gira con clic derecho) " +
                "hasta que la puerta quede justo en el centro, y vuelve a usar este menú.", "OK");
            return;
        }

        float altura = AlturaNPC(escena);
        float escala = altura > 0f ? altura / UtilidadesEditor.HumanHeight : 1f;
        var b = UtilidadesEditor.Bounds(casa);
        if (!PisoDeCasa(casa, b, out float pisoY)) pisoY = b.min.y;

        // "Afuera" = la normal de la pared, hacia el lado opuesto al centro de la casa, alineada al eje más cercano.
        Vector3 n = golpe.normal; n.y = 0f;
        Vector3 desdeCentro = golpe.point - b.center; desdeCentro.y = 0f;
        if (n.sqrMagnitude < 0.01f) n = desdeCentro;
        if (Vector3.Dot(n, desdeCentro) < 0f) n = -n;
        Vector3 afuera = Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector3(Mathf.Sign(n.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(n.z));

        Vector3 centro = new Vector3(golpe.point.x, pisoY, golpe.point.z);
        var puerta = CrearPuertaEn(escena, casa, centro, afuera, pisoY, escala);
        Selection.activeGameObject = puerta.gameObject;
        EditorSceneManager.MarkSceneDirty(escena);

        Mostrar(new List<string>
            {
                colisiones,
                $"{puerta.name}: colocada donde apunta la vista, en la pared que mira hacia {Direccion(afuera)}.",
            },
            "Revisa en la vista Scene: círculo verde = afuera, naranja = adentro. Si el naranja quedó dentro de un mueble, " +
            "mueve 'PuntoInterior'. Luego guarda (Ctrl+S) y dale Play.");
    }

    // Crea (o reemplaza) Puerta_<Casa> con sus puntos exterior e interior.
    static PuertaCasa CrearPuertaEn(Scene escena, GameObject casa, Vector3 centro, Vector3 afuera, float pisoY, float escala)
    {
        string nombre = "Puerta_" + NombreCorto(casa.name);
        var anterior = escena.GetRootGameObjects().FirstOrDefault(g => g.name == nombre);
        if (anterior != null) Undo.DestroyObjectImmediate(anterior);

        var raiz = new GameObject(nombre);
        Undo.RegisterCreatedObjectUndo(raiz, "Puerta");
        SceneManager.MoveGameObjectToScene(raiz, escena);
        raiz.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(-afuera)); // azul = hacia adentro

        var exterior = new GameObject("PuntoExterior").transform;
        exterior.SetParent(raiz.transform, false);
        exterior.position = PisoEn(centro + afuera * 1.3f * escala, pisoY, escala, casa, soloCasa: false);

        var interior = new GameObject("PuntoInterior").transform;
        interior.SetParent(raiz.transform, false);
        interior.position = PisoEn(centro - afuera * 1.5f * escala, pisoY, escala, casa, soloCasa: true);

        var puerta = raiz.AddComponent<PuertaCasa>();
        puerta.puntoExterior = exterior;
        puerta.puntoInterior = interior;
        puerta.escala = escala;
        puerta.nombreCasa = "la casa";
        EditorUtility.SetDirty(puerta);
        return puerta;
    }

    // Piso de la casa: el impacto más bajo contra la propia casa bajo su centro.
    static bool PisoDeCasa(GameObject casa, Bounds b, out float pisoY)
    {
        pisoY = b.min.y;
        bool hay = false;
        var origen = new Vector3(b.center.x, b.max.y + 1f, b.center.z);
        foreach (var hit in Physics.RaycastAll(origen, Vector3.down, b.size.y + 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(casa.transform)) continue;
            if (!hay || hit.point.y < pisoY) pisoY = hit.point.y;
            hay = true;
        }
        return hay;
    }

    static bool BuscarPuerta(GameObject casa, Bounds b, float pisoY, float escala, Vector3 referencia,
                             out Vector3 centro, out Vector3 afuera, out float ancho)
    {
        var direcciones = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        float alturaRayo = pisoY + 0.5f * escala;   // rodillas: debajo de las ventanas
        const int muestras = 60;

        float mejorAncho = 0f, mejorPuntaje = float.MinValue;
        centro = b.center; afuera = Vector3.forward; ancho = 0f;

        foreach (var dir in direcciones)
        {
            Vector3 lateral = Vector3.Cross(Vector3.up, dir);
            float extDir = Mathf.Abs(Vector3.Dot(b.extents, dir));
            float extLat = Mathf.Abs(Vector3.Dot(b.extents, lateral));
            Vector3 cara = new Vector3(b.center.x, alturaRayo, b.center.z) + dir * extDir;
            float paso = 1.8f * extLat / muestras;
            // El rayo nace 2 m afuera y entra hasta 2 m (o 40 % de la casa) más allá del borde:
            // alcanza paredes algo metidas (porche, escalones) sin llegar al fondo de la casa.
            float largoRayo = 2f * escala + Mathf.Min(extDir * 0.4f, 2f * escala);

            int inicioRacha = -1, mejorInicio = -1, mejorLargo = 0;
            for (int i = 0; i <= muestras; i++)
            {
                float s = -0.9f * extLat + i * paso;
                Vector3 origen = cara + lateral * s + dir * 2f * escala;
                bool libre = !Physics.RaycastAll(origen, -dir, largoRayo, ~0, QueryTriggerInteraction.Ignore)
                                     .Any(h => h.collider.transform.IsChildOf(casa.transform));
                if (libre && inicioRacha < 0) inicioRacha = i;
                if ((!libre || i == muestras) && inicioRacha >= 0)
                {
                    int largo = (libre ? i + 1 : i) - inicioRacha;
                    if (largo > mejorLargo) { mejorLargo = largo; mejorInicio = inicioRacha; }
                    inicioRacha = -1;
                }
            }

            float anchoHueco = mejorLargo * paso;
            if (anchoHueco < 0.7f * escala) continue;
            // Un hueco del ancho de toda la pared no es puerta (la pared no existe o el rayo no la toca).
            if (anchoHueco > 1.7f * extLat) continue;

            float sMedio = -0.9f * extLat + (mejorInicio + (mejorLargo - 1) * 0.5f) * paso;
            Vector3 candidato = new Vector3(b.center.x, pisoY, b.center.z) + dir * extDir + lateral * sMedio;
            Vector3 haciaRef = referencia - b.center; haciaRef.y = 0f;
            // Preferir puertas angostas tipo puerta (~1 m) y del lado de la camioneta.
            float puntaje = -Mathf.Abs(anchoHueco / escala - 1f) + 0.5f * Vector3.Dot(dir, haciaRef.normalized);
            if (puntaje > mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                mejorAncho = anchoHueco;
                centro = candidato;
                afuera = dir;
            }
        }

        if (mejorAncho > 0f)
        {
            ancho = mejorAncho;
            return true;
        }

        // Sin hueco: centro de la pared que mira hacia la camioneta.
        Vector3 hacia = referencia - b.center; hacia.y = 0f;
        afuera = direcciones.OrderByDescending(d => Vector3.Dot(d, hacia)).First();
        float ext = Mathf.Abs(Vector3.Dot(b.extents, afuera));
        centro = new Vector3(b.center.x, pisoY, b.center.z) + afuera * ext;
        return false;
    }

    // Punto sobre el piso (de la casa si soloCasa; si no, cualquier collider) cerca de 'p'.
    static Vector3 PisoEn(Vector3 p, float pisoY, float escala, GameObject casa, bool soloCasa)
    {
        var origen = new Vector3(p.x, pisoY + 1.5f * escala, p.z);
        foreach (var hit in Physics.RaycastAll(origen, Vector3.down, 6f * escala, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
        {
            if (soloCasa && !hit.collider.transform.IsChildOf(casa.transform)) continue;
            return hit.point;
        }
        return new Vector3(p.x, pisoY, p.z);
    }

    static string Direccion(Vector3 d) =>
        d == Vector3.right ? "el este (+X)" : d == Vector3.left ? "el oeste (-X)" : d == Vector3.forward ? "el norte (+Z)" : "el sur (-Z)";

    // Modelo en Assets/Models cuyo nombre contiene 'clave'; prefiere el de la carpeta indicada (hay duplicados).
    static string BuscarModelo(string clave, string preferirCarpeta)
    {
        var rutas = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileName(p).Contains(clave))
            .ToList();
        return rutas.FirstOrDefault(p => p.Replace('\\', '/').Contains(preferirCarpeta)) ?? rutas.FirstOrDefault();
    }

    // Punto en el piso (con collider) debajo de 'p'.
    static Vector3 Piso(Vector3 p, float escala)
    {
        if (Physics.Raycast(p + Vector3.up * 5f * escala, Vector3.down, out RaycastHit hit, 50f * escala, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return p;
    }

    // Raíz sin giro ni escala con el modelo de pie a la altura indicada, collider e InteraccionMision.
    static GameObject CrearObjetoMision(string nombre, string rutaModelo, Transform padre, float altura, Vector3 piso,
                                        MisionFoco mision, MisionFoco.Objetivo objetivo, float cajaMinima)
    {
        var raiz = new GameObject(nombre);
        raiz.transform.SetParent(padre, false);
        raiz.transform.position = piso;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rutaModelo);
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, padre.gameObject.scene);
        modelo.transform.SetParent(raiz.transform, false);
        UtilidadesEditor.AjustarModelo(modelo, altura, piso);

        // Caja en la raíz que envuelve el modelo (más grande si el objeto es pequeño, para poder apuntarle).
        var b = UtilidadesEditor.Bounds(modelo);
        var caja = raiz.AddComponent<BoxCollider>();
        caja.center = raiz.transform.InverseTransformPoint(b.center);
        caja.size = Vector3.Max(b.size, Vector3.one * cajaMinima);

        var inter = raiz.AddComponent<InteraccionMision>();
        inter.mision = mision;
        inter.objetivo = objetivo;
        return raiz;
    }

    // ---------- 5. Indicadores ----------

    // Organiza cada marcador de Meshy (Map_Marker) que esté suelto en la escena:
    //   Indicadores
    //   └── Indicador_<Casa>   (IndicadorMision; posición fija, sin giro ni escala)
    //       └── Modelo         (el FBX del marcador, con su giro y escala de Meshy)
    // La casa se elige por cercanía. No mueve ni escala el marcador ni la casa.
    [MenuItem("Electricista/Ciudad/5. Organizar indicadores de casas", false, 104)]
    static void OrganizarIndicadores()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }

        float altura = AlturaNPC(escena);
        float escala = altura > 0f ? altura / UtilidadesEditor.HumanHeight : 1f;

        var meshy = BuscarRaicesMeshy(escena).ToList();
        var marcadores = meshy.Where(g => g.name.Contains("Map_Marker")).ToList();
        var terreno = BuscarTerreno(escena);
        var casas = meshy.Where(g => g != terreno && !g.name.Contains("Map_Marker")
                                     && !g.name.ToLowerInvariant().Contains(ClaveNPC)).ToList();

        int existentes = Object.FindObjectsByType<IndicadorMision>(FindObjectsInactive.Include).Count(i => i.gameObject.scene == escena);
        if (marcadores.Count == 0)
        {
            EditorUtility.DisplayDialog("Electricista", existentes > 0
                ? $"Los {existentes} indicador(es) ya están organizados en 'Indicadores'."
                : "No encontré marcadores (Meshy_AI_Map_Marker...) en la escena.", "OK");
            return;
        }

        var grupo = escena.GetRootGameObjects().FirstOrDefault(g => g.name == "Indicadores");
        if (grupo == null)
        {
            grupo = new GameObject("Indicadores");
            Undo.RegisterCreatedObjectUndo(grupo, "Indicadores");
            SceneManager.MoveGameObjectToScene(grupo, escena);
        }

        var reporte = new List<string>();
        foreach (var marcador in marcadores)
        {
            Vector3 pos = marcador.transform.position;
            var casa = casas.OrderBy(c => DistanciaHorizontal(c.transform.position, pos)).FirstOrDefault();
            string nombre = "Indicador_" + (casa != null ? NombreCorto(casa.name) : "SinCasa");
            if (grupo.transform.Find(nombre) != null) nombre += "_" + (grupo.transform.childCount + 1);

            var raiz = new GameObject(nombre);
            Undo.RegisterCreatedObjectUndo(raiz, "Indicador");
            Undo.SetTransformParent(raiz.transform, grupo.transform, false, "Indicador");
            raiz.transform.SetPositionAndRotation(pos, Quaternion.identity);
            Vector3 ps = grupo.transform.lossyScale;
            raiz.transform.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);

            Undo.SetTransformParent(marcador.transform, raiz.transform, true, "Indicador");
            Undo.RecordObject(marcador, "Indicador");
            marcador.name = "Modelo";

            var indicador = Undo.AddComponent<IndicadorMision>(raiz);
            indicador.modelo = marcador.transform;
            indicador.casaObjetivo = casa != null ? casa.transform : null;
            indicador.escala = escala;
            if (casa != null)
            {
                // Medio ancho de la casa + 3 m: se activa al llegar a la puerta, no al centro.
                var b = UtilidadesEditor.Bounds(casa);
                indicador.radioLlegada = Mathf.Max(b.extents.x, b.extents.z) / escala + 3f;
            }
            EditorUtility.SetDirty(indicador);

            reporte.Add($"{nombre}: sobre '{(casa != null ? casa.name : "ninguna casa")}', radio de llegada {indicador.radioLlegada:0.#} m.");
        }

        Selection.activeGameObject = grupo;
        EditorSceneManager.MarkSceneDirty(escena);
        Mostrar(reporte, "Guarda (Ctrl+S) y dale Play: el indicador flota y gira, y desaparece cuando el electricista llega a la casa.");
    }

    static float DistanciaHorizontal(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // Nombre corto en español para una casa o edificio de Meshy, p. ej. "CasaMadera_2".
    static string NombreCorto(string nombre)
    {
        string n = nombre.ToLowerInvariant();
        var tipos = new (string clave, string corto)[]
        {
            ("modern_wood_house", "CasaMadera"), ("stone_house", "CasaPiedra"), ("old_dilapidated_cottage", "CasaVieja"),
            ("horror_abandoned_house", "CasaAbandonada"), ("under_construction_house", "CasaObra"),
            ("oxxo", "Tienda"), ("school_building", "Escuela"), ("church", "Iglesia"), ("cyber_cafe", "CyberCafe"),
            ("basketball_court", "Cancha"), ("playground", "Juegos"), ("utility_van", "Camioneta"),
        };
        string corto = tipos.FirstOrDefault(t => n.Contains(t.clave)).corto ?? UtilidadesEditor.PrettyName(nombre);

        // "(2)" al final del nombre de Unity -> "_2"
        var m = System.Text.RegularExpressions.Regex.Match(nombre, @"\((\d+)\)\s*$");
        return m.Success ? $"{corto}_{m.Groups[1].Value}" : corto;
    }

    // Tipo de NPC según el nombre de sus modelos hijos (incluye el modelo viejo desactivado).
    static string ClaveDeTipo(GameObject raiz)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("npc_electrician")) return "npc_electrician";
            if (n.Contains("npc_student")) return "npc_student";
        }
        return null;
    }

    // ---------- Utilidades ----------

    static bool EscenaCorrecta(out Scene escena)
    {
        escena = SceneManager.GetActiveScene();
        if (escena.name == EscenaPermitida) return true;
        EditorUtility.DisplayDialog("Electricista",
            $"La escena activa es '{escena.name}'. Este menú solo trabaja sobre '{EscenaPermitida}'.\n" +
            "Haz clic derecho en ella en la jerarquía > Set Active Scene.", "OK");
        return false;
    }

    static bool EsElectricista(GameObject go) => go.name.ToLowerInvariant().Contains(ClaveElectricista);

    // Modelos de NPC de la escena. Si ya están dentro de una raíz configurada, devuelve el modelo.
    static List<GameObject> BuscarModelosNPC(Scene escena)
    {
        var lista = new List<GameObject>();
        foreach (var r in escena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>()))
        {
            var modelo = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
            if (!modelo.name.ToLowerInvariant().Contains(ClaveNPC)) continue;
            if (!lista.Contains(modelo)) lista.Add(modelo);
        }
        return lista;
    }

    static IEnumerable<GameObject> BuscarRaicesMeshy(Scene escena) =>
        escena.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Renderer>())
            .Select(r => PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject)
            .Where(g => g.name.StartsWith("Meshy_AI_"))
            .Distinct();

    static GameObject BuscarTerreno(Scene escena) =>
        BuscarRaicesMeshy(escena).FirstOrDefault(g => g.name.Contains("City_Terrain"));

    static float AlturaNPC(Scene escena)
    {
        foreach (var a in Object.FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Include))
            if (a.gameObject.scene == escena) return a.height * a.transform.lossyScale.y;
        foreach (var c in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include))
            if (c.gameObject.scene == escena && c.GetComponent<CharacterAnimatorBridge>() != null)
                return c.height * c.transform.lossyScale.y;
        return 0f;
    }

    static Camera CamaraPrincipal(Scene escena)
    {
        var camaras = escena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).ToList();
        return camaras.FirstOrDefault(c => c.CompareTag("MainCamera")) ?? camaras.FirstOrDefault();
    }

    static GameObject ObtenerZonas(Scene escena, bool crear)
    {
        var zonas = escena.GetRootGameObjects().FirstOrDefault(g => g.name == NombreZonas);
        if (zonas == null && crear)
        {
            zonas = new GameObject(NombreZonas);
            Undo.RegisterCreatedObjectUndo(zonas, "Zonas");
            SceneManager.MoveGameObjectToScene(zonas, escena);
        }
        return zonas;
    }

    // Sin colliders el electricista atraviesa el piso y cae al vacío.
    //  - Terreno: MeshCollider (hay que caminar sobre su forma real).
    //  - Edificios y vehículos: BoxCollider. Sus mallas de Meshy tienen millones de triángulos;
    //    como MeshCollider pesan muchísimo y llegaron a cerrar Unity al hacer raycasts.
    //  - Casas con interior ("Interior"): MeshCollider, para poder entrar y caminar adentro.
    //  - Techos ("Roof"): sin collider (una caja taparía todo el interior).
    //  - Cancha y juegos: sin collider, para poder caminar sobre ellos (el piso es el terreno).
    //  - Objetos de misión ("Prop": socket, foco, escalera) y NPC: no se tocan.
    // No mueve ni escala nada; solo agrega o cambia componentes de colisión.
    static string AgregarColisiones(Scene escena)
    {
        var terreno = BuscarTerreno(escena);
        int cajas = 0, mallas = 0, quitados = 0;

        foreach (var obj in BuscarRaicesMeshy(escena))
        {
            string n = obj.name.ToLowerInvariant();
            if (n.Contains(ClaveNPC) || n.Contains("map_marker") || n.Contains("_prop_")) continue;
            bool caminable = n.Contains("basketball_court") || n.Contains("playground");
            bool techo = n.Contains("roof");
            bool interior = n.Contains("interior");

            foreach (var filtro in obj.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro.sharedMesh == null) continue;
                var go = filtro.gameObject;

                if (obj == terreno || interior)
                {
                    // Forma real: piso, paredes y puertas. Se quitan las cajas que lo tapaban.
                    foreach (var caja0 in go.GetComponents<BoxCollider>()) { Undo.DestroyObjectImmediate(caja0); quitados++; }
                    if (go.GetComponent<MeshCollider>() != null) continue;
                    Undo.AddComponent<MeshCollider>(go).sharedMesh = filtro.sharedMesh;
                    mallas++;
                    continue;
                }

                if (techo)
                {
                    foreach (var c in go.GetComponents<Collider>()) { Undo.DestroyObjectImmediate(c); quitados++; }
                    continue;
                }

                // Los MeshCollider pesados de edificios se reemplazan.
                foreach (var mc in go.GetComponents<MeshCollider>())
                {
                    Undo.DestroyObjectImmediate(mc);
                    quitados++;
                }

                if (caminable || go.GetComponent<Collider>() != null) continue;
                var caja = Undo.AddComponent<BoxCollider>(go);
                caja.center = filtro.sharedMesh.bounds.center;
                caja.size = filtro.sharedMesh.bounds.size;
                cajas++;
            }
        }

        return $"Colisiones: terreno con MeshCollider ({mallas} nuevo/s), {cajas} BoxCollider en edificios y vehículos, " +
               $"{quitados} MeshCollider pesado/s quitado/s. Cancha y juegos sin collider.";
    }

    [MenuItem("Electricista/Ciudad/0. Reparar colisiones (evita que Unity se cierre)", false, 99)]
    static void RepararColisiones()
    {
        if (!EscenaCorrecta(out Scene escena)) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Electricista", "Detén el Play antes de usar este menú.", "OK");
            return;
        }
        string resultado = AgregarColisiones(escena);

        // La cámara del electricista no necesita el rayo automático de OnMouse*.
        foreach (var cam in escena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)))
        {
            Undo.RecordObject(cam, "Cámara");
            cam.eventMask = 0;
        }

        EditorSceneManager.MarkSceneDirty(escena);
        Mostrar(new List<string> { resultado, "Cámaras: rayo automático de mouse desactivado." }, "Guarda la escena (Ctrl+S).");
    }

    // Los NPC no deben formar parte del piso del NavMesh.
    static void ExcluirDelNavMesh(GameObject raiz)
    {
        var mod = UtilidadesEditor.GetOrAdd<NavMeshModifier>(raiz);
        Undo.RecordObject(mod, "Excluir del NavMesh");
        mod.ignoreFromBuild = true;
        mod.applyToChildren = true;
        EditorUtility.SetDirty(mod);
    }

    // En esta escena solo el electricista se controla: sin Tab ni cambio de personaje.
    static IEnumerable<string> QuitarCambioDeControl(Scene escena)
    {
        foreach (var s in Object.FindObjectsByType<ControlSwitcher>(FindObjectsInactive.Include).Where(x => x.gameObject.scene == escena))
        {
            yield return $"Quité ControlSwitcher de '{s.name}' (solo el electricista es controlable).";
            Undo.DestroyObjectImmediate(s);
        }
        foreach (var t in Object.FindObjectsByType<ControlTarget>(FindObjectsInactive.Include).Where(x => x.gameObject.scene == escena))
        {
            yield return $"Quité ControlTarget de '{t.name}'.";
            Undo.DestroyObjectImmediate(t);
        }
    }

    static void Quitar<T>(GameObject raiz) where T : Component
    {
        foreach (var c in raiz.GetComponentsInChildren<T>(true))
            Undo.DestroyObjectImmediate(c);
    }

    static void Mostrar(List<string> reporte, string siguiente)
    {
        string texto = string.Join("\n", reporte) + "\n\n" + siguiente;
        Debug.Log("Electricista > Ciudad:\n" + texto);
        EditorUtility.DisplayDialog("Electricista", texto, "OK");
    }
}
