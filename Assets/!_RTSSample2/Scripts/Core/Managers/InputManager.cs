using System;
using System.Collections.Generic;
using LgTyLib.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Turns mouse, keyboard and touch into camera movement, taps and orders.
/// Mouse: drag with the left or middle button, wheel to zoom, right click to give orders.
/// Touch: drag with one finger, pinch with two, tap to select, hold to give orders.
/// Presses that start on the interface never reach the map.
/// </summary>
public class InputManager : BaseSingleton<InputManager>
{
    [Tooltip("How far a finger may slip and still count as a tap, in inches.")]
    [SerializeField] private float touchSlop = 0.08f;
    [Tooltip("How far the mouse may slip and still count as a click, in pixels.")]
    [SerializeField] private float mouseSlop = 6f;
    [SerializeField] private float longPressSeconds = 0.4f;
    [Tooltip("Height left after one step of the wheel.")]
    [SerializeField] private float wheelStep = 0.82f;

    /// <summary>A tap or click on the map.</summary>
    public event Action<Vector2> OnMouseLeftClick;
    /// <summary>A right click, or a finger held still on the map.</summary>
    public event Action<Vector2> OnMouseRightClick;

    /// <summary>True while the player uses the touch screen, false once a mouse is used.</summary>
    public static bool UsingTouch { get; private set; }

    private InputAction _up, _down, _left, _right, _higher, _lower, _fast;
    private InputAction _leftButton, _rightButton, _middleButton;

    // Mouse
    private bool _pressed, _dragging;
    private Vector2 _pressAt, _lastMouse;

    // Touch
    private readonly HashSet<int> _mapFingers = new();
    private readonly List<Touch> _held = new();
    private int _fingers, _firstId, _secondId;
    private bool _touchDragging, _canTap;
    private float _touchTime, _lastTouch = -10f, _lastSpread;
    private Vector2 _touchAt, _lastFinger;

    private static CameraController Cam => CameraController.Instance;

    protected override void Awake()
    {
        base.Awake();
        UsingTouch = UnityEngine.Device.Application.isMobilePlatform;

        _up = Key("w", "upArrow");
        _down = Key("s", "downArrow");
        _left = Key("a", "leftArrow");
        _right = Key("d", "rightArrow");
        _higher = Key("q", "pageUp");
        _lower = Key("e", "pageDown");
        _fast = Key("leftShift", "rightShift");
        _leftButton = new InputAction("LeftButton", InputActionType.Button, "<Mouse>/leftButton");
        _rightButton = new InputAction("RightButton", InputActionType.Button, "<Mouse>/rightButton");
        _middleButton = new InputAction("MiddleButton", InputActionType.Button, "<Mouse>/middleButton");

        _leftButton.performed += c => Press(PositionOf(c), false);
        _leftButton.canceled += _ => Release(true);
        _middleButton.performed += c => Press(PositionOf(c), true);
        _middleButton.canceled += _ => Release(false);
        _rightButton.performed += c => RightClick(PositionOf(c));
    }

    private static InputAction Key(string a, string b)
    {
        var action = new InputAction(a, InputActionType.Button, "<Keyboard>/" + a);
        action.AddBinding("<Keyboard>/" + b);
        return action;
    }

    private IEnumerable<InputAction> Actions()
    {
        yield return _up; yield return _down; yield return _left; yield return _right;
        yield return _higher; yield return _lower; yield return _fast;
        yield return _leftButton; yield return _rightButton; yield return _middleButton;
    }

    private void OnEnable()
    {
        foreach (InputAction a in Actions()) a.Enable();
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        foreach (InputAction a in Actions()) a.Disable();
        EnhancedTouchSupport.Disable();
    }

    protected override void OnDestroy()
    {
        foreach (InputAction a in Actions()) a.Dispose();
        base.OnDestroy();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) LetGo();
    }

    private void Update()
    {
        if (GameHUD.IsBlocking) LetGo();
        ReadTouch();
        ReadMouse();
        ReadKeys();
        Cam.Tick();
    }

    /// <summary>Forgets every press, for example because a card opened on top of the map.</summary>
    private void LetGo()
    {
        if ((_dragging || _touchDragging) && CameraController.TryGetInstance(out var cam)) cam.EndDrag();
        _pressed = _dragging = _touchDragging = _canTap = false;
        _mapFingers.Clear();
        _fingers = 0;
    }

    // ── Keyboard ───────────────────────────────────────────────────

    private void ReadKeys()
    {
        if (GameHUD.IsBlocking) { Cam.SetKeys(Vector2.zero, 0f, false); return; }
        var move = new Vector2(Axis(_right, _left), Axis(_up, _down));
        Cam.SetKeys(move, Axis(_higher, _lower), _fast.IsPressed());
    }

    private static float Axis(InputAction plus, InputAction minus) =>
        (plus.IsPressed() ? 1f : 0f) - (minus.IsPressed() ? 1f : 0f);

    // ── Mouse ──────────────────────────────────────────────────────

    /// <summary>Some systems also report fingers as a mouse. Those clicks were already handled as touches.</summary>
    private bool MouseIsFinger => Touch.activeTouches.Count > 0 || Time.unscaledTime - _lastTouch < 0.5f;

    private static Vector2 PositionOf(InputAction.CallbackContext c) => ((Mouse)c.control.device).position.ReadValue();

    private void Press(Vector2 at, bool dragAtOnce)
    {
        if (_pressed || MouseIsFinger || !OnMap(at)) return;
        UsingTouch = false;
        _pressed = true;
        _dragging = dragAtOnce;
        _pressAt = _lastMouse = at;
        Cam.BeginDrag();
    }

    private void Release(bool canClick)
    {
        if (!_pressed) return;
        if (canClick && !_dragging) OnMouseLeftClick?.Invoke(_pressAt);
        _pressed = _dragging = false;
        Cam.EndDrag();
    }

    private void RightClick(Vector2 at)
    {
        if (MouseIsFinger || !OnMap(at)) return;
        UsingTouch = false;
        OnMouseRightClick?.Invoke(at);
    }

    private void ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || MouseIsFinger) return;
        Vector2 at = mouse.position.ReadValue();

        if (_pressed)
        {
            if (!_dragging && Vector2.Distance(at, _pressAt) > mouseSlop) { _dragging = true; _lastMouse = at; }
            if (_dragging && at != _lastMouse) Cam.Drag(_lastMouse, at);
            _lastMouse = at;
        }

        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f && OnMap(at))
        {
            UsingTouch = false;
            Cam.ZoomBy(Mathf.Pow(wheelStep, Mathf.Clamp(wheel, -3f, 3f)), at);
        }
    }

    private static bool OnMap(Vector2 screen) => !GameHUD.IsBlocking && !GameHUD.IsPointerOverUI(screen);

    // ── Touch ──────────────────────────────────────────────────────

    private void ReadTouch()
    {
        _held.Clear();
        bool cancelled = false;
        foreach (Touch t in Touch.activeTouches)
        {
            _lastTouch = Time.unscaledTime;
            UsingTouch = true;
            if (t.phase == TouchPhase.Began && OnMap(t.screenPosition)) _mapFingers.Add(t.touchId);
            if (!_mapFingers.Contains(t.touchId)) continue;
            if (t.phase is TouchPhase.Ended or TouchPhase.Canceled)
            {
                cancelled |= t.phase == TouchPhase.Canceled;
                _mapFingers.Remove(t.touchId);
            }
            else _held.Add(t);
        }

        if (_held.Count == 0)
        {
            if (_fingers == 0) return;
            if (_canTap && !cancelled) OnMouseLeftClick?.Invoke(_touchAt);
            if (_touchDragging) Cam.EndDrag();
            _touchDragging = _canTap = false;
        }
        else if (_held.Count == 1) OneFinger(_held[0]);
        else TwoFingers(_held[0], _held[1]);
        _fingers = Mathf.Min(_held.Count, 2);
    }

    private void OneFinger(Touch t)
    {
        Vector2 at = t.screenPosition;
        if (_fingers != 1 || _firstId != t.touchId)
        {
            // After a pinch the remaining finger carries on dragging and is never a tap.
            _canTap = _fingers == 0;
            _touchDragging = !_canTap;
            _firstId = t.touchId;
            _touchAt = _lastFinger = at;
            _touchTime = Time.unscaledTime;
            Cam.BeginDrag();
            if (_canTap) Cam.EndDrag(); // a finger on a sliding map only stops it
            return;
        }

        if (_canTap && Vector2.Distance(at, _touchAt) > touchSlop * Dpi)
        {
            _canTap = false;
            _touchDragging = true;
            _lastFinger = at; // starts from here, without a jump
            Cam.BeginDrag();
        }
        if (_touchDragging && at != _lastFinger) Cam.Drag(_lastFinger, at);
        _lastFinger = at;

        if (_canTap && Time.unscaledTime - _touchTime > longPressSeconds && PlayerController.Instance.CanOrder)
        {
            _canTap = false;
            OnMouseRightClick?.Invoke(_touchAt);
        }
    }

    private void TwoFingers(Touch a, Touch b)
    {
        Vector2 middle = (a.screenPosition + b.screenPosition) * 0.5f;
        float spread = Vector2.Distance(a.screenPosition, b.screenPosition);
        if (_fingers == 2 && _firstId == a.touchId && _secondId == b.touchId)
        {
            if (middle != _lastFinger || spread != _lastSpread) Cam.Pinch(_lastFinger, _lastSpread, middle, spread);
        }
        else if (_touchDragging) Cam.EndDrag();
        _canTap = _touchDragging = false;
        _firstId = a.touchId;
        _secondId = b.touchId;
        _lastFinger = middle;
        _lastSpread = Mathf.Max(1f, spread);
    }

    private static float Dpi
    {
        get
        {
            float dpi = UnityEngine.Device.Screen.dpi;
            return dpi > 0f ? dpi : 160f;
        }
    }
}
