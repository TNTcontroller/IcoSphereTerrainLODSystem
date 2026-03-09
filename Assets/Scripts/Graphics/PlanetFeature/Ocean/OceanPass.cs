using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class OceanPass : ScriptableRenderPass
{
    private Material _material;
    private OceanSetting _oceanSetting;
    
    // 渲染目标标识符
    private RTHandle m_Source;
    
    //辅助RT
    private const string k_TempRTName = "_TempOceanRT";
    private RTHandle m_TemporaryRT;
    
    //Profiling上显示
    ProfilingSampler m_ProfilingSampler = new ProfilingSampler("EarthLikeOcean");

    public OceanPass(Material material)
    {
        // 设定此 Pass 在哪个阶段执行 (例如：在不透明物体渲染之后)
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        _material = material;

        ConfigureInput(ScriptableRenderPassInput.Color);
    }
    
    public void SetUp(OceanSetting oceanSetting, int seed, bool randomize, float planetRadius, Vector3 planetCenter, float oceanRadius)
    {//当大气设置更新时调用
        _oceanSetting = oceanSetting;
        _oceanSetting.SetProperties(oceanSetting.material, seed, randomize, planetRadius, planetCenter, oceanRadius);
    }
    
    public void RefreshLight(Vector3 dirToSun)
    {
        _oceanSetting.material.SetVector("dirToSun", dirToSun);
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
}

[Serializable]
public class OceanSetting
{
    public Material material;
    
    public float depthMultiplier = 10;
    public float alphaMultiplier = 70;
    public Color colA;
    public Color colB;
    public Color specularCol = Color.white;
    [Header ("Waves")]
    public Texture2D waveNormalA;
    public Texture2D waveNormalB;
    [Range (0, 1)]
    public float waveStrength = 0.15f;
    public float waveScale = 15;
    public float waveSpeed = 0.5f;
    
    //[Header("")]
    [Range (0, 1)]
    public float smoothness = 0.92f;
    public Vector4 testParams;
    
    public void SetProperties(Material material, int seed, bool randomize, float planetRadius, Vector3 planetCenter, float oceanRadius)
    {
        material.SetFloat("planetScale", planetRadius);
        material.SetVector("oceanCentre", planetCenter);
        material.SetFloat("oceanRadius", oceanRadius);
        
        material.SetFloat ("depthMultiplier", depthMultiplier);
        material.SetFloat ("alphaMultiplier", alphaMultiplier);

        material.SetTexture ("_waveNormalA", waveNormalA);
        material.SetTexture ("_waveNormalB", waveNormalB);
        material.SetFloat ("waveStrength", waveStrength);
        material.SetFloat ("waveNormalScale", waveScale);
        material.SetFloat ("waveSpeed", waveSpeed);
        material.SetFloat ("smoothness", smoothness);
        material.SetVector ("params", testParams);

        if (randomize) {
            var random = new PRNG (seed);
            var randomColA = Color.HSVToRGB (random.Value (), random.Range (0.6f, 0.8f), random.Range (0.65f, 1));
            var randomColB = ColourHelper.TweakHSV (randomColA,
                random.SignedValue() * 0.2f,
                random.SignedValue() * 0.2f,
                random.Range (-0.5f, -0.4f)
            );

            material.SetColor ("colA", randomColA);
            material.SetColor ("colB", randomColB);
            material.SetColor ("specularCol", Color.white);
        } else {
            material.SetColor ("colA", colA);
            material.SetColor ("colB", colB);
            material.SetColor ("specularCol", specularCol);
        }
    }
}
