using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class PlanetInitializer : MonoBehaviour
{
    public float radius = 10f;
    public float heightScale = 5f;
    public float normalScale = 10f;
    public int lod0_map_exp = 3;
    public int maxLOD = 5;
    public int LOD0MeshSize_delta_exp = 0;
    public int LodLayerThreshold = 1;
    public ShapeType shapeType = ShapeType.EarthLike;
    public int seed = 0;

    public EarthShapeSavePayload earthShapeSavePayload;
    public MoonShapeSavePayload moonShapeSavePayload;
    
    //-----------按钮------------------
    public bool regenerateHeightMap=false;
    //-----------------------
    
    // Start is called before the first frame update
    PlanetController planetController;
    private CelestialBodyTerrainDataRuntime _terrainDataRuntime;
    void Start()
    {
        planetController = GameObject.Find("PlanetController").GetComponent<PlanetController>();
        if (planetController == null)
        {
            return;
        }

        _terrainDataRuntime = this.AddComponent<CelestialBodyTerrainDataRuntime>();
        _terrainDataRuntime.InitTerrainData(radius,
            heightScale, normalScale,
            lod0_map_exp, maxLOD, LOD0MeshSize_delta_exp, LodLayerThreshold,
            shapeType, seed);
        if (shapeType == ShapeType.EarthLike)
        {
            var earthShape = _terrainDataRuntime._shapeRuntime as EarthShapeRuntime;
            if (earthShape == null) return;
            earthShape.payload = this.earthShapeSavePayload;            
        }else if (shapeType == ShapeType.MoonLike)
        {
            var moonShape = _terrainDataRuntime._shapeRuntime as MoonShapeRuntime;
            if (moonShape == null) return;
            moonShape.payload = this.moonShapeSavePayload;
        }
        
        _terrainDataRuntime.CalculateHeights();
        var terrainSaveData = _terrainDataRuntime.GetTerrainSaveData();
        planetController.Init(terrainSaveData);
    }

    // Update is called once per frame
    void Update()
    {
        if (regenerateHeightMap)
        {
            regenerateHeightMap = false;
            //更新生成参数
            if (shapeType == ShapeType.MoonLike)
            {
                var moonShape = planetController.TerrainDataRuntime._shapeRuntime as MoonShapeRuntime;
                if (moonShape == null) return;
                moonShape.seed = seed;
                moonShape.payload = this.moonShapeSavePayload;
            }else if (shapeType == ShapeType.EarthLike)
            {
                var earthShape = planetController.TerrainDataRuntime._shapeRuntime as EarthShapeRuntime;
                if (earthShape == null) return;
                earthShape.seed = seed;
                earthShape.payload = this.earthShapeSavePayload;
            }
            planetController.RegenerateHeightMap();
        }
    }
}
