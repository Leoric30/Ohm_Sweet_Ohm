using UnityEngine;

// Ruta formada por los hijos de este objeto, en orden. Úsala para la camioneta o para NPC.
// Crea hijos vacíos (Punto_01, Punto_02...) y colócalos sobre las calles.
public class WaypointPath : MonoBehaviour
{
    [SerializeField] bool loop = true;
    [SerializeField] Color gizmoColor = new Color(1f, 0.6f, 0f);

    public int Count => transform.childCount;
    public bool Loop => loop;

    public Vector3 GetPoint(int index) => transform.GetChild(Mathf.Clamp(index, 0, Count - 1)).position;

    public int NextIndex(int index)
    {
        if (Count == 0) return 0;
        int next = index + 1;
        if (next < Count) return next;
        return loop ? 0 : Count - 1;
    }

    public bool IsLast(int index) => !loop && index >= Count - 1;

    // Índice del punto más cercano, para que el vehículo empiece donde está.
    public int ClosestIndex(Vector3 position)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < Count; i++)
        {
            float d = (GetPoint(i) - position).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = i; }
        }
        return best;
    }

    void OnDrawGizmos()
    {
        if (Count == 0) return;
        Gizmos.color = gizmoColor;
        float size = HandleSize();
        for (int i = 0; i < Count; i++)
        {
            Vector3 p = GetPoint(i);
            Gizmos.DrawSphere(p, size);
            if (i + 1 < Count) Gizmos.DrawLine(p, GetPoint(i + 1));
            else if (loop && Count > 1) Gizmos.DrawLine(p, GetPoint(0));
        }
    }

    float HandleSize()
    {
        // Tamaño de las esferas proporcional a la distancia entre puntos (la escena es pequeña).
        if (Count < 2) return 0.05f;
        return Mathf.Max(0.0005f, Vector3.Distance(GetPoint(0), GetPoint(1)) * 0.05f);
    }
}
