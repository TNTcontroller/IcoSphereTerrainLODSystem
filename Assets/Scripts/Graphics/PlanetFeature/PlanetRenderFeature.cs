using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor.XR;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ProfilingScope = UnityEngine.Rendering.ProfilingScope;



[Serializable]
public class VolumeCloudSetting
{
    public Material material;
}



public class PlanetRenderFeature : ScriptableRendererFeature
{
    public OceanSetting oceanSetting;
    public VolumeCloudSetting volumeCloudSetting;
    public AtmosphereSetting atmosphereSetting;
    public float PlanetRadius
    {
        get
        {
            return _planetRadius;
        }
        set
        {
            _planetRadius = value;
            settingUpToDate = false;
        }
    }
    private float _planetRadius=10f;
    public Vector3 PlanetCenter
    {
        set
        {
            settingUpToDate = false;
            _planetCenter = value;            
        }
        get
        {
            return _planetCenter;
        }
    }
    private Vector3 _planetCenter;

    public float OceanRadius
    {
        set
        {
            settingUpToDate = false;
            _oceanRadius  = value;
        }
        get => _oceanRadius;
    }
    private float _oceanRadius;
    
    public Vector3 DirToSun
    {
        get => _dirToSun;
        set
        {
            lightUpToData = false;
            _dirToSun = value;
        }
    }
    private Vector3 _dirToSun;

    
    
    private PlanetVolume _volumeComponent;
    
    private AtmospherePass m_AtmospherePass;
    private OceanPass m_oceanPass;

    private bool settingUpToDate = false;
    private bool lightUpToData = false;

    public override void Create()
    {
        
    }

    // 这里将 Pass 加入渲染队列
    private bool atmosphereLastActiveState = false;
    private bool oceanLastActiveState = false;
    private bool volumeCloudLastActiveState = false;
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        // Debug.Log("当前相机为"+renderingData.cameraData.cameraType);
        // 只对游戏相机生效，排除场景视图相机等
        if (renderingData.cameraData.cameraType != CameraType.Game)
            return;
        
        // 找到 Volume 组件
        var stack = VolumeManager.instance.stack;
        _volumeComponent = stack.GetComponent<PlanetVolume>();

        if (_volumeComponent == null || !_volumeComponent.IsActive())
        {
            return;
        }
        //按顺序，海洋、体积云、大气
        if (_volumeComponent.IsOcean())
        {
            if (!oceanLastActiveState)
            {
                settingUpToDate = false;
                oceanLastActiveState = true;
            }
            if (m_oceanPass == null)
                m_oceanPass = new OceanPass(oceanSetting.material);
            if (!settingUpToDate)
            {
                m_oceanPass.SetUp(oceanSetting, 0, false, _planetRadius, _planetCenter, _oceanRadius);
            }

            if (!lightUpToData)
            {
                m_oceanPass.RefreshLight(_dirToSun);
            }
            renderer.EnqueuePass(m_oceanPass);
        }else{oceanLastActiveState = false;}
        if (_volumeComponent.IsVolumeCloud())
        {
            
        }else {volumeCloudLastActiveState = false;}
        if (_volumeComponent.IsAtmosphere())
        {
            if (!atmosphereLastActiveState)
            {
                settingUpToDate = false;
                atmosphereLastActiveState = true;
            }
            if (m_AtmospherePass == null)
                m_AtmospherePass = new AtmospherePass(atmosphereSetting.material);
            if (!settingUpToDate)
            {
                m_AtmospherePass.SetUp(atmosphereSetting, _planetRadius, _planetCenter, _oceanRadius);
            }

            if (!lightUpToData)
            {
                m_AtmospherePass.RefreshLight(_dirToSun);
            }
            renderer.EnqueuePass(m_AtmospherePass);
        }else{ atmosphereLastActiveState = false; }

        settingUpToDate = true;
        lightUpToData = true;
    }

    private void OnValidate()
    {
        Debug.Log("OnValidate");
        settingUpToDate = false;
    }

    // /// <summary>
    // /// 供运行时调用，这个PlanetRenderFeature不会同时渲染多个星球，在初始化或者切换星球的时候要调用
    // /// </summary>
    // /// <param name="bodyRadius"></param>
    // public void SetUp(float bodyRadius)
    // {
    //     _planetRadius = bodyRadius;
    //     settingUpToDate = false;
    // } 
}


