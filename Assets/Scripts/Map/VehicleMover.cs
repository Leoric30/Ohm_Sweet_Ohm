using System;
using System.Collections;
using UnityEngine;

// Mueve el vehículo del técnico entre nodos del mapa.
// Versión inicial: línea recta. Más adelante se puede cambiar por una ruta con puentes y carreteras.
public class VehicleMover : MonoBehaviour
{
    [SerializeField] float speed = 6f;
    [SerializeField] float turnSpeed = 8f;

    public bool IsMoving { get; private set; }
    public event Action<MapNode> Arrived;

    public void TravelTo(MapNode node)
    {
        if (IsMoving || node == null) return;
        StartCoroutine(Move(node));
    }

    IEnumerator Move(MapNode node)
    {
        IsMoving = true;
        Vector3 target = node.Anchor;

        while (Vector3.Distance(transform.position, target) > 0.05f)
        {
            Vector3 step = target - transform.position;
            step.y = 0f;

            if (step.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(step.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
            }

            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            yield return null;
        }

        IsMoving = false;
        Arrived?.Invoke(node);
    }
}
