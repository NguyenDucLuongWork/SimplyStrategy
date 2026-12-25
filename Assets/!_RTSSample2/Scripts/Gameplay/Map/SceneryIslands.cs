using System.Collections.Generic;
using LgTyLib.Core;
using UnityEngine;

/// <summary>
/// The islands that are on the map as scenery only. They belong to nobody and are not provinces;
/// clicking one just shows a notice.
/// </summary>
public class SceneryIslands : BaseSingleton<SceneryIslands>
{
    public string notice = "Content in development.";

    private readonly List<Vector3> _points = new();

    protected override void Awake()
    {
        base.Awake();
        foreach (MeshFilter island in GetComponentsInChildren<MeshFilter>())
            foreach (Vector3 v in island.sharedMesh.vertices)
                _points.Add(island.transform.TransformPoint(v));
    }

    /// <summary>True when the spot is on an island, or so close that the island must have been meant.</summary>
    public bool IsAt(Vector3 spot, float margin)
    {
        foreach (Vector3 p in _points)
        {
            float dx = p.x - spot.x, dz = p.z - spot.z;
            if (dx * dx + dz * dz <= margin * margin) return true;
        }
        return false;
    }
}
