using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Configura automáticamente los FBX con rig de Meshy que estén en carpetas NPC_*
// y cuyo nombre contenga "rigged":
//  - Rig Humanoid (los huesos "mixamorig:" se mapean solos), avatar creado desde el modelo.
//  - Walking / Running / Idle en bucle, con rotación y altura horneadas para que no se desvíen.
//  - El avance de la animación (root motion) se descarta: el movimiento lo da ThirdPersonMovement.
// Si el avatar humanoide no es válido, se cae a Generic, que también funciona con el mismo controller.
public class NPCRigImporter : AssetPostprocessor
{
    const string Marker = "electricista-rig-v1";
    static readonly string[] LoopKeys = { "idle", "walk", "run", "jog", "stand", "breath" };

    public static bool IsRiggedNpc(string path)
    {
        path = path.Replace('\\', '/');
        return path.Contains("/NPC_")
            && Path.GetFileName(path).ToLowerInvariant().Contains("rigged")
            && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
    }

    void OnPreprocessModel()
    {
        if (!IsRiggedNpc(assetPath)) return;
        var importer = (ModelImporter)assetImporter;
        if (importer.userData == Marker) return; // ya configurado; respeta cambios manuales

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
    }

    void OnPreprocessAnimation()
    {
        if (!IsRiggedNpc(assetPath)) return;
        var importer = (ModelImporter)assetImporter;
        if (importer.userData == Marker) return;

        var clips = importer.defaultClipAnimations;
        foreach (var c in clips) ConfigureClip(c);
        importer.clipAnimations = clips;
        importer.userData = Marker;
    }

    static void ConfigureClip(ModelImporterClipAnimation c)
    {
        string n = c.name.ToLowerInvariant();
        bool loop = LoopKeys.Any(n.Contains);
        c.loopTime = loop;
        c.loopPose = loop;
        // Rotación y altura dentro de la pose: el personaje no gira ni flota solo.
        c.lockRootRotation = true;
        c.keepOriginalOrientation = true;
        c.lockRootHeightY = true;
        c.heightFromFeet = true;
        // Posición XZ NO se hornea: se va a root motion y se descarta (camina en su lugar).
        c.lockRootPositionXZ = false;
    }

    // Lo usa el menú para forzar la configuración de un FBX ya importado.
    // Devuelve un texto para el reporte.
    public static string ConfigureNow(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return $"{Path.GetFileName(path)}: no es un modelo.";

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        var clips = importer.defaultClipAnimations;
        foreach (var c in clips) ConfigureClip(c);
        importer.clipAnimations = clips;
        importer.userData = Marker;
        importer.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (avatar != null && avatar.isValid && avatar.isHuman)
            return $"{Path.GetFileName(path)}: Humanoid OK, {clips.Length} clip(s).";

        // Plan B: Generic con avatar propio.
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return $"{Path.GetFileName(path)}: el avatar humanoide no fue válido; quedó como Generic (funciona igual).";
    }
}
