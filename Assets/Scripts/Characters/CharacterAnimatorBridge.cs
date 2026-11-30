using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Pasa la velocidad del personaje al Animator (parámetros Velocidad, Grounded, Jump, Interact).
// "Velocidad" es un float en metros reales por segundo.
// Funciona con CharacterController (NPC controlado por teclado) o NavMeshAgent (NPC que camina solo).
// Si el modelo todavía no tiene rig/Animator, no hace nada y ProceduralWalkBob da el movimiento.
public class CharacterAnimatorBridge : MonoBehaviour
{
    [SerializeField] Animator animator;

    [Header("Parámetros del Animator (si no existen, se ignoran)")]
    [SerializeField] string speedParam = "Velocidad";
    [SerializeField] string groundedParam = "Grounded";
    [SerializeField] string jumpTrigger = "Jump";
    [SerializeField] string interactTrigger = "Interact";
    [Tooltip("Velocidad de reproducción de la locomoción. Si no hay clip Idle, al detenerse la animación se pausa.")]
    [SerializeField] string motionSpeedParam = "MotionSpeed";
    [Tooltip("Velocidad (m/s) a la que la animación ya corre a velocidad normal.")]
    [SerializeField] float motionSpeedFullAt = 0.6f;

    [Tooltip("Suavizado del parámetro Speed (segundos).")]
    [SerializeField] float speedDamping = 0.1f;
    [Tooltip("Tamaño del modelo respecto a una persona real de 1.75 m. Speed se envía en m/s reales.")]
    [SerializeField] float unitScale = 1f;

    CharacterController controller;
    NavMeshAgent agent;
    Vector3 lastPosition;
    readonly HashSet<int> available = new HashSet<int>();

    int speedHash, groundedHash, jumpHash, interactHash, motionSpeedHash;

    // Velocidad horizontal en m/s reales (ya dividida entre unitScale).
    public float CurrentSpeed { get; private set; }
    public bool HasAnimator => animator != null && animator.runtimeAnimatorController != null;
    public float UnitScale { get => unitScale; set => unitScale = Mathf.Max(0.0001f, value); }

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        controller = GetComponent<CharacterController>();
        agent = GetComponent<NavMeshAgent>();
        lastPosition = transform.position;

        speedHash = Animator.StringToHash(speedParam);
        groundedHash = Animator.StringToHash(groundedParam);
        jumpHash = Animator.StringToHash(jumpTrigger);
        interactHash = Animator.StringToHash(interactTrigger);
        motionSpeedHash = Animator.StringToHash(motionSpeedParam);
        CacheParameters();
    }

    void CacheParameters()
    {
        available.Clear();
        if (!HasAnimator) return;
        foreach (var p in animator.parameters) available.Add(p.nameHash);
    }

    void Update()
    {
        Vector3 velocity;
        if (agent != null && agent.enabled) velocity = agent.velocity;
        else if (controller != null && controller.enabled) velocity = controller.velocity;
        else velocity = (transform.position - lastPosition) / Mathf.Max(Time.deltaTime, 0.0001f);

        lastPosition = transform.position;
        velocity.y = 0f;
        CurrentSpeed = velocity.magnitude / unitScale;

        if (!HasAnimator) return;

        float smoothed = CurrentSpeed;
        if (available.Contains(speedHash))
        {
            animator.SetFloat(speedHash, CurrentSpeed, speedDamping, Time.deltaTime);
            smoothed = animator.GetFloat(speedHash);
        }

        if (available.Contains(motionSpeedHash))
            animator.SetFloat(motionSpeedHash, Mathf.Clamp01(smoothed / Mathf.Max(motionSpeedFullAt, 0.01f)));

        if (available.Contains(groundedHash))
            animator.SetBool(groundedHash, controller == null || controller.isGrounded);
    }

    public void TriggerJump() => Trigger(jumpHash);
    public void TriggerInteract() => Trigger(interactHash);

    void Trigger(int hash)
    {
        if (HasAnimator && available.Contains(hash)) animator.SetTrigger(hash);
    }

    // Llamar si cambias el modelo o el Animator Controller en tiempo de juego.
    public void SetAnimator(Animator newAnimator)
    {
        animator = newAnimator;
        CacheParameters();
    }
}
