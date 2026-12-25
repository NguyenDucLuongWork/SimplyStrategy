using UnityEngine;

[CreateAssetMenu(fileName = "TestingSO", menuName = "Scriptable Objects/TestingSO")]
public class TestingSO : ScriptableObject
{
    public string text;

    public void SetText(string text)
    {
        this.text = text; 
    }
}
