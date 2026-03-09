using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class GlobalResources
{
    private static ComputeShaderDefine computeShaderDef;
    public static ComputeShader GetShapeComputeShader(ShapeType shapeType)
    {
        if(computeShaderDef == null)
            computeShaderDef = Resources.Load<ComputeShaderDefine>("Compute Shader Define");
        return computeShaderDef.GetShapeComputeShader(shapeType);
    }

    public static ComputeShader GetLODComputeShader()
    {
        if(computeShaderDef == null)
            computeShaderDef = Resources.Load<ComputeShaderDefine>("Compute Shader Define");
        return computeShaderDef.GetLODComputeShader();
    }

    public static Material GetGpuInstancingPatchMaterial()
    {
        Material mat = Resources.Load<Material>("Material/GpuInstancingPatchMaterial");
        return mat;
    }
    public static Material GetLod0PatchMaterial()
    {
        Material mat = Resources.Load<Material>("Material/LOD0PatchMaterial");
        return mat;
    }
}
