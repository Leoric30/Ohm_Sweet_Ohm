using System;
using UnityEngine;

// Vidas del técnico con regeneración de una en una cada 10 minutos (tiempo real).
// Sobrevive a cerrar el juego: guarda la hora UTC en que llega la siguiente vida.
// El modo práctica NO llama a TryConsumeLife().
public class LifeSystem : MonoBehaviour
{
    public const int MaxLives = 3;
    public static readonly TimeSpan RegenInterval = TimeSpan.FromMinutes(10);

    const string LivesKey = "life.count";
    const string NextRegenKey = "life.nextRegenUtc";

    public int Lives { get; private set; }
    public DateTime NextRegenUtc { get; private set; }
    public event Action<int> LivesChanged;

    void Awake()
    {
        Lives = Mathf.Clamp(PlayerPrefs.GetInt(LivesKey, MaxLives), 0, MaxLives);

        long ticks = 0;
        long.TryParse(PlayerPrefs.GetString(NextRegenKey, "0"), out ticks);
        NextRegenUtc = ticks == 0 ? DateTime.UtcNow + RegenInterval : new DateTime(ticks, DateTimeKind.Utc);

        CatchUpRegen();
    }

    void Update()
    {
        if (Lives < MaxLives && DateTime.UtcNow >= NextRegenUtc)
            GainLife(save: true);
    }

    // Solo en misiones calificadas. Devuelve false si no hay vidas.
    public bool TryConsumeLife()
    {
        if (Lives <= 0) return false;

        bool wasFull = Lives == MaxLives;
        Lives--;
        if (wasFull)
            NextRegenUtc = DateTime.UtcNow + RegenInterval;

        Save();
        LivesChanged?.Invoke(Lives);
        return true;
    }

    // Aplica las vidas que se regeneraron mientras el juego estaba cerrado.
    void CatchUpRegen()
    {
        while (Lives < MaxLives && DateTime.UtcNow >= NextRegenUtc)
            GainLife(save: false);

        Save();
    }

    void GainLife(bool save)
    {
        Lives++;

        // El siguiente timer parte de la hora en que debía llegar esta vida,
        // así el conteo es exacto aunque el jugador tarde en volver.
        if (Lives < MaxLives)
            NextRegenUtc = NextRegenUtc + RegenInterval;
        else
            NextRegenUtc = DateTime.UtcNow;

        if (save) Save();
        LivesChanged?.Invoke(Lives);
    }

    void Save()
    {
        PlayerPrefs.SetInt(LivesKey, Lives);
        PlayerPrefs.SetString(NextRegenKey, NextRegenUtc.Ticks.ToString());
        PlayerPrefs.Save();
    }
}
