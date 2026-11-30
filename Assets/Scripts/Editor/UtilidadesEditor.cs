using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

// Funciones de apoyo para el menú Electricista > Ciudad (CiudadNPCMenu). No agrega menús.
// Cada NPC se envuelve en un objeto raíz sin rotación ni escala (los FBX de Meshy vienen girados
// -90° en X y con escalas grandes). La raíz es la que se mueve; el modelo queda como hijo visual,
// así se puede cambiar por la versión con rig sin rehacer nada.
public static class UtilidadesEditor
{
    internal const float HumanHeight = 1.75f;
    internal const string ControllerPath = "Assets/Animations/NPC_Locomocion.controller";

    // ---------- Modelos con rig ----------

    // Cambia el modelo sin rig por el que tiene rig, con la misma altura y posición.
    // El modelo viejo se desactiva (no se borra ni se renombra).
    internal static void ReplaceVisual(GameObject root, GameObject riggedPrefab, AnimatorController controller)
    {
        string riggedPath = AssetDatabase.GetAssetPath(riggedPrefab);

        foreach (var existing in root.GetComponentsInChildren<Animator>(true))
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(existing.gameObject);
            if (source != null && AssetDatabase.GetAssetPath(source) == riggedPath)
            {
                SetupAnimator(existing.gameObject, controller); // ya estaba; solo actualiza
                Set(root.GetComponent<CharacterAnimatorBridge>(), "animator", existing);
                return;
            }
        }

        float targetHeight;
        var cc = root.GetComponent<CharacterController>();
        var agent = root.GetComponent<NavMeshAgent>();
        if (cc != null) targetHeight = cc.height * root.transform.lossyScale.y;
        else if (agent != null) targetHeight = agent.height * root.transform.lossyScale.y;
        else targetHeight = Bounds(root).size.y;

        var oldVisuals = root.transform.Cast<Transform>()
            .Where(c => c.gameObject.activeSelf && c.GetComponentInChildren<Renderer>() != null && c.GetComponentInChildren<Camera>() == null)
            .Select(c => c.gameObject).ToList();

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(riggedPrefab, root.scene);
        Undo.RegisterCreatedObjectUndo(inst, "NPC con rig");
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;

        StandUp(inst);
        var b = Bounds(inst);
        inst.transform.localScale *= targetHeight / Mathf.Max(b.size.y, 0.00001f);
        b = Bounds(inst);
        Vector3 p = root.transform.position;
        inst.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);

        foreach (var old in oldVisuals)
        {
            Undo.RecordObject(old, "Ocultar modelo sin rig");
            old.SetActive(false);
        }

        var animator = SetupAnimator(inst, controller);
        Set(root.GetComponent<CharacterAnimatorBridge>(), "animator", animator);
    }

    // Coloca un modelo de Meshy de pie, con la altura indicada (unidades de la escena)
    // y con su base apoyada en 'piso' (centrado en X/Z).
    internal static void AjustarModelo(GameObject inst, float altura, Vector3 piso)
    {
        StandUp(inst);
        var b = Bounds(inst);
        inst.transform.localScale *= altura / Mathf.Max(b.size.y, 0.000001f);
        b = Bounds(inst);
        inst.transform.position += new Vector3(piso.x - b.center.x, piso.y - b.min.y, piso.z - b.center.z);
    }

    // Si el modelo quedó acostado (eje Z hacia arriba), lo endereza.
    internal static void StandUp(GameObject inst)
    {
        foreach (var angle in new[] { 0f, -90f, 90f })
        {
            inst.transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
            var b = Bounds(inst);
            if (b.size.y >= 0.6f * Mathf.Max(b.size.x, b.size.z)) return;
        }
        inst.transform.localRotation = Quaternion.identity;
    }

    internal static Animator SetupAnimator(GameObject inst, AnimatorController controller)
    {
        var animator = GetOrAdd<Animator>(inst);
        Undo.RecordObject(animator, "Animator");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;                          // el script mueve; la animación no
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // no se congela en escenas pequeñas
        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Undo.RecordObject(smr, "Animator");
            smr.updateWhenOffscreen = true;
        }
        return animator;
    }

    // ---------- Animator Controller ----------

    // Crea (o recrea) el Animator Controller de locomoción:
    //   Blend tree por Velocidad (m/s): Idle 0 · Walk 1.4 · Run 4   +  Saltar (Jump)  +  Interactuar (Interact)
    // Sin clip Idle, la velocidad de reproducción depende de MotionSpeed: al detenerse, la animación se pausa.
    internal static AnimatorController BuildLocomotionController(List<AnimationClip> clips, string path, out string summary)
    {
        AnimationClip Find(params string[] keys) => clips.FirstOrDefault(c => keys.Any(k => c.name.ToLowerInvariant().Contains(k)));

        var idle = Find("idle", "stand", "breath");
        var walk = Find("walk");
        var run = Find("run", "jog", "sprint");
        var jump = Find("jump");
        var interact = clips.FirstOrDefault(c => c != idle && c != walk && c != run && c != jump);

        if (idle == null && walk == null && run == null)
        {
            summary = "No encontré clips con 'idle', 'walk' o 'run' en el nombre. Clips: " +
                      (clips.Count == 0 ? "ninguno" : string.Join(", ", clips.Select(c => c.name)));
            EditorUtility.DisplayDialog("Electricista", summary, "OK");
            return null;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Animations")) AssetDatabase.CreateFolder("Assets", "Animations");
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        controller.AddParameter("Velocidad", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter { name = "MotionSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        controller.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Interact", AnimatorControllerParameterType.Trigger);

        var sm = controller.layers[0].stateMachine;
        var loco = controller.CreateBlendTreeInController("Locomocion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Velocidad";
        tree.useAutomaticThresholds = false;
        if (idle != null) tree.AddChild(idle, 0f);
        if (walk != null) tree.AddChild(walk, 1.4f);
        if (run != null) tree.AddChild(run, 4f);
        sm.defaultState = loco;

        if (idle == null)
        {
            loco.speedParameterActive = true;
            loco.speedParameter = "MotionSpeed";
        }

        AddOneShot(sm, loco, jump, "Saltar", "Jump");
        AddOneShot(sm, loco, interact, "Interactuar", "Interact");

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        string Describe(AnimationClip c) => c != null ? c.name : "—";
        summary = $"Animator: {path}\n  Idle: {Describe(idle)}{(idle == null ? " (al detenerse se pausa la caminata)" : "")}\n" +
                  $"  Caminar: {Describe(walk)}   Correr: {Describe(run)}\n  Saltar: {Describe(jump)}   Interactuar: {Describe(interact)}";
        return controller;
    }

    static void AddOneShot(AnimatorStateMachine sm, AnimatorState loco, AnimationClip clip, string stateName, string trigger)
    {
        if (clip == null) return;
        var state = sm.AddState(stateName);
        state.motion = clip;

        var go = loco.AddTransition(state);
        go.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        go.hasExitTime = false;
        go.duration = 0.1f;

        var back = state.AddTransition(loco);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.15f;
    }

    internal static IEnumerable<AnimationClip> ClipsAt(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"));

    // ---------- Escena ----------

    // Crea (o reutiliza) una raíz en los pies del modelo, sin rotación ni escala, y mete el modelo como hijo.
    internal static GameObject Wrap(GameObject model, string prefix, out Bounds bounds, bool alignToLongestAxis)
    {
        bounds = Bounds(model);
        var parent = model.transform.parent;
        if (parent != null && (parent.GetComponent<CharacterAnimatorBridge>() != null || parent.GetComponent<VehicleController>() != null))
            return parent.gameObject; // ya estaba configurado: se actualiza en lugar de duplicar

        var root = new GameObject($"{prefix}_{PrettyName(model.name)}");
        Undo.RegisterCreatedObjectUndo(root, "Configurar " + prefix);
        if (parent != null) Undo.SetTransformParent(root.transform, parent, false, "Configurar " + prefix);

        root.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        if (alignToLongestAxis && bounds.size.x > bounds.size.z)
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // 'adelante' = eje más largo

        // Escala del padre: la raíz no debe heredar escala extra.
        Vector3 ps = parent != null ? parent.lossyScale : Vector3.one;
        root.transform.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);

        Undo.SetTransformParent(model.transform, root.transform, true, "Configurar " + prefix);
        return root;
    }

    internal static Bounds Bounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    internal static string PrettyName(string n)
    {
        string s = n.ToLower();
        if (s.Contains("npc_electrician")) return "Electricista";
        if (s.Contains("npc_student")) return "Estudiante";
        if (s.Contains("utility_van")) return "Camioneta";
        return Path.GetFileNameWithoutExtension(n).Replace("Meshy_AI_", "");
    }

    internal static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    internal static void Set(Object target, string field, object value)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning($"Electricista: {target.GetType().Name}.{field} no existe."); return; }
        switch (value)
        {
            case float f: p.floatValue = f; break;
            case bool bo: p.boolValue = bo; break;
            case string st: p.stringValue = st; break;
            case Vector3 v: p.vector3Value = v; break;
            case Object o: p.objectReferenceValue = o; break;
            case null: p.objectReferenceValue = null; break;
        }
        so.ApplyModifiedProperties();
    }
}
