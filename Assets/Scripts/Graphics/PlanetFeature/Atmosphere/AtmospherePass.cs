using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class AtmospherePass : ScriptableRenderPass
{
    private Material _material;
    private AtmosphereSetting _atmosphereSetting;

    // 渲染目标标识符
    private RTHandle m_Source;
    
    //辅助RT
    private const string k_TempRTName = "_TempAtmosphereRT";
    private RTHandle m_TemporaryRT;
    
    //Profiling上显示
    ProfilingSampler m_ProfilingSampler = new ProfilingSampler("EarthLikeAtmosphere");
    
    public AtmospherePass(Material material)
    {
        // 设定此 Pass 在哪个阶段执行 (例如：在不透明物体渲染之后)
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        _material = material;

        ConfigureInput(ScriptableRenderPassInput.Color);
    }

    public void SetUp(AtmosphereSetting atmosphereSetting, float bodyRadius, Vector3 planetCenter, float oceanRadius)
    {//当大气设置更新时调用
        _atmosphereSetting = atmosphereSetting;
        _atmosphereSetting.SetProperties(_material, planetCenter, bodyRadius, oceanRadius);
    }

    public void RefreshLight(Vector3 dirToSun)
    {
        _atmosphereSetting.material.SetVector("dirToSun", dirToSun);
    }

    // 2. 配置目标
    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        m_Source = renderingData.cameraData.renderer.cameraColorTargetHandle;
    }
    
    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        CommandBuffer cmd = CommandBufferPool.Get("AtmosphereScattering");
        
        using (new ProfilingScope(cmd, m_ProfilingSampler))
        {
            RenderTextureDescriptor desc = renderingData.cameraData.cameraTargetDescriptor;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            RenderingUtils.ReAllocateIfNeeded(
                ref m_TemporaryRT,
                desc,
                FilterMode.Bilinear, 
                TextureWrapMode.Clamp, 
                name: k_TempRTName);
            
            Blitter.BlitCameraTexture(cmd, m_Source, m_TemporaryRT, _material, 0);
            Blitter.BlitCameraTexture(cmd, m_TemporaryRT,  m_Source);
            // Blitter.Blit
        }
        
        
        
        
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }
    
    // 4. 清理
    public override void OnCameraCleanup(CommandBuffer cmd)
    {
        // m_TemporaryRT?.Release();
    }
}


[Serializable]
public class AtmosphereSetting
{
    public Material material;
    public ComputeShader opticalDepthCompute; //用于预计算数据的cs
    public int textureSize = 256;
    
    private RenderTexture opticalDepthTexture;
    [Range (0, 1)]
    public float atmosphereScale = 0.5f;
    
    public int inScatteringPoints = 10;
    public int opticalDepthPoints = 10;
    public float densityFalloff = 0.25f;
    
    public Vector3 wavelengths = new Vector3 (700, 530, 460);
    
    public Vector4 testParams = new Vector4 (7, 1.26f, 0.1f, 3);
    public float scatteringStrength = 20;
    public float intensity = 1;
    
    public float ditherStrength = 0.8f; //抖动
    public float ditherScale = 4;
    public Texture2D blueNoise;
    
    public void SetProperties(Material material, Vector3 planetCenter, float bodyRadius, float oceanRadius)
    {
        Debug.Log("更新大气material");
        //对material的属性进行更新，
        //也包括要重新进行atmosphere的computeshader预计算
        
        material.SetVector("planetCentre", planetCenter);
        //material.SetFloat ("atmosphereRadius", (1 + 0.5f) * generator.BodyScale);
        material.SetFloat("oceanRadius", oceanRadius);

        float atmosphereRadius = (1 + atmosphereScale) * bodyRadius;

        material.SetVector ("params", testParams);
        material.SetInt ("numInScatteringPoints", inScatteringPoints);
        material.SetInt ("numOpticalDepthPoints", opticalDepthPoints);
        material.SetFloat ("atmosphereRadius", atmosphereRadius);
        material.SetFloat ("planetRadius", bodyRadius);
        material.SetFloat ("densityFalloff", densityFalloff);

        // Strength of (rayleigh) scattering is inversely proportional to wavelength^4
        float scatterX = Mathf.Pow (400 / wavelengths.x, 4);
        float scatterY = Mathf.Pow (400 / wavelengths.y, 4);
        float scatterZ = Mathf.Pow (400 / wavelengths.z, 4);
        material.SetVector ("scatteringCoefficients", new Vector3 (scatterX, scatterY, scatterZ) * scatteringStrength);
        material.SetFloat ("intensity", intensity);
        material.SetFloat ("ditherStrength", ditherStrength);
        material.SetFloat ("ditherScale", ditherScale);
        material.SetTexture ("_BlueNoise", blueNoise);

        //预计算
        PrecomputeOutScattering ();
        material.SetTexture ("_BakedOpticalDepth", opticalDepthTexture);

        
        //设置光源
        // material.SetVector ("dirToSun", Vector3.up);

    }
    void PrecomputeOutScattering ()
    {
        ComputeShaderUtil.CreateRenderTexture (ref opticalDepthTexture, textureSize, FilterMode.Bilinear);
        opticalDepthCompute.SetTexture (0, "Result", opticalDepthTexture);
        opticalDepthCompute.SetInt ("textureSize", textureSize);
        opticalDepthCompute.SetInt ("numOutScatteringSteps", opticalDepthPoints);
        opticalDepthCompute.SetFloat ("atmosphereRadius", (1 + atmosphereScale));
        opticalDepthCompute.SetFloat ("densityFalloff", densityFalloff);
        opticalDepthCompute.SetVector ("params", testParams);
        ComputeShaderUtil.Run (opticalDepthCompute, textureSize, textureSize);
        

    }
}