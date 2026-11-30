using System;
using UnityEngine;

// Dos monedas del juego:
//   Coins (monedas): se ganan por trabajos; sirven para la tienda.
//   Watts: se ganan con certificaciones y trabajos especiales; sirven para desbloquear niveles.
public class Wallet : MonoBehaviour
{
    const string CoinsKey = "wallet.coins";
    const string WattsKey = "wallet.watts";

    public int Coins { get; private set; }
    public int Watts { get; private set; }

    public event Action<int, int> Changed; // (coins, watts)

    void Awake()
    {
        Coins = Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, 0));
        Watts = Mathf.Max(0, PlayerPrefs.GetInt(WattsKey, 0));
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0) return;
        Coins += amount;
        SaveAndNotify();
    }

    public void AddWatts(int amount)
    {
        if (amount <= 0) return;
        Watts += amount;
        SaveAndNotify();
    }

    public bool CanAffordCoins(int amount) => Coins >= amount;
    public bool CanAffordWatts(int amount) => Watts >= amount;

    public bool TrySpendCoins(int amount)
    {
        if (!CanAffordCoins(amount)) return false;
        Coins -= amount;
        SaveAndNotify();
        return true;
    }

    public bool TrySpendWatts(int amount)
    {
        if (!CanAffordWatts(amount)) return false;
        Watts -= amount;
        SaveAndNotify();
        return true;
    }

    void SaveAndNotify()
    {
        PlayerPrefs.SetInt(CoinsKey, Coins);
        PlayerPrefs.SetInt(WattsKey, Watts);
        PlayerPrefs.Save();
        Changed?.Invoke(Coins, Watts);
    }
}
