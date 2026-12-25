using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Assets.__RTSSample2.Scripts.Gameplay.Map
{
    public class MapProvinceVisual : MonoBehaviour
    {
        [SerializeField]
        private ProvinceMapDataDataHolderSO provinceMapDataDataHolder;

        private ProvinceMapData[] provinceMapDatas;

        public GameObject provinceCenterPrefab;
        public GameObject[] provinces;

        [ContextMenu("Generate Province Visual")]
        public void GenerateProvinceVisual()
        {
            provinceMapDatas = provinceMapDataDataHolder.provinceMapDataWrapper.provinceMapDataList.ToArray();
            provinces = new GameObject[provinceMapDatas.Length];
            for (int i = 0; i < provinceMapDatas.Length; i++) {
                provinces[i] = Instantiate(provinceCenterPrefab, provinceMapDatas[i].worldCenter, Quaternion.identity, this.transform);
            }
        }
    }
}
