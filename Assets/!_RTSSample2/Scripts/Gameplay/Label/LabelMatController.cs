using UnityEngine;

public class LabelMatController : MonoBehaviour
{
    [SerializeField]
    private Material sourceMat;
    private Material _labelMat;
    public Material labelMat => _labelMat ??= new Material(sourceMat);

    public AnimationCurve curve;

    private string outlineProperty = "_OutlineWidth";


    private void FixedUpdate()
    {
        UpdateMat();
    }

    private void UpdateMat()
    {
        float normalizedCameraHeight = CameraController.Instance.NormalizedHeightInHeightRange();
        float outlineThickness = curve.Evaluate(normalizedCameraHeight);
        labelMat.SetFloat(outlineProperty, outlineThickness);
    }

}