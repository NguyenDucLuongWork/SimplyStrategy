using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ProvinceMapData
{
    public int index;
    public Color32 color;
    public Vector2 center;
    public Vector3 worldCenter;
    public List<int> neighbors;
}