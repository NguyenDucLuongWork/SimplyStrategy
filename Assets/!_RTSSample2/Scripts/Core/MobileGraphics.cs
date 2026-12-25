using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Keeps the game smooth on phones: turns off the glow effect, and draws the 3D map (never the interface)
/// a little less sharp while the phone cannot reach the chosen frame rate. Does nothing on computers.
/// </summary>
public class MobileGraphics : MonoBehaviour
{
    private const float MinScale = 0.5f, Step = 0.1f, Window = 1f;

    private UniversalRenderPipelineAsset _pipeline;
    private float _fullScale, _time, _wait = 4f, _raiseDelay = 15f, _fpsBeforeDrop;
    private int _frames, _slow, _smooth;

    /// <summary>How sharp the map is drawn, as a part of the screen resolution.</summary>
    public float Scale => _pipeline.renderScale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (Application.isMobilePlatform) StartNow();
    }

    public static MobileGraphics StartNow()
    {
        var go = new GameObject(nameof(MobileGraphics));
        DontDestroyOnLoad(go);
        return go.AddComponent<MobileGraphics>();
    }

    private void Awake()
    {
        _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (_pipeline == null) { enabled = false; return; }
        _fullScale = _pipeline.renderScale;

        // Glow needs more than ten extra passes over the picture.
        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile.Add<Bloom>().intensity.Override(0f);
    }

    private void OnDestroy()
    {
        if (_pipeline != null) _pipeline.renderScale = _fullScale;
    }

    private void OnApplicationPause(bool paused) => Restart(3f);

    private void Restart(float wait) { _time = 0f; _frames = 0; _slow = _smooth = 0; _wait = wait; }

    private void Update()
    {
        // Loading and the frames right after a change say nothing about the normal speed.
        if (_wait > 0f) { _wait -= Time.unscaledDeltaTime; return; }
        _time += Time.unscaledDeltaTime;
        _frames++;
        if (_time < Window) return;
        float fps = _frames / _time;
        _time = 0f;
        _frames = 0;
        Judge(fps, Mathf.Max(30, Application.targetFrameRate));
    }

    private void Judge(float fps, float target)
    {
        if (_fpsBeforeDrop > 0f)
        {
            // Less sharp but not faster: the processor is the limit, so give the sharpness back.
            bool helped = fps > _fpsBeforeDrop * 1.04f;
            _fpsBeforeDrop = 0f;
            if (!helped) { SetScale(Scale + Step); Restart(60f); return; }
        }

        _slow = fps < target * 0.88f ? _slow + 1 : 0;
        _smooth = fps > target * 0.97f ? _smooth + 1 : 0;
        if (_slow >= 2 && Scale > MinScale + 0.01f)
        {
            SetScale(Scale - Step);
            _raiseDelay = Mathf.Min(_raiseDelay * 1.5f, 120f); // try the sharper picture again less and less often
            Restart(0.5f);
            _fpsBeforeDrop = fps;
        }
        else if (_smooth * Window >= _raiseDelay && Scale < _fullScale - 0.01f)
        {
            SetScale(Scale + Step);
            Restart(0.5f);
        }
    }

    private void SetScale(float scale) => _pipeline.renderScale = Mathf.Clamp(scale, MinScale, _fullScale);
}
