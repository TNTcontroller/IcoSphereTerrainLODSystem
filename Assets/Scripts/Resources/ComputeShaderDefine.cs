using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Compute Shader Define", menuName = "Awaken/New Compute Shader Define")]
public class ComputeShaderDefine : ScriptableObject
{
    [SerializeField]
    private ComputeShader EarthLikeCS;
    [SerializeField]
    private ComputeShader MoonLikeCS;
    
    [SerializeField]
    private ComputeShader LODComputeShader;

    public ComputeShader GetShapeComputeShader(ShapeType shaderType)
    {
        switch (shaderType)
        {
            case ShapeType.EarthLike:
                return EarthLikeCS;
            case ShapeType.MoonLike:
                return MoonLikeCS;
        }
        return null;
    }

    public ComputeShader GetLODComputeShader()
    {
        return LODComputeShader;
    }
}
