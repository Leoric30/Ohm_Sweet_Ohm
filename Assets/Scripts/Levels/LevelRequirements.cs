using System.Collections.Generic;

// Verifica si el jugador puede iniciar un nivel: certificación, herramientas y watts.
public static class LevelRequirements
{
    public struct Result
    {
        public bool CanStart;
        public List<string> Missing; // Textos para mostrar en el briefing
    }

    // Esta función no cobra nada: solo revisa. El cobro se hace con UnlockLevel().
    public static Result Evaluate(
        LevelDefinition level,
        ISet<string> certifications,
        ISet<string> tools,
        Wallet wallet,
        bool levelAlreadyUnlocked)
    {
        var missing = new List<string>();

        if (!string.IsNullOrEmpty(level.requiredCertification) &&
            !certifications.Contains(level.requiredCertification))
        {
            missing.Add($"Certificación: {level.requiredCertification}");
        }

        foreach (var tool in level.requiredTools)
        {
            if (!tools.Contains(tool))
                missing.Add($"Herramienta: {tool}");
        }

        // Si ya está desbloqueado, no vuelve a cobrar watts.
        if (!levelAlreadyUnlocked && level.wattsCost > 0 && !wallet.CanAffordWatts(level.wattsCost))
        {
            missing.Add($"Watts: necesitas {level.wattsCost}");
        }

        return new Result { CanStart = missing.Count == 0, Missing = missing };
    }

    // Cobra los watts la primera vez que se desbloquea el nivel.
    // Devuelve false si no alcanza.
    public static bool UnlockLevel(LevelDefinition level, Wallet wallet, HashSet<string> unlockedLevels)
    {
        if (unlockedLevels.Contains(level.levelId)) return true;
        if (!wallet.TrySpendWatts(level.wattsCost)) return false;

        unlockedLevels.Add(level.levelId);
        return true;
    }
}
