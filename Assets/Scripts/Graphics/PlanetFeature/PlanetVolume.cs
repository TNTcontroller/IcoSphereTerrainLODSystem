using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[VolumeComponentMenu("Custom/AtmosphereVolume")]
public class PlanetVolume : VolumeComponent, IPostProcessComponent
{
    // 定义开关
    public BoolParameter isActive = new BoolParameter(false);
    
    public BoolParameter isAtmosphereEnabled = new BoolParameter(false);
    public BoolParameter isVolumeCloudEnabled = new BoolParameter(false);
    public BoolParameter isOceanEnabled = new BoolParameter(false);
    
    // 定义你的 Shader 参数 (示例，请对应你的 Shader 属性)
    // public FloatParameter intensity = new FloatParameter(1.0f);
    // public Vector4Parameter scatteringCoefficients = new Vector4Parameter(new Vector4(5.8f, 13.5f, 33.1f, 0.0f));
    // public FloatParameter densityFalloff = new FloatParameter(5.0f);
    
    public bool IsActive()
    {
        return isActive.value;
    }

    public bool IsOcean()
    {
        return isOceanEnabled.value;
    }
    public bool IsVolumeCloud()
    {
        return isVolumeCloudEnabled.value;
    }
    public bool IsAtmosphere()
    {
        return isAtmosphereEnabled.value;
    }
    
    //是否需要分块渲染
    public bool IsTileCompatible()
    {
        return false;
    }
}
