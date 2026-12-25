using LgTyLib.Core;
using UnityEngine;

/// <summary>
/// The map camera. Dragging and pinching keep the ground glued to the fingers, letting go carries on
/// with a little momentum, and the wheel and the keys ease in and out. InputManager calls Tick() once a
/// frame, after it has read the input, so everything drawn later in the frame sees the final position.
/// </summary>
public class CameraController : BaseSingleton<CameraController>
{
    [Header("Feel")]
    [Tooltip("Key movement per second, as a share of the camera height, so it feels the same at every zoom.")]
    [SerializeField] private float keySpeed = 1.3f;
    [SerializeField] private float fastKeyMultiplier = 2.2f;
    [Tooltip("How quickly key movement starts and stops. Higher is snappier.")]
    [SerializeField] private float keyResponse = 12f;
    [Tooltip("How quickly the camera reaches the height asked for by the wheel. Higher is snappier.")]
    [SerializeField] private float zoomResponse = 14f;
    [Tooltip("How quickly the map stops after it was thrown. Higher stops sooner.")]
    [SerializeField] private float throwFriction = 4.5f;
    [SerializeField] private float maxThrowSpeed = 5f;

    [Header("Height Limits")]
    [SerializeField] private float maxHeight = 10000f;
    [SerializeField] private float minHeight = 500f;

    [Header("Movement Rectangle")]
    [SerializeField] private float rectMinX = -5000f;
    [SerializeField] private float rectMaxX = 5000f;
    [SerializeField] private float rectMinZ = -5000f;
    [SerializeField] private float rectMaxZ = 5000f;

    [Header("Pitch by height")]
    [SerializeField] private float lowHeightPitch = -70f;
    [SerializeField] private float highHeightPitch = -90f;
    [SerializeField] private AnimationCurve pitchCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    public Camera mainCamera { get; private set; }
    public float Height => transform.position.y;

    private Vector2 _keyInput, _keyVelocity;   // in camera heights per second
    private float _keyZoom, _keyZoomVelocity;

    private bool _dragging;
    private Vector3 _dragDelta;                // ground moved by the pointer since the last Tick
    private Vector3 _throwVelocity;            // ground units per second

    private float _targetHeight = -1f;
    private Vector2 _zoomAnchor;

    private bool _gliding;
    private float _glideTime, _glideDuration;
    private Vector3 _glideFrom, _glideTo;      // x and z are the point looked at, y is the height

    protected override void Awake()
    {
        base.Awake();
        mainCamera = GetComponentInChildren<Camera>();
    }

    private void Start()
    {
        SetHeight(transform.position.y);
        MoveBy(Vector3.zero);
    }

    // ── Input ──────────────────────────────────────────────────────

    /// <summary>Held keys: move is right/up on the screen, zoom above 0 goes higher.</summary>
    public void SetKeys(Vector2 move, float zoom, bool fast)
    {
        _keyInput = Vector2.ClampMagnitude(move, 1f) * (keySpeed * (fast ? fastKeyMultiplier : 1f));
        _keyZoom = zoom;
        if (move != Vector2.zero || zoom != 0f) StopMoving();
    }

    public void BeginDrag()
    {
        StopMoving();
        _dragging = true;
    }

    /// <summary>Moves the map so that the ground follows the pointer.</summary>
    public void Drag(Vector2 fromScreen, Vector2 toScreen)
    {
        if (!GroundPoint(fromScreen, out Vector3 a) || !GroundPoint(toScreen, out Vector3 b)) return;
        MoveBy(a - b);
        _dragDelta += a - b;
    }

    /// <summary>Lets go of the map. It keeps sliding if the pointer was still moving.</summary>
    public void EndDrag()
    {
        _dragging = false;
        _dragDelta = Vector3.zero;
        _throwVelocity = Vector3.ClampMagnitude(_throwVelocity, maxThrowSpeed * Height);
        if (_throwVelocity.magnitude < 0.25f * Height) _throwVelocity = Vector3.zero;
    }

    /// <summary>Two fingers: spreading them zooms, moving them pans, turning nothing.</summary>
    public void Pinch(Vector2 fromMiddle, float fromDistance, Vector2 toMiddle, float toDistance)
    {
        StopMoving();
        if (!GroundPoint(fromMiddle, out Vector3 before)) return;
        SetHeight(Height * fromDistance / Mathf.Max(1f, toDistance));
        if (GroundPoint(toMiddle, out Vector3 after)) MoveBy(before - after);
    }

    /// <summary>Zooms by a factor (below 1 = closer), keeping the point under the cursor in place.</summary>
    public void ZoomBy(float factor, Vector2 screenPoint)
    {
        float from = _targetHeight > 0f ? _targetHeight : Height;
        StopMoving();
        _targetHeight = Mathf.Clamp(from * factor, minHeight, maxHeight);
        _zoomAnchor = screenPoint;
    }

    /// <summary>Jumps to a point on the map.</summary>
    public void FocusOn(Vector3 worldPoint, float height)
    {
        StopMoving();
        LookAt(worldPoint.x, worldPoint.z, height);
    }

    /// <summary>Flies to a point on the map, the short way around the world. Any input stops the flight.</summary>
    public void GlideTo(Vector3 worldPoint, float height, float seconds = 0.6f)
    {
        StopMoving();
        Vector3 at = transform.position;
        float width = rectMaxX - rectMinX;
        float dx = Mathf.Repeat(worldPoint.x - at.x + width * 0.5f, width) - width * 0.5f;
        _glideFrom = new Vector3(at.x, at.y, at.z + LookAhead(at.y));
        _glideTo = new Vector3(at.x + dx, Mathf.Clamp(height, minHeight, maxHeight), worldPoint.z);
        _glideDuration = seconds;
        _glideTime = 0f;
        _gliding = true;
    }

    private void StopMoving()
    {
        _gliding = false;
        _targetHeight = -1f;
        _throwVelocity = Vector3.zero;
        _dragDelta = Vector3.zero;
    }

    // ── Movement over time ─────────────────────────────────────────

    public void Tick()
    {
        // A long frame must not turn into a jump.
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (dt <= 0f) return;

        if (_dragging)
        {
            // Averaged over the last few frames. Holding still brings it back to zero.
            _throwVelocity = Vector3.Lerp(_throwVelocity, _dragDelta / dt, Ease(18f, dt));
            _dragDelta = Vector3.zero;
        }
        else if (_throwVelocity != Vector3.zero)
        {
            MoveBy(_throwVelocity * dt);
            _throwVelocity *= Mathf.Exp(-throwFriction * dt);
            if (_throwVelocity.magnitude < 0.01f * Height) _throwVelocity = Vector3.zero;
        }

        _keyVelocity = Vector2.Lerp(_keyVelocity, _keyInput, Ease(keyResponse, dt));
        if (_keyVelocity.sqrMagnitude > 1e-5f) MoveBy(new Vector3(_keyVelocity.x, 0f, _keyVelocity.y) * (Height * dt));
        else _keyVelocity = Vector2.zero;

        _keyZoomVelocity = Mathf.Lerp(_keyZoomVelocity, _keyZoom, Ease(keyResponse, dt));
        if (Mathf.Abs(_keyZoomVelocity) > 0.003f)
            ZoomAround(ScreenCenter, Height * Mathf.Exp(_keyZoomVelocity * 1.8f * dt));

        if (_targetHeight > 0f)
        {
            float next = Mathf.Lerp(Height, _targetHeight, Ease(zoomResponse, dt));
            bool arrived = Mathf.Abs(next - _targetHeight) < _targetHeight * 0.002f;
            ZoomAround(_zoomAnchor, arrived ? _targetHeight : next);
            if (arrived) _targetHeight = -1f;
        }

        if (_gliding)
        {
            _glideTime += dt;
            float t = Mathf.SmoothStep(0f, 1f, _glideTime / _glideDuration);
            float height = _glideFrom.y * Mathf.Pow(_glideTo.y / _glideFrom.y, t);
            LookAt(Mathf.Lerp(_glideFrom.x, _glideTo.x, t), Mathf.Lerp(_glideFrom.z, _glideTo.z, t), height);
            if (_glideTime >= _glideDuration) _gliding = false;
        }
    }

    private static float Ease(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

    private static Vector2 ScreenCenter => new(Screen.width * 0.5f, Screen.height * 0.5f);

    // ── Placing the camera ─────────────────────────────────────────

    private void ZoomAround(Vector2 screen, float height)
    {
        bool anchored = GroundPoint(screen, out Vector3 before);
        SetHeight(height);
        if (anchored && GroundPoint(screen, out Vector3 after)) MoveBy(before - after);
    }

    private void SetHeight(float height)
    {
        Vector3 pos = transform.position;
        pos.y = Mathf.Clamp(height, minHeight, maxHeight);
        transform.position = pos;
        Vector3 euler = mainCamera.transform.localEulerAngles;
        mainCamera.transform.localRotation = Quaternion.Euler(PitchAt(pos.y), euler.y, euler.z);
    }

    private void LookAt(float x, float z, float height)
    {
        SetHeight(height);
        Vector3 pos = transform.position;
        transform.position = new Vector3(x, pos.y, z - LookAhead(pos.y));
        MoveBy(Vector3.zero);
    }

    private void MoveBy(Vector3 delta)
    {
        Vector3 pos = transform.position + new Vector3(delta.x, 0f, delta.z);
        pos.x = rectMinX + Mathf.Repeat(pos.x - rectMinX, rectMaxX - rectMinX);

        // The higher the camera, the closer to the equator it stays, so the empty space beyond the poles
        // never fills the screen.
        float ahead = LookAhead(pos.y);
        float margin = pos.y * Mathf.Tan(mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.8f;
        float middle = (rectMinZ + rectMaxZ) * 0.5f;
        float reach = Mathf.Max(0f, (rectMaxZ - rectMinZ) * 0.5f - margin);
        pos.z = Mathf.Clamp(pos.z + ahead, middle - reach, middle + reach) - ahead;
        transform.position = pos;
    }

    private float PitchAt(float height) =>
        Mathf.Lerp(lowHeightPitch, highHeightPitch, pitchCurve.Evaluate(Mathf.InverseLerp(minHeight, maxHeight, height)));

    /// <summary>How far in front of the camera the middle of the screen touches the ground.</summary>
    private float LookAhead(float height) => height / Mathf.Tan(PitchAt(height) * Mathf.Deg2Rad);

    private bool GroundPoint(Vector2 screen, out Vector3 point)
    {
        Ray ray = mainCamera.ScreenPointToRay(screen);
        point = default;
        if (ray.direction.y > -0.01f) return false;
        point = ray.origin + ray.direction * (ray.origin.y / -ray.direction.y);
        return true;
    }

    public float NormalizedHeightInHeightRange() => (Height - minHeight) / (maxHeight - minHeight);
}
