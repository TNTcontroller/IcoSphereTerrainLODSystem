using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 用来统一控制一个星球的所有的表现层面的东西，不关心本地数据的读取
/// 游戏实例控制器来负责实例化带有这个脚本的prefab，每个星球对应一个prefab
/// 通过Init函数来传入初始数据，本地存档数据之类的通过该函数传入
/// </summary>
public class PlanetController : MonoBehaviour
{
    // private float radius = 3f;
    // private ShapeType shapeType;
    public GameObject lod0Prefab;
    
    private CelestialBodyLODTerrainSystem _terrainLODSystem;
    public CelestialBodyTerrainDataRuntime TerrainDataRuntime => _terrainDataRuntime;
    private CelestialBodyTerrainDataRuntime _terrainDataRuntime;
    
    // Start is called before the first frame update
    // void Start()
    // {
    //     _terrainLODSystem = this.GetOrAddComponent<CelestialBodyLODTerrainSystem>();
    //     _terrainDataRuntime = this.GetOrAddComponent<CelestialBodyTerrainDataRuntime>();
    // }

    

    private PlanetRenderFeature _renderFeature;
    private GameObject _lightGO;
    public void Init(CelestialBodyTerrainSaveData saveData)
    {
        _renderFeature = UniversalRenderPipelineUtils.GetRendererFeature<PlanetRenderFeature>();
        _renderFeature.PlanetRadius = saveData.Radius;
        _renderFeature.PlanetCenter = this.transform.position;
        _renderFeature.OceanRadius = saveData.Radius * 0.99f;
        _lightGO = GameObject.Find("Directional Light");
        
        _terrainLODSystem = this.GetOrAddComponent<CelestialBodyLODTerrainSystem>();
        _terrainDataRuntime = this.GetOrAddComponent<CelestialBodyTerrainDataRuntime>();
        
        _terrainDataRuntime.InitTerrainData(saveData);
        _terrainLODSystem.InitializeTerrain(_terrainDataRuntime, lod0Prefab);
        
        
        
        
        //-------调试用---------
        //---------调试结束---------
    }

    // Update is called once per frame
    //-------------------调试用--------------
    public bool refreshBoundSphereBool;
    public bool showCurrLodAllBoundSphereBool;
    public bool showCurrLodAllBoundSphereByCpuBool;
    public bool showBoundSphereBasedOnDiversedResultBool;
    public int[] targetTreeIds = new int[1]{0};
    public int targetLod=0;
    public int targetPatchX=0;
    public int targetPatchY=0;
    //----------------调试结束----------
    void Update()
    {
        _terrainLODSystem.UpdatePlanetLOD(Camera.main);
        _terrainLODSystem.RenderByGPUInstancing(Camera.main);
        _terrainLODSystem.RenderByGPUInstancing(SceneView.lastActiveSceneView.camera);
        _terrainLODSystem.UpdateLOD0();
        // _terrainLODSystem.UpdatePlanetLOD(SceneView.lastActiveSceneView.camera);

        _renderFeature.DirToSun = -_lightGO.transform.forward;
        
        
        //---------------调试用----------------------
        if (refreshBoundSphereBool)
        {
            refreshBoundSphereBool = false;
            _terrainLODSystem.ShowBoundSphere(targetTreeIds,targetLod,targetPatchX,targetPatchY);
        }
        if (showCurrLodAllBoundSphereBool)
        {
            showCurrLodAllBoundSphereBool = false;
            _terrainLODSystem.ShowAllBoundSphereInLod(targetTreeIds,targetLod);
        }
        if (showCurrLodAllBoundSphereByCpuBool)
        {
            showCurrLodAllBoundSphereByCpuBool = false;
            _terrainLODSystem.ShowAllBoundSphereByCpuInLod(targetTreeIds,targetLod);
        }

        if (showBoundSphereBasedOnDiversedResultBool)
        {
            showBoundSphereBasedOnDiversedResultBool = false;
            _terrainLODSystem.ShowBoundSphereBasedOnDividedResult();
        }
        
        //----------------调试结束----------------------
    }


    public async UniTask RegenerateHeightMap()
    {
        _terrainDataRuntime.CalculateHeights();
        await _terrainLODSystem.RefreshTerrain();
    }
}
