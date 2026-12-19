using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>An interactable in the hub: E when close either starts a run (the dungeon gate) or shows a "coming soon" toast.</summary>
public enum StationAction { StartRun, Message, BuyHealth }

public sealed class HubStation : MonoBehaviour
{
    public string title;
    public string message;
    public StationAction action;
    public float reach = 2.4f;
    public Transform player;
    public TMP_Text label;

    InputAction interact;
    bool refreshLabel = true;
    bool wasNear;
    int lastCost;

    void OnEnable()
    {
        refreshLabel = true;
        InputSystem.onActionChange += OnActionChange;
    }

    void OnDisable()
    {
        InputSystem.onActionChange -= OnActionChange;
    }

    void OnActionChange(object source, InputActionChange change)
    {
        if (change == InputActionChange.BoundControlsChanged)
            refreshLabel = true;
    }

    void Start()
    {
        if (player != null && player.TryGetComponent<PlayerInput>(out var input))
            interact = input.actions["Interact"];
    }

    void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }
        if (player == null || interact == null) return;

        Vector2 delta = player.position - transform.position;
        bool near = delta.sqrMagnitude <= reach * reach;
        int cost = action == StationAction.BuyHealth ? HealthCost() : 0;

        if (refreshLabel || near != wasNear || cost != lastCost)
        {
            string shown = action == StationAction.BuyHealth
                ? $"{title}: +1 heart ({cost}c)" : title;
            label.text = near ? $"[{interact.GetBindingDisplayString(0)}] {shown}" : shown;
            label.color = near ? Color.yellow : Color.white;
            wasNear = near;
            lastCost = cost;
            refreshLabel = false;
        }

        if (!near || !interact.WasPressedThisFrame() || GameFlow.Instance == null) return;
        switch (action)
        {
            case StationAction.StartRun: GameFlow.Instance.StartRun(); break;
            case StationAction.BuyHealth: BuyHealth(); break;
            default: GameFlow.Instance.Toast(message); break;
        }
    }

    static int HealthCost() => 10 * (SaveData.Current.bonusHealth + 1);

    void BuyHealth()
    {
        var save = SaveData.Current;
        var cost = HealthCost();
        if (save.coins < cost)
        {
            GameFlow.Instance.Toast($"Need {cost} coins, you have {save.coins}");
            return;
        }

        save.coins -= cost;
        save.bonusHealth++;
        SaveData.Save();
        player.GetComponent<PlayerHealth>().GrowMaxHealth(1);
        GameFlow.Instance.RefreshCoins();
        GameFlow.Instance.Toast("Max health +1");
    }
}
