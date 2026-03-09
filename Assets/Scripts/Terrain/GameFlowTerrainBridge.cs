using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 游戏流程中，-terrainBridge- 负责处理游戏流程中与地形相关的逻辑,
/// /// 包括但不限于：
/// /// 1. 初始化所有星球的CelestialBodyLODTerrainSystem组件
/// /// 2. 调用CelestialBodyLODTerrainSystem.UpdatePlanetLOD方法更新每个星球的LOD
/// /// 3. 通知每个星球的CelestialBodyLODTerrainSystem组件进行dispose操作
/// </summary>
public class GameFlowTerrainBridge
{

    public GameFlowTerrainBridge()
    {
        
    }

    /// <summary>
    /// 初始化所有星球的CelestialBodyLODTerrainSystem组件
    /// </summary>
    /// <param name="terrainSystems"></param>
    /// <param name="settings"></param>
    public void InitializeTerrain(List<CelestialBodyLODTerrainSystem> terrainSystems)
    {
        foreach (var system in terrainSystems)
        {
            // system.InitializeTerrain(, settings);
        }
    }
    
}
