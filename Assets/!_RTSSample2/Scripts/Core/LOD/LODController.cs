using System;
using LgTyLib.Lib;
using LgTyLib.Core;
using UnityEngine;

public class LODController : BaseSingleton<LODController>
{

    [SerializeField]

    private float[] maximumCameraHeightForLOD;

    [field: SerializeField]

    public int currentLOD { get; private set; }



    public Action<int> OnLODChanged;

    [SerializeField]

    private SerializableMultiDictionary<int, GameObject> lodElements;

    private void Update()

    {

        UpdateLOD();

    }



    public void UpdateLOD()

    {

        float cameraHeight = CameraController.Instance.transform.position.y;



        int activeLOD = -1;



        for (int i = 0; i < maximumCameraHeightForLOD.Length; i++)

        {

            var lodLevel = maximumCameraHeightForLOD[i];

            bool shouldBeActive = (i == maximumCameraHeightForLOD.Length - 1) ||

                                  (cameraHeight <= maximumCameraHeightForLOD[i]);

            if (shouldBeActive)

            {

                activeLOD = i;

                break;

            }

        }
        
        currentLOD = activeLOD;

        OnLODChanged?.Invoke(currentLOD);
    }
}

