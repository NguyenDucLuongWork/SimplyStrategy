using UnityEngine;

[CreateAssetMenu(fileName = "New Gradient", menuName = "LgTyLib/Shader/Gradient")]
public class GradientData : ScriptableObject
{
    public Gradient gradient = new Gradient()
    {
        colorKeys = new GradientColorKey[]
        {
            new GradientColorKey(Color.black, 0f),
            new GradientColorKey(Color.white, 1f)
        },
        alphaKeys = new GradientAlphaKey[]
        {
            new GradientAlphaKey(1f, 0f),
            new GradientAlphaKey(1f, 1f)
        }
    };

    [HideInInspector]
    public string lastSavedPath = "";

    public Color Evaluate(float t)
    {
        return gradient.Evaluate(t);
    }
}