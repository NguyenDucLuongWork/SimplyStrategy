using System;
using UnityEngine;
using UnityEngine.Rendering;

// Add to a Global Volume: Add Override > Custom > Text Projection
[Serializable, VolumeComponentMenu("Custom/Text Projection")]
public class TextProjectionVolume : VolumeComponent
{
    public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);
    public ColorParameter tint = new ColorParameter(Color.white, true, false, false);
    [Tooltip("Multiplies tint. Values above 1 feed Bloom.")]
    public MinFloatParameter hdrIntensity = new MinFloatParameter(1f, 0f);
    [Tooltip("How far (in the text's local +Z) the projection reaches.")]
    public MinFloatParameter maxDistance = new MinFloatParameter(20f, 0.1f);
    [Tooltip("Moves the start of the volume along -Z so surfaces slightly above the text still receive it.")]
    public FloatParameter startOffset = new FloatParameter(0f);
    public ClampedFloatParameter edgeSoftness = new ClampedFloatParameter(1f, 0.1f, 4f);
    [Tooltip("Hides stretched text on steep surfaces (0 = off).")]
    public ClampedFloatParameter minFacing = new ClampedFloatParameter(0.2f, 0f, 1f);
    [Tooltip("Fades the text out toward the end of maxDistance.")]
    public ClampedFloatParameter depthFade = new ClampedFloatParameter(0.2f, 0f, 1f);

    public bool IsActive() => active && intensity.value > 0f;
}
