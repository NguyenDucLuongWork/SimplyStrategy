using UnityEngine;

public class Building : MonoBehaviour
{
    [SerializeField]
    private int id;
    public int Id => id;

    public void SetId(int id)
    {
        this.id = id;
    }
}
