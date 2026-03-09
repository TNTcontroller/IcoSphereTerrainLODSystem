using System;
using UnityEngine;

/// <summary>
/// 这个类保存星球的地形数据，也可以包括一些渲染数据
/// 这个类也记录星球顶点的排列信息
/// </summary>
[System.Serializable]
public sealed class CelestialBodyTerrainDataRuntime : MonoBehaviour
{
    public float Radius{ get=>_radius;}
    private float _radius;
    public float HeightScale { get => _heightScale; }
    private float _heightScale;
    public float NormalScale { get => _normalScale; }
    private float _normalScale;
    public int N// 一个三角形的一条边被分割成几份
    {
        get => 1 << Resolution_exp;
    } 
    public int Resolution_exp
    {
        get => _lod0_map_exp + _maxLOD;
    }
    public int LOD0_map_exp{ get => _lod0_map_exp;}
    private int _lod0_map_exp;
    public int MaxLOD{ get => _maxLOD;}
    private int _maxLOD;
    public int LOD0MeshSize_delta_exp { get => _LOD0MeshSize_delta_exp;}
    private int _LOD0MeshSize_delta_exp;
    /// <summary>
    /// 尽量保证MaxLOD-LodLayerThreshold=LOD0MeshSize_delta_exp，不然的话hi-z culling的效果会很差
    /// </summary>
    public int LodLayerThreshold{ get => _LodLayerThreshold;}
    private int _LodLayerThreshold;
    public Vector3[] UnitSphereVertices{
        get{
            Vector3[] copy = new Vector3[_unitSphereVertices.Length];
            Array.Copy(_unitSphereVertices, copy, _unitSphereVertices.Length);
            return copy;
        } 
    }
    private Vector3[] _unitSphereVertices; //单位球采样点,以这个变量的数据为基准
    public float[] Heights{
        get{
            float[] copy = new float[_heights.Length];
            Array.Copy(_heights, copy, _heights.Length);
            return copy;
        } 
    }
    private float[] _heights; //物体的真实高度值

    public float MinHeightNormalized => _minHeightNormalized;
    private float _minHeightNormalized;
    public float MaxHeightNormalized => _maxHeightNormalized;
    private float _maxHeightNormalized;
    
    private ComputeBuffer _UnitSphereSampleVertexBuffer; //保存这个星球对应单位球的所有顶点未经过高度偏移的坐标，包含普通采样点和用于法线计算的采样点（数量是前者的两倍），用于在噪声函数上进行采样
    
    // public ComputeBuffer HeightBuffer;

    //这里还要保存CelestialBodyShape的数据，也就是保存用于随机生成这个星球的初始参数，但是在unity文档看到序列化不支持多态，
    //而我的CelestialBodyShape可能被EarthShape、MoonShape等继承，所以这里暂时不知道怎么做
    public CelestialBodyShapeRuntime _shapeRuntime;

    // private readonly float _epsilon = 0.01f;

    /// <summary>
    /// 用于存档读取
    /// </summary>
    /// <param name="save"></param>
    public void InitTerrainData(CelestialBodyTerrainSaveData save)
    {
        _radius = save.Radius;
        _heightScale = save.HeightScale;
        _normalScale = save.NormalScale;
        _lod0_map_exp = save.LOD0_map_exp;
        _maxLOD = save.maxLOD;
        _LOD0MeshSize_delta_exp = save.LOD0MeshSize_delta_exp;
        _LodLayerThreshold = save.LodLayerThreshold;

        // _unitSphereVertices = save.storeUnitSphere && save.unitSphereVertices != null
        //     ? save.unitSphereVertices
        //     : TerrainGenUtil.GetUnitSphereVertices(N);
        _unitSphereVertices = TerrainGenUtil.GetUnitSphereVertices(N);

        ComputeShaderUtil.CreateStructuredBuffer(ref _UnitSphereSampleVertexBuffer, _unitSphereVertices);

        if (save.heights != null)
        {
            _heights = save.heights;
            // ComputeShaderUtil.CreateStructuredBuffer(ref HeightBuffer, Heights);
        }
        

        _shapeRuntime = ShapeFactory.CreateRuntimeShape(save.shape);
    }

    /// <summary>
    /// 用于初始化星球数据
    /// </summary>
    /// <param name="radius"></param>
    /// <param name="heightScale"></param>
    /// <param name="normalScale"></param>
    /// <param name="lod0_map_exp"></param>
    /// <param name="maxLOD"></param>
    /// <param name="lod0MeshSize_delta_exp"></param>
    /// <param name="lodLayerThreshold"></param>
    /// <param name="shapeType">星球的形状</param>
    /// <param name="seed">Shape的随机种子</param>
    /// <param name="resolution_exp">20面体的一个面的一条棱的分割份数等于2^resolution_exp</param>
    public void InitTerrainData(float radius,
        float heightScale, float normalScale,
        int lod0_map_exp, int maxLOD, int lod0MeshSize_delta_exp, int lodLayerThreshold,
        ShapeType shapeType, int seed=0)
    {
        _radius = radius;
        _heightScale = heightScale;
        _normalScale = normalScale;
        _lod0_map_exp  = lod0_map_exp;
        _maxLOD = maxLOD;
        _LOD0MeshSize_delta_exp = lod0MeshSize_delta_exp;
        _LodLayerThreshold = lodLayerThreshold;
        Debug.Assert(_maxLOD == LodLayerThreshold + LOD0MeshSize_delta_exp,
            "请尽量保证MaxLOD-LodLayerThreshold=LOD0MeshSize_delta_exp，不然的话hi-z culling的效果会很差");
        // VertexBuffer = new ComputeBuffer(count:10, stride:sizeof(float) * 3);
        _unitSphereVertices = TerrainGenUtil.GetUnitSphereVertices(N);
        //创建保存这个单位球的顶点的数组，为后续计算高度做准备
        ComputeShaderUtil.CreateStructuredBuffer<Vector3>(ref _UnitSphereSampleVertexBuffer, _unitSphereVertices);
        
        //改成if else
        if (shapeType == ShapeType.EarthLike)
        {
            _shapeRuntime = ShapeFactory.CreateRuntimeShape<EarthShapeRuntime>(seed);
        }
        else if (shapeType == ShapeType.MoonLike)
        {
            _shapeRuntime = ShapeFactory.CreateRuntimeShape<MoonShapeRuntime>(seed);
        }else
        {
            throw new System.Exception($"ShapeType {shapeType} is not supported");
        }
    }

    /// <summary>
    /// 归一化高度的缩放公式：新高度=heightScale*(原高度-1)+1
    /// </summary>
    /// <param name="heightScale">大于0的数</param>
    public void CalculateHeights()
    {
        _heights = _shapeRuntime.CalculateHeights(_UnitSphereSampleVertexBuffer);
        // _minHeightNormalized = float.MaxValue;
        // _maxHeightNormalized = float.MinValue;
        //对高度进行缩放
        for (int i = 0; i < _heights.Length; i++)
        {
            _heights[i] = _radius * (_heightScale * (_heights[i] - 1) + 1);
            // if (_heights[i] < _minHeightNormalized)
            // {
            //     _minHeightNormalized = _heights[i]/_radius;
            // }
            // if (_heights[i] > _maxHeightNormalized)
            // {
            //     _maxHeightNormalized = _heights[i]/_radius;
            // }
        }
        //计算法线
        // for (int i = 0; i < _heights.Length; i++)
        // {
        //     Vector3 t1 = _normalCalculateSamples[i * 2 + 0] - _unitSphereVertices[i];
        //     Vector3 t2 = _normalCalculateSamples[i * 2 + 1] - _unitSphereVertices[i];
        //     float h0 = _heights[i];
        //     float h1 = _heightsAndNormalCalHeights[_heights.Length + i * 2 + 0];
        //     float h2 = _heightsAndNormalCalHeights[_heights.Length + i * 2 + 1];
        //     float dh1 = (h1-h0)/_epsilon;
        //     float dh2 = (h2-h0)/_epsilon;
        //     Vector3 gradH = t1 * dh1 + t2 * dh2;
        //     Vector3 normal = Vector3.Normalize(_unitSphereVertices[i]-normalScale * gradH);
        //
        //     _normals[i] = normal;
        // }
    }

    public CelestialBodyTerrainSaveData GetTerrainSaveData()
    {
        CelestialBodyTerrainSaveData terrainSavedata = new CelestialBodyTerrainSaveData();
        terrainSavedata.Radius = _radius;
        terrainSavedata.HeightScale = _heightScale;
        terrainSavedata.NormalScale = _normalScale;
        terrainSavedata.LOD0_map_exp =  _lod0_map_exp;
        terrainSavedata.maxLOD = _maxLOD;
        terrainSavedata.LOD0MeshSize_delta_exp = _LOD0MeshSize_delta_exp;
        terrainSavedata.LodLayerThreshold = _LodLayerThreshold;
        float[] copyHeights = new float[_heights.Length];
        Array.Copy(_heights, copyHeights, _heights.Length);
        terrainSavedata.heights = copyHeights;

        if(_shapeRuntime ==null) throw new Exception("Shape Runtime is null");
        terrainSavedata.shape = ShapeSaveBuilder.Build(_shapeRuntime);

        return terrainSavedata;
    }

    public void ReleaseAllBuffers()
    {
        ComputeShaderUtil.Release(_UnitSphereSampleVertexBuffer);
        _shapeRuntime?.ReleaseBuffers();
    }

    void OnDestroy()
    {
        ReleaseAllBuffers();
    }
}
