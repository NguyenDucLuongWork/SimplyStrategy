using UnityEngine;

[CreateAssetMenu(fileName = "TimeDataViewSO", menuName = "Scriptable Objects/Data View/TimeDataViewSO")]
public class TimeDataViewSO : ScriptableObject
{
    public GameDateTime gameDateTime;
    public string timeInString = new GameDateTime().ToString();
    public int timeSpeed = 1;

    public void SetData(GameDateTime gameDateTime)
    {
        timeInString = gameDateTime.ToString();
    }

    public void SetTimeSpeed(int timeSpeed) { 
        this.timeSpeed = timeSpeed;
    }
}