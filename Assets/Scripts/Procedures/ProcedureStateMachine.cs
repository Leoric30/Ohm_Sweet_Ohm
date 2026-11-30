using System.Collections.Generic;

// Procedimiento del nivel 2 (contacto quemado).
// Basado en NOM-029-STPS (bloqueo y etiquetado). Verificar la norma antes de publicar.
public enum ProcedureStep
{
    GoToPanel,        // Ir al centro de carga
    IdentifyBreaker,  // Identificar el interruptor correcto
    ApplyLockout,     // Bloquear y etiquetar el interruptor
    VerifyNoVoltage,  // Verificar ausencia de tensión con multímetro
    ReplaceOutlet,    // Reemplazar el contacto
    Reenergize,       // Reenergizar el circuito
    TestOutlet,       // Probar el contacto
    Done
}

public enum FailureType
{
    None,
    OutOfOrder,        // Paso fuera de orden (no consume animación especial)
    TouchedLive,       // Tocar el contacto sin desenergizar -> se calcina
    WrongTester,       // Usar un instrumento que no sirve para verificar -> explosión de chispa
    ReversedWires      // Fase y neutro invertidos -> corto con humo
}

public struct StepResult
{
    public bool Ok;
    public FailureType Failure;
    public string Explanation; // Texto educativo que se muestra tras la muerte cómica
}

public class ProcedureStateMachine
{
    static readonly ProcedureStep[] Order =
    {
        ProcedureStep.GoToPanel,
        ProcedureStep.IdentifyBreaker,
        ProcedureStep.ApplyLockout,
        ProcedureStep.VerifyNoVoltage,
        ProcedureStep.ReplaceOutlet,
        ProcedureStep.Reenergize,
        ProcedureStep.TestOutlet
    };

    public const string RequiredTester = "multimetro_basico";

    int index;

    public ProcedureStep Expected => index < Order.Length ? Order[index] : ProcedureStep.Done;
    public bool IsComplete => index >= Order.Length;

    // Intenta ejecutar un paso.
    // toolId: herramienta usada en el paso (si aplica).
    // correctWiring: si el jugador conectó fase y neutro correctamente.
    public StepResult Attempt(ProcedureStep step, string toolId = null, bool correctWiring = true)
    {
        if (IsComplete)
            return Ok();

        // Tocar el contacto antes de verificar que no hay tensión.
        if (step == ProcedureStep.ReplaceOutlet && IndexOf(ProcedureStep.VerifyNoVoltage) >= index)
        {
            return Fail(FailureType.TouchedLive,
                "Tocaste el contacto sin desenergizar y verificar. Siempre bloquea el interruptor y verifica ausencia de tensión antes de tocar.");
        }

        if (step != Expected)
        {
            return Fail(FailureType.OutOfOrder,
                $"Ese paso iba después. El orden correcto empieza por: {Expected}.");
        }

        if (step == ProcedureStep.VerifyNoVoltage && toolId != RequiredTester)
        {
            return Fail(FailureType.WrongTester,
                "Ese instrumento no sirve para verificar ausencia de tensión. Usa un multímetro en la escala correcta.");
        }

        if (step == ProcedureStep.ReplaceOutlet && !correctWiring)
        {
            return Fail(FailureType.ReversedWires,
                "Fase y neutro estaban invertidos. Identifica cada conductor antes de conectarlo.");
        }

        index++;
        return Ok();
    }

    int IndexOf(ProcedureStep step)
    {
        for (int i = 0; i < Order.Length; i++)
            if (Order[i] == step) return i;
        return int.MaxValue;
    }

    static StepResult Ok() => new StepResult { Ok = true, Failure = FailureType.None, Explanation = "" };

    static StepResult Fail(FailureType type, string explanation) =>
        new StepResult { Ok = false, Failure = type, Explanation = explanation };
}
