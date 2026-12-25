using System;
using System.Runtime.InteropServices;
using Unity.Mathematics;

[Serializable]
public struct LabelData
{
    public float3 worldCenter;
    public float3 worldDirection; // normalized, XZ plane
    public float worldLength;
    public float worldHeight;
}