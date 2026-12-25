using System;
using System.Collections.Generic;
using LgTyLib.Core;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Turns clicks and keys into selections and orders for the player's country.</summary>
public class PlayerController : BaseSingleton<PlayerController>
{
    public int selectedProvince { get; private set; } = -1;
    public readonly List<Army> selectedArmies = new();

    /// <summary>While true, the next click on the map sends the selected armies there (for touch screens).</summary>
    public bool marchMode { get; private set; }

    /// <summary>While true, tapping armies adds them to the group. The touch version of holding Shift.</summary>
    public bool groupMode { get; private set; }

    /// <summary>True while armies of the player's own country are selected.</summary>
    public bool CanOrder => GameplayManager.Instance.hasStarted && selectedArmies.Count > 0
        && selectedArmies[0].nation == GameplayManager.Instance.playerIndex;

    public event Action OnSelectionChanged;
    public event Action<string> OnHint;

    private void Start()
    {
        MapContainer.Instance.OnProvinceClicked += HandleProvinceClicked;
        GameplayManager.Instance.OnChanged += DropLostArmies;
    }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || !GameplayManager.Instance.hasStarted || GameHUD.IsBlocking) return;
        TimeSimulationManager time = TimeSimulationManager.Instance;
        if (keys.spaceKey.wasPressedThisFrame) time.TogglePause();
        if (keys.digit1Key.wasPressedThisFrame) time.SetTimeScale(1);
        if (keys.digit2Key.wasPressedThisFrame) time.SetTimeScale(2);
        if (keys.digit3Key.wasPressedThisFrame) time.SetTimeScale(4);
        if (GameplayManager.Instance.isObserver)
        {
            if (keys.digit4Key.wasPressedThisFrame) time.SetTimeScale(8);
            if (keys.digit5Key.wasPressedThisFrame) time.SetTimeScale(16);
        }
        if (keys.homeKey.wasPressedThisFrame) FocusCapital();
    }

    private void HandleProvinceClicked(int province)
    {
        if (marchMode) { OrderTo(province); return; }
        groupMode = false;
        selectedArmies.Clear();
        selectedProvince = province;
        Refresh();
    }

    public bool TrySelectArmyAt(Vector2 screenPosition)
    {
        if (!GameplayManager.Instance.hasStarted) return false;
        if (marchMode) return TryOrderToArmyAt(screenPosition);
        // The label is the easiest part to hit, so it comes before the soldiers themselves.
        Army a = GameHUD.ArmyAt(screenPosition, true) ?? ArmyRenderer.Instance.Pick(screenPosition);
        if (a == null) return false;
        SelectArmy(a, groupMode || (Keyboard.current != null && Keyboard.current.shiftKey.isPressed));
        return true;
    }

    /// <summary>An order given on another army's label means the place where that army stands.</summary>
    public bool TryOrderToArmyAt(Vector2 screenPosition)
    {
        if (!CanOrder) return false;
        Army a = GameHUD.ArmyAt(screenPosition, false);
        if (a == null || selectedArmies.Contains(a)) return false;
        OrderTo(a.province);
        return true;
    }

    /// <summary>The scenery islands only answer with a notice. Selection and orders stay as they are.</summary>
    public bool TryClickIslands(Vector3 spot)
    {
        // They look tiny from high up, and a finger is less exact than a mouse.
        float margin = Mathf.Clamp(CameraController.Instance.Height * (InputManager.UsingTouch ? 0.03f : 0.015f), 0.06f, 0.5f);
        if (!SceneryIslands.TryGetInstance(out var islands) || !islands.IsAt(spot, margin)) return false;
        OnHint?.Invoke(islands.notice);
        return true;
    }

    public void SelectArmy(Army a, bool add = false)
    {
        // Only your own armies can be grouped; anyone else's can just be looked at.
        bool mine = a.nation == GameplayManager.Instance.playerIndex;
        if (!add || !mine || (selectedArmies.Count > 0 && selectedArmies[0].nation != a.nation)) selectedArmies.Clear();
        if (!selectedArmies.Remove(a)) selectedArmies.Add(a);
        groupMode &= CanOrder;
        selectedProvince = -1;
        marchMode = false;
        Refresh();
    }

    public void SetMarchMode(bool on) { marchMode = on; groupMode = false; OnSelectionChanged?.Invoke(); }

    public void SetGroupMode(bool on) { groupMode = on; marchMode = false; OnSelectionChanged?.Invoke(); }

    public void ClearSelection()
    {
        selectedArmies.Clear();
        selectedProvince = -1;
        marchMode = groupMode = false;
        Refresh();
    }

    public void OrderTo(int province)
    {
        GameplayManager game = GameplayManager.Instance;
        marchMode = groupMode = false;
        if (CanOrder)
        {
            bool any = false;
            foreach (Army a in selectedArmies) any |= game.OrderMove(a, province);
            // A finger hides the spot it holds, so say that the order was understood.
            if (any && InputManager.UsingTouch) OnHint?.Invoke("On the way.");
            if (!any)
            {
                bool busy = selectedArmies.TrueForAll(a => a.fighting || a.retreating);
                OnHint?.Invoke(busy ? "This army cannot take orders while fighting or retreating."
                                    : "Armies can only enter your land and the land of your enemies.");
            }
        }
        OnSelectionChanged?.Invoke();
    }

    public void FocusCapital()
    {
        GameplayManager game = GameplayManager.Instance;
        if (game.player == null || game.player.capital < 0) return;
        CameraController.Instance.GlideTo(game.graph.center[game.player.capital], 14f);
    }

    private void DropLostArmies()
    {
        if (selectedArmies.RemoveAll(a => !GameplayManager.Instance.armies.Contains(a)) > 0)
        {
            marchMode = false;
            OnSelectionChanged?.Invoke();
        }
    }

    private void Refresh()
    {
        MapContainer.Instance.Highlight(selectedProvince);
        OnSelectionChanged?.Invoke();
    }
}
