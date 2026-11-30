using System;
using System.Collections.Generic;
using UnityEngine;

// Controla una misión completa: intentos del procedimiento, vidas, pago y recompensas.
// Une LevelDefinition, ProcedureStateMachine, LifeSystem y Wallet.
public class LevelController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] LifeSystem lives;
    [SerializeField] Wallet wallet;

    [Header("Economía")]
    [Tooltip("Porcentaje del pago si el nivel ya se completó antes.")]
    [Range(0f, 1f)] public float repeatPayRatio = 0.4f;
    [Tooltip("Porcentaje del pago en modo práctica.")]
    [Range(0f, 1f)] public float practicePayRatio = 0.2f;
    [Tooltip("Bonificación si el trabajo se hace sin fallos.")]
    [Range(0f, 1f)] public float perfectBonusRatio = 0.25f;

    public event Action<StepResult, int> StepFailed;     // (resultado, vidas restantes)
    public event Action<int, string> LevelCompleted;     // (monedas pagadas, herramienta recompensa)
    public event Action NoLivesLeft;                     // regresa a la oficina

    ProcedureStateMachine procedure;
    LevelDefinition current;
    bool practiceMode;
    bool hadFailure;

    // Niveles completados al menos una vez (persistir en SaveSystem más adelante).
    readonly HashSet<string> completedLevels = new HashSet<string>();

    public bool IsPractice => practiceMode;
    public ProcedureStep ExpectedStep => procedure != null ? procedure.Expected : ProcedureStep.Done;

    public void StartLevel(LevelDefinition level, bool practice)
    {
        current = level;
        practiceMode = practice;
        hadFailure = false;
        procedure = new ProcedureStateMachine();
    }

    // Llamar desde la interacción del jugador en cada paso.
    public StepResult Attempt(ProcedureStep step, string toolId = null, bool correctWiring = true)
    {
        if (current == null) throw new InvalidOperationException("No hay nivel iniciado.");

        var result = procedure.Attempt(step, toolId, correctWiring);
        if (result.Ok)
        {
            if (procedure.IsComplete) Complete();
            return result;
        }

        hadFailure = true;

        // En modo práctica el error se explica, pero no se consume vida.
        if (!practiceMode)
        {
            lives.TryConsumeLife();
        }

        StepFailed?.Invoke(result, lives != null ? lives.Lives : 0);

        if (!practiceMode && lives != null && lives.Lives <= 0)
            NoLivesLeft?.Invoke();

        return result;
    }

    void Complete()
    {
        int pay = current.coinReward;

        if (practiceMode)
            pay = Mathf.RoundToInt(pay * practicePayRatio);
        else if (completedLevels.Contains(current.levelId))
            pay = Mathf.RoundToInt(pay * repeatPayRatio);

        if (!hadFailure && !practiceMode)
            pay += Mathf.RoundToInt(current.coinReward * perfectBonusRatio);

        wallet.AddCoins(pay);

        if (!practiceMode)
            completedLevels.Add(current.levelId);

        string reward = practiceMode ? "" : current.toolReward;
        LevelCompleted?.Invoke(pay, reward);
    }
}
