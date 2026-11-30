using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// En primera persona la cámara queda dentro de la cabeza del personaje.
// Este script hace que su cuerpo no se dibuje para la cámara, pero conserva su sombra.
// Solo cambia el modo de render mientras está activo; al desactivarse lo restaura.
public class OcultarCuerpoPrimeraPersona : MonoBehaviour
{
    [Tooltip("Modelos a ocultar. Vacío = todos los Renderer hijos de este objeto.")]
    [SerializeField] Renderer[] cuerpo = new Renderer[0];

    readonly Dictionary<Renderer, ShadowCastingMode> originales = new Dictionary<Renderer, ShadowCastingMode>();

    void OnEnable()
    {
        var lista = cuerpo != null && cuerpo.Length > 0 ? cuerpo : GetComponentsInChildren<Renderer>(true);
        originales.Clear();
        foreach (var r in lista)
        {
            if (r == null) continue;
            originales[r] = r.shadowCastingMode;
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
    }

    void OnDisable()
    {
        foreach (var par in originales)
            if (par.Key != null) par.Key.shadowCastingMode = par.Value;
        originales.Clear();
    }
}
