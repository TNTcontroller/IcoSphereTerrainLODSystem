using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class PlanetEffectsManager : MonoBehaviour
{
    // [Header("Settings")]
    // public Transform target; // 飞船
    // public float planetRadius = 6000f;
    // public float fullActivationAltitude = 200f; // 低于此高度效果全开
    // public float blendStartAltitude = 2000f; // 高于此高度开始淡出
    //
    // // 内部引用
    // private Volume _localVolume;
    // private AtmosphereVolume _atmosphere;
    // private CloudVolume _clouds;
    // private OceanVolume _ocean;
    //
    // void Awake()
    // {
    //     // 自动查找挂载在星球上的 Local Volume
    //     _localVolume = GetComponentInChildren<Volume>();
    //     _localVolume.profile.TryGet(out _atmosphere);
    //     _localVolume.profile.TryGet(out _clouds);
    //     _localVolume.profile.TryGet(out _ocean);
    // }
    //
    // void Update()
    // {
    //     if (target == null) return;
    //     
    //     // 1. 计算核心权重 (0 到 1)
    //     float currentAltitude = Vector3.Distance(target.position, transform.position) - planetRadius;
    //     float weight = CalculateWeight(currentAltitude);
    //     
    //     // 2. 应用权重 (URP Volume 的 weight 可以做平滑过渡)
    //     _localVolume.weight = weight;
    //     
    //     // 3. 如果完全关闭，可以考虑禁用 Renderer Feature 来节省性能
    //     SetFeaturesActive(weight > 0.01f);
    // }
    //
    // // 计算平滑过渡权重
    // private float CalculateWeight(float altitude)
    // {
    //     if (altitude < fullActivationAltitude) return 1.0f;
    //     if (altitude > blendStartAltitude) return 0.0f;
    //     // 平滑插值
    //     return 1.0f - Mathf.InverseLerp(fullActivationAltitude, blendStartAltitude, altitude);
    // }
    //
    // // --- 对外公开 API ---
    //
    // /// <summary>设置跟踪目标（飞船）</summary>
    // public void SetTarget(Transform newTarget) => target = newTarget;
    //
    // /// <summary>强制开关大气效果</summary>
    // public void SetAtmosphereEnabled(bool enabled)
    // {
    //     if (_atmosphere != null) _atmosphere.isActive.value = enabled;
    // }
    //
    // /// <summary>调整大气密度</summary>
    // public void SetAtmosphereDensity(float density)
    // {
    //     if (_atmosphere != null) _atmosphere.densityFalloff.value = density;
    // }
    //
    // /// <summary>设置体积云覆盖率</summary>
    // public void SetCloudCoverage(float coverage)
    // {
    //     if (_clouds != null) _clouds.coverage.value = coverage;
    // }
    //
    // // ... 同理可添加 SetOceanEnabled, SetCloudWindSpeed 等 ...
    //
    // // 内部：控制 Renderer Feature 开关
    // private void SetFeaturesActive(bool active)
    // {
    //     // 这里可以通过查找 UniversalRenderer 来动态开启/关闭 Feature
    //     // 这是一个高级优化，简单做法是直接让 Volume weight 为 0，Pass 里判断后跳过
    // }
}
