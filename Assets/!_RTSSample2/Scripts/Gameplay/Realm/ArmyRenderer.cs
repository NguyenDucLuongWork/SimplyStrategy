using System.Collections.Generic;
using LgTyLib.Core;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Draws every visible army as a small squad of vertex-animated soldiers, in GPU-instanced batches.
/// Marching armies play the running clip, fighting ones the shooting clip, idle ones hold their aim.
/// </summary>
public class ArmyRenderer : BaseSingleton<ArmyRenderer>
{
    public struct View { public Army army; public Vector3 position; public float height; public Vector2 screen; }

    [SerializeField] private Mesh soldierMesh;
    [SerializeField] private Material soldierMaterial;

    [Header("Clips (first frame, frame count)")]
    [SerializeField] private Vector2 runClip = new(0, 24);
    [SerializeField] private Vector2 shootClip = new(24, 36);

    [Header("Size on the map")]
    [Tooltip("Height of a soldier in map units. It stays the same at every zoom.")]
    [SerializeField] private float soldierHeight = 0.167f;
    [Tooltip("Above this camera height only the player's and enemy armies are drawn.")]
    [SerializeField] private float strategicCameraHeight = 45f;

    private const int BatchSize = 256;
    private const int Columns = 5;
    private const float ModelHeight = 1.8f;
    private static readonly int TeamColorId = Shader.PropertyToID("_TeamColor");
    private static readonly int AnimId = Shader.PropertyToID("_Anim");

    private readonly Matrix4x4[] _matrices = new Matrix4x4[BatchSize];
    private readonly Vector4[] _colors = new Vector4[BatchSize];
    private readonly Vector4[] _anims = new Vector4[BatchSize];
    private int _count;
    private MaterialPropertyBlock _block;
    private readonly Dictionary<int, int> _slots = new();

    /// <summary>Armies on screen this frame, used for picking and for the UI badges.</summary>
    public readonly List<View> visible = new();

    private void LateUpdate()
    {
        visible.Clear();
        _count = 0;
        GameplayManager game = GameplayManager.Instance;
        Camera cam = CameraController.Instance.mainCamera;
        if (!game.hasStarted) return;
        _block ??= new MaterialPropertyBlock();

        float camHeight = CameraController.Instance.Height;
        float height = soldierHeight;
        float day = TimeSimulationManager.Instance.DayProgress;
        _slots.Clear();
        // From very far away a soldier is smaller than a pixel. Only the label is left to see then.
        bool big = height / (2f * camHeight * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Screen.height > 1f;

        foreach (Army a in game.armies)
        {
            bool relevant = a.nation == game.playerIndex || game.IsActiveForeign(a.nation);
            if (camHeight > strategicCameraHeight && !relevant) continue;

            Vector3 at = game.graph.center[a.province];
            Vector3 forward = Vector3.back; // idle soldiers face the camera
            if (a.IsMoving)
            {
                Vector3 to = game.graph.center[a.path[0]];
                Vector3 step = new Vector3(WorldGraph.WrapDelta(to.x - at.x), to.y - at.y, to.z - at.z);
                at += step * Mathf.Clamp01((a.legProgress + day) / Mathf.Max(0.01f, a.legDays));
                forward = new Vector3(step.x, 0f, step.z).normalized;
            }
            else if (a.fighting)
            {
                forward = Vector3.left * a.battleSide;
                at += new Vector3(a.battleSide * height * 1.4f, 0f, a.battleSlot * height * 2.8f);
            }
            else
            {
                // Armies sharing a province stand next to each other.
                _slots.TryGetValue(a.province, out int slot);
                _slots[a.province] = slot + 1;
                at += new Vector3(slot % 3 * height * 3f, 0f, -Mathf.Max(height * 0.5f, 0.15f) - slot / 3 * height * 2f);
            }

            // The map is drawn at x and x + 360.
            for (int copy = 0; copy < 2; copy++)
            {
                Vector3 pos = at + Vector3.right * (WorldGraph.MapWidth * copy);
                Vector3 view = cam.WorldToViewportPoint(pos);
                if (view.z < 0f || view.x < -0.06f || view.x > 1.06f || view.y < -0.1f || view.y > 1.06f) continue;
                Vector3 mid = cam.WorldToScreenPoint(pos + Vector3.up * height * 0.5f);
                visible.Add(new View { army = a, position = pos, height = height, screen = mid });
                if (big) AddSquad(game, a, pos, forward, height);
            }
        }
        Flush();
    }

    /// <summary>One soldier for every started 1,000 men, so a full army is 10.</summary>
    public static int SoldiersFor(float men) =>
        Mathf.Clamp(Mathf.CeilToInt(men / GameplayManager.RegimentSize), 1, (int)GameplayManager.MaxArmySize / GameplayManager.RegimentSize);

    private void AddSquad(GameplayManager game, Army a, Vector3 pos, Vector3 forward, float height)
    {
        int soldiers = SoldiersFor(a.men);
        Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
        // Seen from high above a standing figure is only a helmet, so lean it back towards the screen's top.
        float lean = Mathf.Max(0f, CameraController.Instance.mainCamera.transform.eulerAngles.x - 50f);
        Quaternion rot = Quaternion.Euler(lean, 0f, 0f) * facing;
        Vector3 scale = Vector3.one * (height / ModelHeight);
        Color color = game.nations[a.nation].color.linear * 1.7f;
        Vector2 clip = a.fighting ? shootClip : a.IsMoving ? runClip : shootClip;
        float speed = a.fighting || a.IsMoving ? 1f : 0f;
        if (TimeSimulationManager.Instance.IsPaused) speed = 0f;

        for (int i = 0; i < soldiers; i++)
        {
            int row = i / Columns, inRow = Mathf.Min(Columns, soldiers - row * Columns);
            Vector3 offset = facing * new Vector3((i % Columns - (inRow - 1) * 0.5f) * height * 0.5f, 0f, -row * height * 0.6f);
            if (_count == BatchSize) Flush();
            _matrices[_count] = Matrix4x4.TRS(pos + offset, rot, scale);
            _colors[_count] = color;
            // A different start time per soldier keeps them from moving in lockstep.
            _anims[_count] = new Vector4(clip.x, clip.y, speed > 0f ? (a.id * 7 + i * 13) % 31 / 31f : 0f, speed);
            _count++;
        }
    }

    private void Flush()
    {
        if (_count == 0) return;
        _block.SetVectorArray(TeamColorId, _colors);
        _block.SetVectorArray(AnimId, _anims);
        var rp = new RenderParams(soldierMaterial)
        {
            matProps = _block,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            worldBounds = new Bounds(new Vector3(180f, 0f, 0f), new Vector3(800f, 40f, 400f))
        };
        Graphics.RenderMeshInstanced(rp, soldierMesh, 0, _matrices, _count);
        _count = 0;
    }

    /// <summary>
    /// The army under the pointer: the player's own first, then enemies. Armies of countries at peace
    /// are skipped, so that clicking there opens the province instead.
    /// </summary>
    public Army Pick(Vector2 screen)
    {
        float radius = Mathf.Max(14f, Screen.height * 0.035f);
        // A fingertip covers about a quarter of an inch.
        if (InputManager.UsingTouch) radius = Mathf.Max(radius, UnityEngine.Device.Screen.dpi * 0.16f);
        Army best = null;
        float bestScore = float.MaxValue;
        foreach (View v in visible)
        {
            float d = Vector2.Distance(v.screen, screen);
            if (d > radius) continue;
            int me = GameplayManager.Instance.playerIndex;
            if (v.army.nation != me)
            {
                if (!GameplayManager.Instance.IsActiveForeign(v.army.nation)) continue;
                d += radius;
            }
            if (d < bestScore) { bestScore = d; best = v.army; }
        }
        return best;
    }
}
