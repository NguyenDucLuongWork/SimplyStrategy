
using System.Collections.Generic;
using UnityEngine;

public class LODElement : MonoBehaviour
{
    [SerializeField] private List<int> lodsToBeAtive;

    private void Start()

    {
        LODController.Instance.OnLODChanged += UpdateVisual;

    }



    private void OnDestroy()

    {
        if(LODController.TryGetInstance(out var lodc))
        {
            lodc.OnLODChanged -= UpdateVisual;
        }

    }



    public void UpdateVisual(int lod)

    {

        if (lodsToBeAtive.Contains(lod))
        {

            if (!this.gameObject.activeInHierarchy)

            {

                this.gameObject.SetActive(true);

            }

        }

        else

        {

            if (this.gameObject.activeInHierarchy)
            {

                this.gameObject.SetActive(false);

            }

        }

    }

}
