using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public sealed class CelestialBodyTerrainSaveData
{
    // public int resolutionExp;
    public float Radius;
    public float HeightScale;
    public float NormalScale;
    public int LOD0_map_exp;
    public int maxLOD;
    public int LOD0MeshSize_delta_exp;
    public int LodLayerThreshold;

    // 顶点数据（高度 / 法线 / 未来扩展）
    public float[] heights;

    // // 单位球顶点是否保存（可选，见下文）
    // public bool storeUnitSphere;
    // public Vector3[] unitSphereVertices;

    // 形状生成参数（关键）
    public ShapeSaveData shape;
}

