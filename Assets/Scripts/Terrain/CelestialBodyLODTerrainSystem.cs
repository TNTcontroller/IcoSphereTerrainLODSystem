using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Cysharp.Threading.Tasks;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct PatchPreprocess
{
    public uint _LODLayer;
    public uint _IsTopVertexUp;
    public uint _PatchPos_U;
    public uint _PatchPos_W;
    public uint _treeId;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct RenderPatch
{
    public uint _LODLayer;
    public uint _IsTopVertexUp; //1代表朝上
    public uint _PatchPosU;         // 拆分uint2的u分量
    public uint _PatchPosW;         // 拆分uint2的w分量
    public uint treeId;

    // public uint seamUFix; //1修补接缝，0不修补
    // public uint seamVFix;
    // public uint seamWFix;

    // public uint quadTreeChain;//用位数表示分割链，最右边2位表示第0层分割，以此类推
}

/// <summary>
/// 挂载在一个星球的空物体上，只管理一个星球的地形，不负责调用地形生成的类，但是提供地形的运行时修改接口，外部再调用运行时修改结果来保存到本地
/// </summary>
public class CelestialBodyLODTerrainSystem : MonoBehaviour
{
    CelestialBodyTerrainDataRuntime _terrainDataRuntime;
    
    private ComputeShader _computeShader;
    private Mesh _patchMesh;
    // private NativeArray<Vector3> _allTriangleData;
    
    private Material _instancingMat;
    private Material _lod0Mat;
    
    //--------不需要每帧用的------
    //运行时数据的基准--------
    private float[] _sparseHeight;
    private Vector3[] _sparsePositions;
    private Vector3[] _sparseUnitSpherePositions;
    //lod材质读取的StructuredBuffer--------
    private ComputeBuffer _positionBuffer;
    private ComputeBuffer _normalBuffer;
    private ComputeBuffer _unitSpherePositionsBuffer;
    //数组参数
    private ComputeBuffer _patchCountBelowLayersSumBuffer;
    
    //-------每帧都要用的----------
    private ComputeBuffer _boundingSphereBuffer;
    
    private ComputeBuffer _maxLODNodeListBuffer;
    private ComputeBuffer _nodeListA;
    private ComputeBuffer _nodeListB;
    private ComputeBuffer _finalNodeListBuffer;
    private ComputeBuffer _culledPatchBuffer;
    private ComputeBuffer _lod0PatchList;
    
    private ComputeBuffer _indirectArgsBuffer;

    private ComputeBuffer tempCounterBuffer;
    
    private GraphicsBuffer _instancingGraphicsBuffer;
    
    private CommandBuffer _commandBuffer;
    
    
    private Plane[] _cameraFrustumPlanes = new Plane[6];
    private Vector4[] _cameraFrustumPlanesObjectSpaceV4 = new Vector4[6];
    
    //------------常数------------
    private readonly int ICO_FACE_COUNT = 20;
    private readonly int MAX_LOD_LIMIT = 10;
    private readonly float _BoundRedundancy = 4f;
    private readonly float _HizDepthBias = 1f;
    private readonly Vector4 _NodeEvaluationC = new Vector4(1f, 0f, 0f, 0f);//节点评价系数，x为距离系数，其他待定
    // private readonly int _LodLayerThreshold = 1;//从最大lod开始算，有几个层级是一定会被细分的
    
    private int _kernelOfCalculateNormal;
    private int _kernelOfCalculateBoundingSphere;
    private int _kernelOfTraverseQuadTree;
    // private int _kernelOfBuildLodMap;
    private int _kernelOfBuildPatches;

    private int allTreeAllLayerPatchCount;
    private int patchCountInOneTree;
    private int[] patchCountInLayer;
    private int[] patchCountBelowLayersSum;

    private GameObject _lod0Prefab;
    
    private LOD0TerrainObjectPool _lod0TerrainObjectPool;
    //--------------脏标记------------
    // private bool _isTerrainDirty=false;

    public GameObject CreateLOD0GameObject(Vector4Int id, out Mesh mesh)
    {
        //根据Vector4Int按照uw顺序遍历_sparsePositions，获得顶点数组，复制一份_patchMesh，将其mesh.vertices替换
        //创建一个gameObject，给其挂上meshRenderer、meshFilter、meshCollider，替换对应的mesh
        mesh = Instantiate(_patchMesh);

        int n_mesh = 1<<(_terrainDataRuntime.LOD0_map_exp+_terrainDataRuntime.LOD0MeshSize_delta_exp);
        int n_map_facet = 1<<(_terrainDataRuntime.LOD0_map_exp + _terrainDataRuntime.MaxLOD);
        int n_map_lod0 = 1 << _terrainDataRuntime.LOD0_map_exp;
        var size_map = n_map_facet + 1;

        int tempId = 0;
        float scale_mesh = 1<<_terrainDataRuntime.LOD0MeshSize_delta_exp;
        Vector3[] tempVertices = new Vector3[mesh.vertices.Length];
        for(int w_mesh=0; w_mesh<=n_mesh; w_mesh++)
        {
            for(int u_mesh=0; u_mesh<=n_mesh-w_mesh; u_mesh++)
            {
                int v_mesh = n_mesh - u_mesh - w_mesh;
                //从这里开始relative坐标比mesh坐标要更细，所以会出现小数，得换成float类型
                
                float u_relative = u_mesh / scale_mesh;
                float v_relative = v_mesh / scale_mesh;
                float w_relative = w_mesh / scale_mesh;

                Vector2 uw_relative,uw_absolute;
                uw_relative = new Vector2(u_relative,w_relative);
                float scale_lod = 1/*<<patchData._LODLayer*/;
                if(id.IsTopVertexUp != 0)
                {//朝上，方向和绝对重心坐标一样
                    uw_absolute = uw_relative * scale_lod + new Vector2(id.PatchPos_U, id.PatchPos_W);
                }
                else{
                    //朝下，方向和绝对重心坐标相反
                    uw_absolute = -uw_relative * scale_lod + new Vector2(id.PatchPos_U, id.PatchPos_W);
                }
                uw_absolute = Vector2.Max(Vector2.zero, uw_absolute);//防止浮点误差导致floor操作导致这个坐标小于0
                float v_absolute = (float)n_map_facet - uw_absolute.x - uw_absolute.y;
                
                //这里要考虑插值，参考shader的插值方式
                // int lod0Index = treeId * size_map * size_map + w * size_map + u;
                // mesh.vertices[lod0Index] = _sparsePositions[lod0Index];
                //---------采样星球位置数据开始，两种方法-------------------
                //（1）新方法，采样三个点，如下图所示，使用中心坐标插值-------
                //   /\----/
                //  /  \  /
                // /----\/
                //当点在左下三角形以内时为第一种情况，在右上三角形以内时为第二种情况
                Vector2 uw_left_down = new Vector2(Mathf.Floor(uw_absolute.x),Mathf.Floor(uw_absolute.y));
                float v_left_down = n_map_facet - uw_left_down.x - uw_left_down.y;
                //判断要采样的网格点在左下还是右上三角形中,v_left_down-1即可得到左下和右上的分界线，用v_left_down-1<0判断边界情况
                Vector3 posOS;
                if(v_absolute >= v_left_down-1) //在左下三角形中，
                {//采样三个点，分别是uw_left_down,uw_left_down+float2(1,0),uw_left_down+float2(0,1)
                    Vector2 sample0, sample1, sample2;
                    sample0= uw_left_down;
                    if(uw_left_down.x + uw_left_down.y >= n_map_facet)
                    {//这种情况正好在右边界的网格点上，如果加上float2(1,0)和float2(0,1)会导致采样点出界，因此令三个采样点都相同
                        sample1=sample0;
                        sample2=sample0;
                    }else
                    {
                        sample1 = uw_left_down + Vector2.right;
                        sample2 = uw_left_down + Vector2.up;
                    }
                    Vector3 posV = _sparsePositions[id.treeId * size_map * size_map + (int)Mathf.Round(sample0.y)*size_map+(int)Mathf.Round(sample0.x)];                
                    Vector3 posU = _sparsePositions[id.treeId * size_map * size_map + (int)Mathf.Round(sample1.y)*size_map+(int)Mathf.Round(sample1.x)];
                    Vector3 posW = _sparsePositions[id.treeId * size_map * size_map + (int)Mathf.Round(sample2.y)*size_map+(int)Mathf.Round(sample2.x)];
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = uw_absolute.x-Mathf.Floor(uw_absolute.x);
                    w_smooth = uw_absolute.y-Mathf.Floor(uw_absolute.y);
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posV * v_smooth + posU * u_smooth + posW * w_smooth;
                }
                else
                {//在右上三角形中，采样三个点，分别是uw_left_down+float2(1,0),uw_left_down+float2(0,1),uw_left_down+float2(1,1)
                    Vector2 sample0 = uw_left_down + Vector2.right;
                    Vector2 sample1 = uw_left_down + Vector2.up;
                    Vector2 sample2 = uw_left_down + new Vector2(1,1);
                
                    Vector3 posW = _sparsePositions[id.treeId * size_map * size_map + (int)Mathf.Round(sample0.y)*size_map+(int)Mathf.Round(sample0.x)];
                    Vector3 posU = _sparsePositions[id.treeId * size_map * size_map + (int)Mathf.Round(sample1.y)*size_map+(int)Mathf.Round(sample1.x)];
                    Vector3 posV = _sparsePositions[id.treeId * size_map * size_map + (int)Mathf.Round(sample2.y)*size_map+(int)Mathf.Round(sample2.x)];
                    
                    float u_smooth,v_smooth,w_smooth;
                    u_smooth = Mathf.Ceil(uw_absolute.x)-uw_absolute.x;
                    w_smooth = Mathf.Ceil(uw_absolute.y)-uw_absolute.y;
                    v_smooth = 1 - u_smooth - w_smooth;
                    posOS = posW * w_smooth + posU * u_smooth + posV * v_smooth;
                }

                tempVertices[tempId] = posOS;
                tempId++;
            }
        }

        mesh.vertices = tempVertices;
        mesh.name = $"LOD0_{id.treeId}_{id.PatchPos_U}_{id.PatchPos_W}_"+(id.IsTopVertexUp==1?"Up":"Down");
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        if (this._lod0Prefab == null)
        {
            // var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshCollider));
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshCollider), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
            // go.GetComponent<MeshRenderer>().material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            go.GetComponent<MeshRenderer>().sharedMaterial = _lod0Mat;
            return go;
        }
        else
        {
            var go = Instantiate(this._lod0Prefab);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
            var comp = go.AddComponent<MeshRenderer>();
            go.GetComponent<MeshRenderer>().sharedMaterial = _lod0Mat;
            return go;
        }
        
    }
    
    public void InitializeTerrain(CelestialBodyTerrainDataRuntime terrainDataRuntime, GameObject lod0Prefab=null)
    {
        this._lod0Prefab = lod0Prefab;
        _terrainDataRuntime = terrainDataRuntime;
        _computeShader = GlobalResources.GetLODComputeShader();
        _commandBuffer = new CommandBuffer();
        _commandBuffer.name = "";
    
        //创建lod0对象池
        _lod0TerrainObjectPool = new LOD0TerrainObjectPool(15f, this.transform, CreateLOD0GameObject);
        
        // 1. 基础参数
        var n_lod0_map = 1 << _terrainDataRuntime.LOD0_map_exp;
        var n_map_facet = 1<<(_terrainDataRuntime.LOD0_map_exp + _terrainDataRuntime.MaxLOD);
        var n_mesh = n_lod0_map * (1<<_terrainDataRuntime.LOD0MeshSize_delta_exp);
        var size_map = n_map_facet + 1;
        
        int maxDiverseCount = ICO_FACE_COUNT*(1 << _terrainDataRuntime.MaxLOD)*(1 << _terrainDataRuntime.MaxLOD);//当全部细分到LOD0时的patch数量
        //所有不同层级可能的patch的总数
        allTreeAllLayerPatchCount = 0; patchCountInOneTree=0;
        patchCountInLayer = new int[MAX_LOD_LIMIT+1];
        patchCountBelowLayersSum = new int[MAX_LOD_LIMIT + 1];
        for (int lod = 0; lod <= _terrainDataRuntime.MaxLOD; lod++)
        {
            int currentLODPatchCount = (1 << (_terrainDataRuntime.MaxLOD - lod)) *
                       (1 << (_terrainDataRuntime.MaxLOD - lod));
            allTreeAllLayerPatchCount += ICO_FACE_COUNT * currentLODPatchCount;
            patchCountInOneTree += currentLODPatchCount;
            patchCountInLayer[lod] = currentLODPatchCount;
            // patchCountBelowLayersSum[lod] = lod > 0 ? patchCountBelowLayersSum[lod - 1] + currentLODPatchCount : currentLODPatchCount;
            patchCountBelowLayersSum[lod] = lod > 0 ? patchCountBelowLayersSum[lod - 1] + patchCountInLayer[lod - 1] : 0;
        }
        int[] patchCountBelowLinesSum = new int[(1 << MAX_LOD_LIMIT)* (MAX_LOD_LIMIT+1)];
        // int temp = 0;
        // for (int y = 0; y < _terrainDataRuntime.MaxLOD; y++)
        // {
        //     int temp1=1<<(_terrainDataRuntime.MaxLOD-patch._LODLayer);
        //     temp+=2*temp1-1-i*2;
        //     patchCountBelowLinesSum
        // }
        for (int lod = 0; lod <= _terrainDataRuntime.MaxLOD; lod++)
        {
            int sum = 0;
            int currLodASidePatchCount = 1 << (_terrainDataRuntime.MaxLOD - lod);
            int[] tempArray = new int[1 << (_terrainDataRuntime.MaxLOD - lod)];
            for (int patch_y = 0; patch_y < 1 << (_terrainDataRuntime.MaxLOD-lod); patch_y++)
            {
                sum+=2*currLodASidePatchCount-1-patch_y*2;
                tempArray[patch_y] = 2*currLodASidePatchCount-1-patch_y*2;
                if (patch_y==0)
                {
                    patchCountBelowLinesSum[patch_y * (_terrainDataRuntime.MaxLOD + 1) + lod] = 0;
                }
                else
                {
                    patchCountBelowLinesSum[patch_y * (_terrainDataRuntime.MaxLOD + 1) + lod] =
                        patchCountBelowLinesSum[(patch_y-1) * (_terrainDataRuntime.MaxLOD + 1) + lod] + tempArray[patch_y-1];
                }
                
                // patchCountBelowLinesSum[patch_y * (_terrainDataRuntime.MaxLOD + 1) + lod] = sum;
            }                
        }
        
        //设置computeShader的keyword
        if(SystemInfo.usesReversedZBuffer){
            _computeShader.EnableKeyword("_REVERSE_Z");
        }else{
            _computeShader.DisableKeyword("_REVERSE_Z");
        }
        
        
        //----------初始化computeBuffer------------------
        _boundingSphereBuffer = new ComputeBuffer(allTreeAllLayerPatchCount, Marshal.SizeOf(typeof(Vector4)));
        _maxLODNodeListBuffer = new ComputeBuffer(ICO_FACE_COUNT, Marshal.SizeOf(typeof(PatchPreprocess)),
            ComputeBufferType.Append);
        _nodeListA = new ComputeBuffer(maxDiverseCount, Marshal.SizeOf(typeof(PatchPreprocess)),
            ComputeBufferType.Append);
        _nodeListB = new ComputeBuffer(maxDiverseCount, Marshal.SizeOf(typeof(PatchPreprocess)),
            ComputeBufferType.Append);
        _finalNodeListBuffer = new ComputeBuffer(maxDiverseCount, Marshal.SizeOf(typeof(PatchPreprocess)),
            ComputeBufferType.Append);
        _culledPatchBuffer =
            new ComputeBuffer(maxDiverseCount, Marshal.SizeOf(typeof(RenderPatch)), ComputeBufferType.Append);
        _lod0PatchList = new ComputeBuffer(maxDiverseCount / 4, Marshal.SizeOf(typeof(PatchPreprocess)),
            ComputeBufferType.Append);
        this.InitMaxLODNodeListData();
        _indirectArgsBuffer = new ComputeBuffer(3,4,ComputeBufferType.IndirectArguments);
        _indirectArgsBuffer.SetData(new uint[]{1,1,1});
        _instancingGraphicsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
            GraphicsBuffer.IndirectDrawIndexedArgs.size);
        // _patchIndirectArgs.SetData(new uint[]{TerrainAsset.patchMesh.GetIndexCount(0),0,0,0,0});
        tempCounterBuffer = new ComputeBuffer(1, Marshal.SizeOf(typeof(int)), ComputeBufferType.IndirectArguments);
        
        
        
        // _instancingMat = new Material(Shader.Find("Awaken/Patch"));
        _instancingMat = GlobalResources.GetGpuInstancingPatchMaterial();
        _lod0Mat = GlobalResources.GetLod0PatchMaterial();
        
        // 2. 生成三角形Mesh
        _patchMesh = TerrainGenUtil.CreateTriangleMesh(_terrainDataRuntime.LOD0_map_exp + _terrainDataRuntime.LOD0MeshSize_delta_exp, 1f);
        if (_patchMesh == null) return;
        uint tempIndexCount = _patchMesh.GetIndexCount(0);
        var tempArgsArray = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        tempArgsArray[0] = new GraphicsBuffer.IndirectDrawIndexedArgs
        {
            indexCountPerInstance = /*_patchMesh.GetIndexCount(0)*/tempIndexCount,
            instanceCount = 0, startIndex = 0, baseVertexIndex = 0, startInstance = 0,
        };
        _instancingGraphicsBuffer.SetData(tempArgsArray);
        
        //3.生成三角形的数据（）
        Vector3[] sphereVertices = _terrainDataRuntime.UnitSphereVertices;
        Vector3[] unitSphereVertices = _terrainDataRuntime.UnitSphereVertices;
        // Vector3[] SphereNormals = _terrainDataRuntime.Normals;
        float[] heights = _terrainDataRuntime.Heights;
        for (int i = 0; i < sphereVertices.Length; i++)
        {
            sphereVertices[i] *= heights[i];
        }
        
        //3.1，生成所有patch的材质采样用的buffer，包括顶点位置buffer和法线buffer。（考虑到地形编辑，不能采用返回新的computeBuffer的方式）
        //改成生成顶点高度和顶点位置sparse数组，运行时的地形修改以sparse数组为基准。修改高度时同时修改顶点高度和顶点位置，最终保存到本地时直接取用前者就行
        _sparseHeight = TerrainGenUtil.GetIcosphereSparseArray(heights, n_map_facet);
        _sparsePositions = TerrainGenUtil.GetIcosphereSparseArray(sphereVertices, n_map_facet);
        _sparseUnitSpherePositions = TerrainGenUtil.GetIcosphereSparseArray(unitSphereVertices, n_map_facet);
        ComputeShaderUtil.CreateStructuredBuffer(ref _positionBuffer, _sparsePositions);
        ComputeShaderUtil.CreateStructuredBuffer<Vector3>(ref _normalBuffer, _sparsePositions.Length);
        ComputeShaderUtil.CreateStructuredBuffer(ref _unitSpherePositionsBuffer, _sparseUnitSpherePositions);
        
        
        //4.四叉树分割与生成patch相关，初始化computeShader的参数
        //填充patch数据
        this.InitKernels();
        //设置computeShader的元参数
        _computeShader.SetFloat(ShaderConstants.BoundRedundancy, _BoundRedundancy);//包围盒在留出冗余空间，应对精度不足
        _computeShader.SetFloat(ShaderConstants.HizDepthBias, _HizDepthBias);
        _computeShader.SetVector(ShaderConstants.NodeEvaluationC, _NodeEvaluationC);//节点评价系数。x为距离系数
        _computeShader.SetInt(ShaderConstants.LodLayerThreshold, _terrainDataRuntime.LodLayerThreshold); //在这个层级以上无论如何一定会分割，
        _computeShader.SetInt(ShaderConstants.MaxLOD, _terrainDataRuntime.MaxLOD);
        _computeShader.SetInt(ShaderConstants.N_lod0_map, n_lod0_map);
        _computeShader.SetInt(ShaderConstants.PatchCountInOneTree, patchCountInOneTree);
        _computeShader.SetInt(ShaderConstants.PatchCountAllTree, allTreeAllLayerPatchCount);
        // _computeShader.SetInts(ShaderConstants.PatchCountInLayer, patchCountInLayer);
        // ComputeShaderUtil.CreateStructuredBuffer(ref patchCountInLayerBuffer, patchCountInLayer);
        // _computeShader.SetBuffer(_kernelOfCalculateBoundingSphere, ShaderConstants.PatchCountInLayer, patchCountInLayerBuffer);
        // _computeShader.SetInts(ShaderConstants.PatchCountBelowLayersSum, patchCountBelowLayersSum);
        ComputeShaderUtil.CreateStructuredBuffer(ref _patchCountBelowLayersSumBuffer, patchCountBelowLayersSum);
        _computeShader.SetBuffer(_kernelOfTraverseQuadTree, ShaderConstants.PatchCountBelowLayersSum, _patchCountBelowLayersSumBuffer);
        _computeShader.SetBuffer(_kernelOfBuildPatches, ShaderConstants.PatchCountBelowLayersSum, _patchCountBelowLayersSumBuffer);
        _computeShader.SetInts(ShaderConstants.PatchCountBelowLinesSum, patchCountBelowLinesSum);
        _computeShader.SetFloat(ShaderConstants.NormalScale, _terrainDataRuntime.NormalScale);
        float Lod0PatchSize = 2 * Mathf.Sqrt(_terrainDataRuntime.Radius * _terrainDataRuntime.Radius /
                                             (1 + TerrainGenUtil.goldenRatioFloat * TerrainGenUtil.goldenRatioFloat));
        _computeShader.SetFloat(ShaderConstants.Lod0PatchSize, Lod0PatchSize); //lod0时patch的一条边的边长（近似）,根据星球半径和maxLOD来计算
        
        //4.1 预计算boundingSphere、法线
        _commandBuffer.Clear();
        // _commandBuffer.SetComputeBufferParam();
        Vector3Int normalThreadGroupSizes = ComputeShaderUtil.GetThreadGroupSizes(_computeShader, _kernelOfCalculateNormal);
        Vector3Int boundThreadGroupSizes = ComputeShaderUtil.GetThreadGroupSizes(_computeShader, _kernelOfCalculateBoundingSphere);
        
        // ComputeShaderUtil.GetThreadGroupSizes(_computeShader, _kernelOfCalculateNormal);
        //3.2 使用position对包围球进行预计算，生成每个LOD层级的可能的每个patch的最大最小高度差值，保存在一个computeBuffer中，用这个值在运行时估计包围球大小
        _commandBuffer.DispatchCompute(_computeShader, _kernelOfCalculateBoundingSphere,
            Mathf.CeilToInt(allTreeAllLayerPatchCount / (float)boundThreadGroupSizes.x), 1, 1);
        //3.3 使用position对法线进行预计算
        _commandBuffer.DispatchCompute(_computeShader, _kernelOfCalculateNormal,
            Mathf.CeilToInt(size_map / (float)normalThreadGroupSizes.x),
            Mathf.CeilToInt(size_map / (float)normalThreadGroupSizes.y), 
            20);
        Graphics.ExecuteCommandBuffer(_commandBuffer);
        
        
        // 5.给instancing材质传入基本不会变的参数
        //(1)所有实例相同，不变的属性
        _instancingMat.SetColor(ShaderConstants.BaseColor, Color.cyan);
        _instancingMat.SetFloat(ShaderConstants.Radius, _terrainDataRuntime.Radius);//这个参数不直接用来控制网格位置，只是用于着色辅助计算
        _instancingMat.SetInteger(ShaderConstants.N_lod0_map, n_lod0_map);
        _instancingMat.SetInteger(ShaderConstants.LOD0MeshSize_delta_exp, _terrainDataRuntime.LOD0MeshSize_delta_exp);
        _instancingMat.SetInteger(ShaderConstants.MaxLOD, _terrainDataRuntime.MaxLOD);
        //（3）一个lodMax块三角形内共享，但20个面不同的属性
        _instancingMat.SetBuffer(ShaderConstants.PositionBuffer, _positionBuffer);
        _instancingMat.SetBuffer(ShaderConstants.NormalBuffer, _normalBuffer);
        //(4）所有实例不同的属性buffer，数据每帧不同，但buffer不需要每帧都设置
        _instancingMat.SetBuffer(ShaderConstants.PatchBuffer, _culledPatchBuffer);
        //(5)PBR着色属性
        _instancingMat.SetVector(ShaderConstants.HeightMinMax,
            new Vector4(_terrainDataRuntime.MinHeightNormalized, _terrainDataRuntime.MaxHeightNormalized, 0, 0));
        _instancingMat.SetFloat(ShaderConstants.OceanLevel, 0.94f);
        
        //6. 给lod0材质传入基本参数
        _lod0Mat.SetFloat(ShaderConstants.Radius, _terrainDataRuntime.Radius);
        _lod0Mat.SetVector(ShaderConstants.HeightMinMax,
            new Vector4(_terrainDataRuntime.MinHeightNormalized, _terrainDataRuntime.MaxHeightNormalized, 0, 0));
        _lod0Mat.SetFloat(ShaderConstants.OceanLevel, 0.94f);
        
        
        //----------boundSphere调试用--------------
        //获取GPU包围盒计算结果
        boundSphereArr = new Vector4[allTreeAllLayerPatchCount]; 
        _boundingSphereBuffer.GetData(boundSphereArr);
        //使用Cpu来计算BoundSphere位置
        this.CalculateBoundsByCpu();
        //----------boundSphere调试用结束
    }
    
    private void InitMaxLODNodeListData(){
        PatchPreprocess[] nodeList = new PatchPreprocess[ICO_FACE_COUNT];
        for (int i = 0; i < ICO_FACE_COUNT; i++)
        {
            // nodeList[i] = new PatchDescriptor();
            nodeList[i]._LODLayer = (uint)_terrainDataRuntime.MaxLOD;
            nodeList[i]._IsTopVertexUp = 1u;
            nodeList[i]._PatchPos_U = 0;
            nodeList[i]._PatchPos_W = 0;
            nodeList[i]._treeId = (uint)i;
        }
        
        _maxLODNodeListBuffer.SetData(nodeList);
    }
    
    private void InitKernels()
    {
        _kernelOfCalculateNormal = _computeShader.FindKernel("CalculateNormal");
        _kernelOfCalculateBoundingSphere =  _computeShader.FindKernel("CalculateBoundingSphere");
        _kernelOfTraverseQuadTree = _computeShader.FindKernel("TraverseQuadTree");
        // _kernelOfBuildLodMap = _computeShader.FindKernel("BuildLodMap");
        _kernelOfBuildPatches = _computeShader.FindKernel("BuildPatches");
        
        this.BindComputeShader(_kernelOfCalculateNormal);
        this.BindComputeShader(_kernelOfCalculateBoundingSphere);
        this.BindComputeShader(_kernelOfTraverseQuadTree);
        // this.BindComputeShader(_kernelOfBuildLodMap);
        this.BindComputeShader(_kernelOfBuildPatches);
    }
    private void BindComputeShader(int kernelIndex)
    {
        // _computeShader.SetTexture(kernelIndex,"QuadTreeTexture",_asset.quadTreeMap);
        if (kernelIndex == _kernelOfCalculateNormal)
        {
            //输入顶点位置
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.PositionBuffer, _positionBuffer);
            //输出法线
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.NormalBuffer, _normalBuffer);
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.UnitSpherePositionsBuffer,  _unitSpherePositionsBuffer);
        }else if (kernelIndex == _kernelOfCalculateBoundingSphere)
        {
            //输入顶点位置
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.PositionBuffer, _positionBuffer);
            //输出包围球的中心和半径
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.RWBoundingSphereBuffer, _boundingSphereBuffer);
        }else if(kernelIndex == _kernelOfTraverseQuadTree){
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.PositionBuffer, _positionBuffer);
            _computeShader.SetBuffer(kernelIndex,ShaderConstants.AppendFinalNodeList, _finalNodeListBuffer);
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.LOD0PatchList, _lod0PatchList);
            _computeShader.SetBuffer(kernelIndex, ShaderConstants.BoundingSphereBuffer, _boundingSphereBuffer);
        //     _computeShader.SetTexture(kernelIndex,"MinMaxHeightTexture",_asset.minMaxHeightMap);
        //     _computeShader.SetBuffer(kernelIndex,ShaderConstants.NodeDescriptors,_nodeDescriptors);
        // }else if(kernelIndex == _kernelOfBuildLodMap){
        //     _computeShader.SetTexture(kernelIndex,ShaderConstants.LodMap,_lodMap);
        //     _computeShader.SetBuffer(kernelIndex,ShaderConstants.NodeDescriptors,_nodeDescriptors);
        }
        else if(kernelIndex == _kernelOfBuildPatches){
        //     _computeShader.SetTexture(kernelIndex,ShaderConstants.LodMap,_lodMap);
        //     _computeShader.SetTexture(kernelIndex,"MinMaxHeightTexture",_asset.minMaxHeightMap);
        _computeShader.SetBuffer(kernelIndex, ShaderConstants.FinalNodeList, _finalNodeListBuffer);
        _computeShader.SetBuffer(kernelIndex, ShaderConstants.CulledPatchList, _culledPatchBuffer);
        _computeShader.SetBuffer(kernelIndex, ShaderConstants.BoundingSphereBuffer, _boundingSphereBuffer);
        //     _computeShader.SetBuffer(kernelIndex,"PatchBoundsList",_patchBoundsBuffer);
        }
    }
    
    /// <summary>
    /// 负责更新二叉树信息，
    /// </summary>
    /// <param name="basedCamera">以哪个相机的位置为依据进行更新</param>
    public void UpdatePlanetLOD(Camera basedCamera)
    {
        //清理上一帧数据
        _commandBuffer.Clear();
        this.ClearBufferCounter();
        // _commandBuffer.SetBufferCounterValue(_maxLODNodeListBuffer,1); //调试用，只对20面体的第一个面做四叉树分割
        
        //传入物体空间的相机视锥的六个面
        this.UpdateCameraObjectSpaceFrustumPlanes(basedCamera);
        _computeShader.SetMatrix(ShaderConstants.ObjectToWorld, this.transform.localToWorldMatrix);
        
        //传入物体空间的相机位置
        Vector3 camPos = transform.InverseTransformPoint(basedCamera.transform.position);
        // camPos = transform.InverseTransformPoint(LodTestGO.transform.position);
        _commandBuffer.SetComputeVectorParam(_computeShader, ShaderConstants.CamPosOS, camPos);
        
        //(1)使用computeshader做四叉树分割
        _commandBuffer.CopyCounterValue(_maxLODNodeListBuffer, _indirectArgsBuffer, 0);
        ComputeBuffer consumeNodeList = _nodeListA;
        ComputeBuffer appendNodeList = _nodeListB;
        for(int lod=_terrainDataRuntime.MaxLOD; lod>=0; lod--)
        {
            _commandBuffer.SetComputeIntParam(_computeShader, ShaderConstants.PassLOD, lod);
            if (lod == _terrainDataRuntime.MaxLOD)
            {
                _commandBuffer.SetComputeBufferParam(_computeShader, _kernelOfTraverseQuadTree,
                    ShaderConstants.ConsumeNodeList, _maxLODNodeListBuffer);
            }
            else
            {
                _commandBuffer.SetComputeBufferParam(_computeShader, _kernelOfTraverseQuadTree,
                    ShaderConstants.ConsumeNodeList, consumeNodeList);
            }
            _commandBuffer.SetComputeBufferParam(_computeShader, _kernelOfTraverseQuadTree,
                ShaderConstants.AppendNodeList, appendNodeList);
            _commandBuffer.DispatchCompute(_computeShader, _kernelOfTraverseQuadTree, _indirectArgsBuffer, 0);
            //把appendNodeList的数量复制到_indirectArgsBuffer的x处，代表x方向的线程组数量
            _commandBuffer.CopyCounterValue(appendNodeList, _indirectArgsBuffer, 0);
            (consumeNodeList, appendNodeList) = (appendNodeList, consumeNodeList);
        }
        
        //(2)使用computeshader做接缝修补，似乎可以取消接缝修补的步骤？三角形patch重心坐标采样似乎天然地填补了缝隙。
        //经过验证，只要_terrainDataRuntime.MaxLOD-_LodLayerThreshold = LOD0MeshSize_delta_exp，就可以让接缝自然修补
        
        //(3)最终生成供材质读取的patch，在这之中还要做culling
        _commandBuffer.CopyCounterValue(_finalNodeListBuffer, _indirectArgsBuffer, 0);//把finalNodeListBuffer的数量放到x上
        _commandBuffer.DispatchCompute(_computeShader, _kernelOfBuildPatches, _indirectArgsBuffer, 0);
        _commandBuffer.CopyCounterValue(_culledPatchBuffer, _instancingGraphicsBuffer, 4);
        Graphics.ExecuteCommandBuffer(_commandBuffer);
        
        //给材质传入每帧改变的参数
        //(2)所有实例相同，经常变的属性
        _instancingMat.SetMatrix(ShaderConstants.ObjectToWorld, this.transform.localToWorldMatrix);
        
        
        //-----------------调试开始-----------------------------------
        //获取compute shader输出的数据，调试用----------
        // int[] tempCounterArray = new int[1];
        // int maxDiverseCount = ICO_FACE_COUNT*(1 << _terrainDataRuntime.MaxLOD)*(1 << _terrainDataRuntime.MaxLOD);
        // //获取quadTree分割结果
        // ComputeBuffer.CopyCount(_finalNodeListBuffer, tempCounterBuffer2, 0);
        // tempCounterBuffer2.GetData(tempCounterArray);
        // var QuadTreeDiversedPatchArr = new PatchPreprocess[tempCounterArray[0]];
        // _finalNodeListBuffer.GetData(QuadTreeDiversedPatchArr,0,0,tempCounterArray[0]);
        // //获取裁剪结果
        // GraphicsBuffer.IndirectDrawIndexedArgs[] arr = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        // _instancingGraphicsBuffer.GetData(arr);
        // var culledPatchArr = new RenderPatch[arr[0].instanceCount]; 
        // _culledPatchBuffer.GetData(culledPatchArr,0,0,(int)arr[0].instanceCount);
        //
        // tempCounterBuffer2.Dispose();
        
        //
        //C#端验证裁剪算法----------------
        CullBoundSphere();
        //C#端验证根据patch获取BoundIndex的算法对不对
        //------------------调试结束-------------------------------------------

    }

    /// <summary>
    /// 负责GPU instancing的渲染
    /// </summary>
    /// <param name="renderCamera">渲染到哪个相机</param>
    public void RenderByGPUInstancing(Camera renderCamera)
    {
        var renderParams = new RenderParams(_instancingMat);//新建这个struct必须传入mat，经测试不传入的话instancing会失败
        renderParams.camera = renderCamera;
        renderParams.shadowCastingMode = ShadowCastingMode.On;
        renderParams.worldBounds = new Bounds(Vector3.zero, 100000*Vector3.one);
        renderParams.receiveShadows = true;
        // renderParams.material = _instancingMat;//这句不起作用
        
        //实际绘制
        Graphics.RenderMeshIndirect(renderParams, _patchMesh, _instancingGraphicsBuffer, 1);
    }
    /// <summary>
    /// 负责更新lod0的gameObject
    /// </summary>
    public void UpdateLOD0()
    {
        int[] tempCounterArray = new int[1];
        //从computeBuffer中读取lod0信息数组，依次检查lod0对象池中是否有对应的mesh，如果没有则创建mesh并添加到池中，并用GameObject显示，如果有则跳过，在池中设置生命时间为最大。
        //然后反过来检查，对象池中的哪些lod0patch在lod0信息数组中没有，如果没有，则在对象池中减少那个lod0的生命时间，并设置其gameObject的active为false
        //最后检查对象池中哪些lod0的生命时间减到小于等于0了，将其移出对象池，删除对应的gameObject
        //获取lod0patch的结果
        ComputeBuffer.CopyCount(_lod0PatchList, tempCounterBuffer, 0);
        tempCounterBuffer.GetData(tempCounterArray);
        var lod0PatchArr = new PatchPreprocess[tempCounterArray[0]];
        _lod0PatchList.GetData(lod0PatchArr,0,0,tempCounterArray[0]);
        var lod0PatchKeyArr = new Vector4Int[lod0PatchArr.Length];
        for (int i = 0; i < lod0PatchArr.Length; i++)
        {
            lod0PatchKeyArr[i] = new Vector4Int
            {
                treeId = lod0PatchArr[i]._treeId,
                PatchPos_U = lod0PatchArr[i]._PatchPos_U,
                PatchPos_W = lod0PatchArr[i]._PatchPos_W,
                IsTopVertexUp = lod0PatchArr[i]._IsTopVertexUp,
            };
        }
        //得到lod0PatchArr的数组
        _lod0TerrainObjectPool.UpdatePool(lod0PatchKeyArr);
    }

    //-------调试用函数和属性，显示Boundsphere的位置--------------
    private Vector4[] boundSphereArr;
    private Vector4[] boundSphereArrByCpu;

    public void CalculateBoundsByCpu()
    {
        if (boundSphereArrByCpu == null || boundSphereArrByCpu.Length != allTreeAllLayerPatchCount)
        {
            boundSphereArrByCpu = new Vector4[allTreeAllLayerPatchCount];
        }
        int n_lod0_map = 1 << _terrainDataRuntime.LOD0_map_exp;
        //遍历所有patch
        //tree
        // for ()
        // {
        //     //lod
        //     for ()
        //     {
        //         //patchY,patchX
        //         for
        //     }
        // }
        
        
        //保存一个patch的所有噪声采样顶点的数组，避免两次遍历
        Vector3[] vertInPatchArr = new Vector3[TerrainGenUtil.GetTriangleVertCountByN(n_lod0_map)];
        for (int index = 0; index < allTreeAllLayerPatchCount; index++)
        {
            
            //计算treeId
            int treeId = index / patchCountInOneTree;
            int temp = index % patchCountInOneTree;
            //计算lodLayer
            int lodLayer=0, facet_patch_index=0;
            for (int lod = 0; lod <= _terrainDataRuntime.MaxLOD; lod++)
            {
                if (temp >= patchCountInLayer[lod])
                {
                    temp -= patchCountInLayer[lod];
                }else
                {
                    lodLayer=lod;
                    facet_patch_index = temp;
                    break;
                }
            }
            int yMax = 1<<(_terrainDataRuntime.MaxLOD-lodLayer);
            int temp2 = facet_patch_index;
            int patchY=0,patchX=0;
            //计算patchX,patchY，
            for (int y=0; y<yMax; y++)
            {
                if (temp2 >= (yMax-y)*2-1 )
                {
                    temp2 -= (yMax-y)*2-1;
                }else
                {
                    patchX = temp2;
                    patchY = y;
                    break;
                }
            }
            // 然后找到主顶点，确定patch朝上还是朝下，遍历所有顶点
            int mainVertexU,mainVertexW;
            bool isTopVertexUp;
            int onePatchStep = n_lod0_map<<lodLayer;
            if (patchX%2 == 0)
            {//方向朝上的三角形patch
                mainVertexU = (patchX/2)*onePatchStep;
                mainVertexW = patchY * onePatchStep;
                isTopVertexUp = true;
            }else
            {//方向朝下的三角形patch
                mainVertexU = (patchX/2+1)*onePatchStep;
                mainVertexW = (patchY + 1) * onePatchStep;
                isTopVertexUp = false;
            }
            
            //常规uw遍历采样点
            int n_map_facet = n_lod0_map << _terrainDataRuntime.MaxLOD;
            //使用递推式计算平均值，避免数值爆炸---------------
            Vector3 positionAvg=Vector3.zero,formerAvg=Vector3.zero;
            int vertK=1;
            for (int w_rel = 0; w_rel <= n_lod0_map; w_rel++)
            {
                for (int u_rel=0; u_rel <= n_lod0_map - w_rel; u_rel++)
                {
                    int u_abs,w_abs;
                    int scale_lod = 1<<lodLayer;
                    //得到绝对UW坐标
                    if (isTopVertexUp)
                    {
                        u_abs = u_rel * scale_lod + mainVertexU;
                        w_abs = w_rel * scale_lod + mainVertexW;
                    }else
                    {
                        u_abs = -u_rel * scale_lod + mainVertexU;
                        w_abs = -w_rel * scale_lod + mainVertexW;
                    }
    
                    Vector3 pos = _sparsePositions[treeId*(n_map_facet+1)*(n_map_facet+1)+w_abs*(n_map_facet+1)+u_abs];
                    vertInPatchArr[vertK-1] = pos;
                    if (vertK==1)
                    {
                        positionAvg = pos;
                        formerAvg = pos;
                    }else
                    {
                        positionAvg = formerAvg + (pos - formerAvg)/vertK;
                        formerAvg = positionAvg;
                    }
                    
                    vertK++;
                }
            }

            float maxDis = 0;
            foreach(Vector3 vert in vertInPatchArr)
            {
                maxDis = Mathf.Max(maxDis, Vector3.Distance(vert, positionAvg));
            }

            boundSphereArrByCpu[index] = new Vector4(positionAvg.x, positionAvg.y, positionAvg.z, maxDis);
        }
    }
    public void ShowBoundSphere(int[] treeIds, int lod, int patchX, int patchY)
    {//把球挂到子物体上，设置tag为"BoundSphere"，并设置位置和缩放
        //先把子物体的BoundSphere都删除
        foreach(Transform child in this.transform){
            if(child.name.StartsWith("BoundSphere")){
                Destroy(child.gameObject);
            }
        }

        for(var i = 0; i < treeIds.Length; i ++){
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BoundSphere_treeId_"+treeIds[i]+"_lod_"+lod+"_patch_x"+patchX+"_patch_y"+patchY;
            sphere.transform.SetParent(this.transform);
            //-----循环计算法belowLinesSum---------
            int currLod_ASidePatchCount = 1<<(_terrainDataRuntime.MaxLOD-lod),belowLinesSum=0;
            for (int j=0;j<patchY;j++)
            {
                belowLinesSum+=2*currLod_ASidePatchCount-1-j*2;                
            }
            int index = treeIds[i] * patchCountInOneTree + patchCountBelowLayersSum[lod] + belowLinesSum + patchX;
            Vector4 boundSphere = boundSphereArr[index];
            sphere.transform.localPosition = new Vector3(boundSphere.x, boundSphere.y, boundSphere.z);
            sphere.transform.localScale = Vector3.one * boundSphere.w * 2;
        }

    }
    //显示当前lod层级的所有boundSphere的函数，让球的颜色由浅到深
    public void ShowAllBoundSphereInLod(int[] treeIds, int lod)
    {
        // 先清除所有之前生成的BoundSphere
        foreach (Transform child in this.transform)
        {
            if (child.name.StartsWith("BoundSphere"))
            {
                Destroy(child.gameObject);
            }
        }

        

        for (int t = 0; t < treeIds.Length; t++)
        {
            // 为可视化效果，根据treeId随机选取一个色相，之后让亮度由低到高插值
            float hue = UnityEngine.Random.value;
            Color startColor = Color.HSVToRGB(hue, 1, 0.4f);
            Color endColor = Color.HSVToRGB(hue, 1f, 1f);

            int treeId = treeIds[t];
            int currLod_ASidePatchCount = 1 << (_terrainDataRuntime.MaxLOD - lod);
            // int patchCountInLod = currLod_ASidePatchCount * (currLod_ASidePatchCount + 1) / 2;
            int patchCountInLod = patchCountInLayer[lod];

            int patchIdx = 0;
            for (int patchY = 0; patchY < currLod_ASidePatchCount; patchY++)
            {
                int patchesXInRow = currLod_ASidePatchCount - patchY;
                for (int patchX = 0; patchX < 2 * currLod_ASidePatchCount - 1 - patchY * 2; patchX++, patchIdx++)
                {
                    // 计算颜色：由浅到深，使用补间
                    float lerpValue = (patchIdx) / (float)(patchCountInLod - 1);
                    Color patchColor = Color.Lerp(startColor, endColor, lerpValue);

                    // index的计算方式和ShowBoundSphere一致
                    int belowLinesSum = 0;
                    for (int j = 0; j < patchY; j++)
                    {
                        belowLinesSum += 2 * currLod_ASidePatchCount - 1 - j * 2;
                    }
                    int index = treeId * patchCountInOneTree + patchCountBelowLayersSum[lod] + belowLinesSum + patchX;

                    Vector4 boundSphere = boundSphereArr[index];
                    GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = $"BoundSphere_treeId_{treeId}_lod_{lod}_patch_x{patchX}_patch_y{patchY}";
                    sphere.transform.SetParent(this.transform);
                    sphere.transform.localPosition = new Vector3(boundSphere.x, boundSphere.y, boundSphere.z);
                    sphere.transform.localScale = Vector3.one * boundSphere.w * 2;

                    // 设置颜色（假设有Renderer/材质）
                    Renderer renderer = sphere.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        // 使用简单共享材质以支持颜色可视化
                        renderer.material = new Material(renderer.material);
                        renderer.material.color = patchColor;
                    }
                }
            }
        }
    }
    public void ShowAllBoundSphereByCpuInLod(int[] treeIds, int lod)
    {
        // 先清除所有之前生成的BoundSphere
        foreach (Transform child in this.transform)
        {
            if (child.name.StartsWith("BoundSphere"))
            {
                Destroy(child.gameObject);
            }
        }

        for (int t = 0; t < treeIds.Length; t++)
        {
            // 为可视化效果，根据treeId随机选取一个色相，之后让亮度由低到高插值
            float hue = UnityEngine.Random.value;
            Color startColor = Color.HSVToRGB(hue, 1, 0.4f);
            Color endColor = Color.HSVToRGB(hue, 1f, 1f);

            int treeId = treeIds[t];
            int currLod_ASidePatchCount = 1 << (_terrainDataRuntime.MaxLOD - lod);
            // int patchCountInLod = currLod_ASidePatchCount * (currLod_ASidePatchCount + 1) / 2;
            int patchCountInLod = patchCountInLayer[lod];

            int patchIdx = 0;
            for (int patchY = 0; patchY < currLod_ASidePatchCount; patchY++)
            {
                int patchesXInRow = currLod_ASidePatchCount - patchY;
                for (int patchX = 0; patchX < 2 * currLod_ASidePatchCount - 1 - patchY * 2; patchX++, patchIdx++)
                {
                    // 计算颜色：由浅到深，使用补间
                    float lerpValue = (patchIdx) / (float)(patchCountInLod - 1);
                    Color patchColor = Color.Lerp(startColor, endColor, lerpValue);

                    // index的计算方式和ShowBoundSphere一致
                    int belowLinesSum = 0;
                    for (int j = 0; j < patchY; j++)
                    {
                        belowLinesSum += 2 * currLod_ASidePatchCount - 1 - j * 2;
                    }
                    int index = treeId * patchCountInOneTree + patchCountBelowLayersSum[lod] + belowLinesSum + patchX;

                    Vector4 boundSphere = boundSphereArrByCpu[index];
                    GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = $"BoundSphereCpu_treeId_{treeId}_lod_{lod}_patch_x{patchX}_patch_y{patchY}";
                    sphere.transform.SetParent(this.transform);
                    sphere.transform.localPosition = new Vector3(boundSphere.x, boundSphere.y, boundSphere.z);
                    sphere.transform.localScale = Vector3.one * boundSphere.w * 2;

                    // 设置颜色（假设有Renderer/材质）
                    Renderer renderer = sphere.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        // 使用简单共享材质以支持颜色可视化
                        renderer.material = new Material(renderer.material);
                        renderer.material.color = patchColor;
                    }
                }
            }
        }
    
    }
    
    bool IsBoundSphereOutSidePlane(Vector4 plane,Vector3 center,float radius)
    {
        //计算球心到平面的距离,plane的法线朝向视锥外
        float dist = Vector3.Dot(center, new Vector3(plane.x, plane.y, plane.z)) + plane.w;//不需要除以一根号下A方+B方+C方，unity返回视锥平面的api保证平面法向量为单位向量
        if (dist < -radius - _BoundRedundancy) {//小于0，在平面法线朝向的那面的反面，也就是视锥外
            return true;
        }
        return false;
    }

    //使用cpu对显示BoundSphere的球进行视锥裁剪
    public void CullBoundSphere()
    {
        //获取name以BoundSphere开头的子物体
        foreach(Transform child in this.transform)
        {
            if(child.name.StartsWith("BoundSphere")){
                //计算球心到视锥平面的距离
                Vector3 sphereCenter = child.transform.localPosition;
                float sphereRadius = child.transform.localScale.x * 0.5f;
                bool shouldCull = false;
                shouldCull |= IsBoundSphereOutSidePlane(_cameraFrustumPlanesObjectSpaceV4[0], sphereCenter, sphereRadius)
                    || IsBoundSphereOutSidePlane(_cameraFrustumPlanesObjectSpaceV4[1], sphereCenter, sphereRadius)
                    || IsBoundSphereOutSidePlane(_cameraFrustumPlanesObjectSpaceV4[2], sphereCenter, sphereRadius)
                    || IsBoundSphereOutSidePlane(_cameraFrustumPlanesObjectSpaceV4[3], sphereCenter, sphereRadius)
                    || IsBoundSphereOutSidePlane(_cameraFrustumPlanesObjectSpaceV4[4], sphereCenter, sphereRadius)
                    || IsBoundSphereOutSidePlane(_cameraFrustumPlanesObjectSpaceV4[5], sphereCenter, sphereRadius);
                if(shouldCull){
                    child.gameObject.SetActive(false);
                }
                else{
                    child.gameObject.SetActive(true);
                }
            }
        }
        
    }

    //使用cpu测试，获取
    uint GetBoundSphereBufferIndex(PatchPreprocess patch)
    {
        //根据patch._PatchPos、patch._IsTopVertexUp,patch._LODLayer推导出：
        //patch_y,patch_x，进而推导出：
        //facet_patch_index，
        //最后有了treeId、lodLayer、facet_patch_index，就可以得到_BoundingSphereBuffer的index
        uint patchPos_x,patchPos_y;
        int _N_lod0_map = 1 << _terrainDataRuntime.LOD0_map_exp;
        uint n_currentLod_map = (uint)(_N_lod0_map << (int)patch._LODLayer);
        if (patch._IsTopVertexUp==1u)
        {
            patchPos_y = patch._PatchPos_W/n_currentLod_map;
            patchPos_x = patch._PatchPos_U/(n_currentLod_map)*2;
        }else
        {
            patchPos_y = (patch._PatchPos_W)/(n_currentLod_map)-1;
            patchPos_x = (patch._PatchPos_U/(n_currentLod_map))*2-1;
        }
    
        uint currLod_ASidePatchCount;uint belowLinesSum=0;
        //-----循环计算法belowLinesSum---------
        currLod_ASidePatchCount = (uint)(1 << ((_terrainDataRuntime.MaxLOD) - (int)patch._LODLayer));
        for (int i=0;i<patchPos_y;i++)
        {
            belowLinesSum+=2*currLod_ASidePatchCount-1-(uint)i*2;                
        }
        //-----循环计算法belowLinesSum结束---------
        
        //-------查表计算法算belowLinesSum----------
        // // uint belowLinesSum = patchPos_y > 0
        // //                          ? uint(_PatchCountBelowLinesSum[(patchPos_y - 1) * (_MaxLOD + 1) + patch._LODLayer])
        // //                          : (uint)0;
        // belowLinesSum = uint(_PatchCountBelowLinesSum[(patchPos_y) * (_MaxLOD + 1) + patch._LODLayer]);
        // belowLinesSum = _PatchCountBelowLinesSum[1];
        // // belowLinesSum=patchPos_y;
        //-------查表计算法算belowLinesSum结束----------

    
        uint facet_patch_index = belowLinesSum + patchPos_x;
        uint belowLayersSum;
        // for (int lod=0;lod<patch._LODLayer-1;lod++)
        // {
        //     belowLayersSum += _PatchCountInLayer[lod];
        // }
        // belowLayersSum = patch._LODLayer>0?_PatchCountBelowLayersSum[patch._LODLayer-1]:0;
        belowLayersSum = (uint)patchCountBelowLayersSum[patch._LODLayer];
        uint index = patch._treeId * (uint)patchCountInOneTree + belowLayersSum + facet_patch_index;
        // index=patch._treeId>19?1:0;
        return index;
    }

    public void ShowBoundSphereBasedOnDividedResult()
    {
        // 先清除所有之前生成的BoundSphere
        foreach (Transform child in this.transform)
        {
            if (child.name.StartsWith("BoundSphere"))
            {
                Destroy(child.gameObject);
            }
        }
        
        ComputeBuffer tempCounterBuffer = new ComputeBuffer(1,Marshal.SizeOf(typeof(int)), ComputeBufferType.IndirectArguments);
        int[] tempCounterArray = new int[1];
        //获取quadTree分割结果
        ComputeBuffer.CopyCount(_finalNodeListBuffer, tempCounterBuffer, 0);
        tempCounterBuffer.GetData(tempCounterArray);
        // Debug.Log("四叉树分割后，裁剪前patch数量："+tempCounterArray[0]);
        var quadTreeDividedPatchArr = new PatchPreprocess[tempCounterArray[0]];
        _finalNodeListBuffer.GetData(quadTreeDividedPatchArr,0,0,tempCounterArray[0]);

        foreach (var patch in quadTreeDividedPatchArr)
        {
            uint index = this.GetBoundSphereBufferIndex(patch);
            Vector4 boundSphere = boundSphereArr[index];
            
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = $"BoundSphereCpu_index_{index}";
            sphere.transform.SetParent(this.transform);
            sphere.transform.localPosition = new Vector3(boundSphere.x, boundSphere.y, boundSphere.z);
            sphere.transform.localScale = Vector3.one * boundSphere.w * 2;
            
        }
        
        
        
        tempCounterBuffer?.Dispose();
    }
    
    //------------------调试用-----------------------
    
    private void ClearBufferCounter()
    {
        _commandBuffer.SetBufferCounterValue(_maxLODNodeListBuffer, (uint)_maxLODNodeListBuffer.count);
        _commandBuffer.SetBufferCounterValue(_nodeListA, 0);
        _commandBuffer.SetBufferCounterValue(_nodeListB, 0);
        _commandBuffer.SetBufferCounterValue(_finalNodeListBuffer, 0);
        _commandBuffer.SetBufferCounterValue(_culledPatchBuffer, 0);
        _commandBuffer.SetBufferCounterValue(_lod0PatchList, 0);
    }
    
    /// <summary>
    /// 获取object space的相机的视锥平面
    /// </summary>
    /// <param name="camera"></param>
    private void UpdateCameraObjectSpaceFrustumPlanes(Camera camera){
        GeometryUtility.CalculateFrustumPlanes(camera,_cameraFrustumPlanes);
        for(var i = 0; i < _cameraFrustumPlanes.Length; i ++){
            Vector4 v4 = (Vector4)_cameraFrustumPlanes[i].normal;
            v4.w = _cameraFrustumPlanes[i].distance;
            Matrix4x4 worldToLocal = this.transform.localToWorldMatrix.transpose;
            _cameraFrustumPlanesObjectSpaceV4[i] = worldToLocal * v4;//相当于WorldToLocal矩阵的转置矩阵，对平面变换必须这么做
            // _cameraFrustumPlanesObjectSpaceV4[i] = v4;
        }
        
        _computeShader.SetVectorArray(ShaderConstants.CameraFrustumPlanes,_cameraFrustumPlanesObjectSpaceV4);
    }

    /// <summary>
    /// 地形大规模变动时，调用刷新所有地形数据
    /// 包括高度buffer，法线buffer
    /// </summary>
    public async UniTask RefreshTerrain()
    {
        //判断是否有操作正在进行，如果有，过一段时间再执行
        
        int n_map_facet = 1 << (_terrainDataRuntime.LOD0_map_exp + _terrainDataRuntime.MaxLOD);
        var size_map = n_map_facet + 1;
        Vector3[] sphereVertices = _terrainDataRuntime.UnitSphereVertices;
        float[] heights = _terrainDataRuntime.Heights;
        for (int i = 0; i < sphereVertices.Length; i++)
        {
            sphereVertices[i] *= heights[i];
        }
        // _sparsePositions = TerrainGenUtil.GetIcosphereSparseArray(sphereVertices, n_map_facet);
        TerrainGenUtil.GetIcosphereSparseArray(sphereVertices, n_map_facet, 
            reusedSparseArr:ref _sparsePositions);
        
        //更新高度buffer
        ComputeShaderUtil.CreateStructuredBuffer(ref _positionBuffer, _sparsePositions);
        //使用computeShader更新normal的buffer
        _commandBuffer.Clear();
        Vector3Int normalThreadGroupSizes = ComputeShaderUtil.GetThreadGroupSizes(_computeShader, _kernelOfCalculateNormal);
        _commandBuffer.DispatchCompute(_computeShader, _kernelOfCalculateNormal,
            Mathf.CeilToInt(size_map / (float)normalThreadGroupSizes.x),
            Mathf.CeilToInt(size_map / (float)normalThreadGroupSizes.y), 
            20);
        Graphics.ExecuteCommandBuffer(_commandBuffer);
        
        //删除所有lod0，并重新做lod0
        _lod0TerrainObjectPool.ClearAll();
        this.UpdateLOD0();
    }

    private void OnDestroy()
    {
        // _allTriangleData.Dispose();
        _positionBuffer?.Dispose();
        _normalBuffer?.Dispose();
        _boundingSphereBuffer?.Dispose();
        _unitSpherePositionsBuffer?.Dispose();
        
        _maxLODNodeListBuffer?.Dispose();
        _nodeListA?.Dispose();
        _nodeListB?.Dispose();
        _finalNodeListBuffer?.Dispose();
        _culledPatchBuffer?.Dispose();
        _lod0PatchList?.Dispose();
        
        _indirectArgsBuffer?.Dispose();
        _instancingGraphicsBuffer?.Dispose();
        _commandBuffer?.Dispose();
        
        tempCounterBuffer?.Dispose();
        
        _lod0TerrainObjectPool.ClearAll();
    }
    
    private class ShaderConstants
    {
        public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int Radius = Shader.PropertyToID("_Radius");
        public static readonly int N_lod0_map = Shader.PropertyToID("_N_lod0_map");
        public static readonly int LOD0MeshSize_delta_exp = Shader.PropertyToID("_LOD0MeshSize_delta_exp");
        public static readonly int MaxLOD = Shader.PropertyToID("_MaxLOD");
        public static readonly int PositionBuffer = Shader.PropertyToID("_PositionBuffer");
        public static readonly int NormalBuffer = Shader.PropertyToID("_NormalBuffer");
        public static readonly int UnitSpherePositionsBuffer = Shader.PropertyToID("_UnitSpherePositionsBuffer");
        public static readonly int ObjectToWorld = Shader.PropertyToID("_ObjectToWorld");
        public static readonly int PatchBuffer = Shader.PropertyToID("_patchBuffer");
     
        public static readonly int RWBoundingSphereBuffer = Shader.PropertyToID("_RWBoundingSphereBuffer");
        public static readonly int BoundingSphereBuffer = Shader.PropertyToID("_BoundingSphereBuffer");
        
        public static readonly int AppendNodeList = Shader.PropertyToID("_AppendNodeList");
        public static readonly int ConsumeNodeList = Shader.PropertyToID("_ConsumeNodeList");
        public static readonly int AppendFinalNodeList = Shader.PropertyToID("_AppendFinalNodeList");
        public static readonly int FinalNodeList =  Shader.PropertyToID("_FinalNodeList");
        public static readonly int CulledPatchList = Shader.PropertyToID("_CulledPatchList");
        public static readonly int LOD0PatchList = Shader.PropertyToID("_LOD0PatchList");
        
        //--------------computeShader元参数--------------------------
        public static readonly int NodeEvaluationC = Shader.PropertyToID("_NodeEvaluationC");
        public static readonly int BoundRedundancy =  Shader.PropertyToID("_BoundRedundancy");
        public static readonly int HizDepthBias = Shader.PropertyToID("_HizDepthBias");
        public static readonly int LodLayerThreshold = Shader.PropertyToID("_LodLayerThreshold");
        // public static readonly int MaxLOD = Shader.PropertyToID("_MaxLOD"); //也是material的参数，重复了
        public static readonly int Lod0PatchSize = Shader.PropertyToID("_Lod0PatchSize"); //lod0时patch的一条边的边长（近似）
        public static readonly int PatchCountInOneTree = Shader.PropertyToID("_PatchCountInOneTree");
        public static readonly int PatchCountAllTree = Shader.PropertyToID("_PatchCountAllTree");
        public static readonly int PatchCountInLayer = Shader.PropertyToID("_PatchCountInLayer");
        public static readonly int PatchCountBelowLayersSum = Shader.PropertyToID("_PatchCountBelowLayersSum");
        public static readonly int PatchCountBelowLinesSum = Shader.PropertyToID("_PatchCountBelowLinesSum");
        public static readonly int NormalScale = Shader.PropertyToID("_NormalScale");
        
        //----------------每帧不同的参数---------------------------
        public static readonly int PassLOD = Shader.PropertyToID("_PassLOD");
        public static readonly int CameraFrustumPlanes = Shader.PropertyToID("_CameraFrustumPlanes");
        public static readonly int CamPosOS = Shader.PropertyToID("_CamPosOS");
        
        
        //PBR参数
        public static readonly int HeightMinMax = Shader.PropertyToID("heightMinMax");
        public static readonly int OceanLevel = Shader.PropertyToID("oceanLevel");
    }
}




//保存lod0的信息的字典，唯一标记一个lod0的patch的信息是_treeId,_PatchPos_U,_PatchPos_W,_IsTopVertexUp;这样一个四维向量
public struct Vector4Int
{
    public uint treeId;
    public uint PatchPos_U;
    public uint PatchPos_W;
    public uint IsTopVertexUp;
        
    // 实现 Equals 用于值比较
    public bool Equals(Vector4Int other)
    {
        return treeId == other.treeId && 
               PatchPos_U == other.PatchPos_U && 
               PatchPos_W == other.PatchPos_W && 
               IsTopVertexUp == other.IsTopVertexUp;
    }

    // 重写 GetHashCode 以获得良好的哈希分布 (使用 FNV-like 算法)
    public override int GetHashCode()
    {
        unchecked // 允许溢出
        {
            int hash = (int)treeId;
            hash = (hash * 397) ^ (int)PatchPos_U;
            hash = (hash * 397) ^ (int)PatchPos_W;
            hash = (hash * 397) ^ (int)IsTopVertexUp;
            return hash;
        }
    }

    public static bool operator ==(Vector4Int left, Vector4Int right) => left.Equals(right);
    public static bool operator !=(Vector4Int left, Vector4Int right) => !left.Equals(right);
}
class LOD0ResourceHolder
{
    public Mesh Mesh;
    public GameObject Go;
    public float Lifetime;
}
/// <summary>
/// 保存LOD0的gameObject的mesh
/// </summary>
public class LOD0TerrainObjectPool
{
    // 对象池字典
    private Dictionary<Vector4Int, LOD0ResourceHolder> _poolDict = new Dictionary<Vector4Int, LOD0ResourceHolder>();
    
    // 用于缓存当前帧活跃的ID，解决反向查找 O(N*M) 问题
    private HashSet<Vector4Int> _activeThisFrame = new HashSet<Vector4Int>();
    
    // 对象回收延迟时间（秒）
    private readonly float _maxLifetime;
    
    // 父节点，用于场景管理
    private readonly Transform _rootTransform;

    // 委托：用于外部自定义 Mesh 和 GameObject 的生成逻辑
    public delegate GameObject CreateGameObjectDelegate(Vector4Int id, out Mesh mesh);
    private CreateGameObjectDelegate _createLogic;

    // 构造函数
    public LOD0TerrainObjectPool(float maxLifetime, Transform root, CreateGameObjectDelegate createLogic)
    {
        _maxLifetime = maxLifetime;
        _rootTransform = root;
        _createLogic = createLogic;
    }

    /// <summary>
    /// 每帧更新的主逻辑
    /// </summary>
    public void UpdatePool(Vector4Int[] lod0PatchArr)
    {
        // 1. 清空上一帧的记录，填充当前帧的活跃 ID
        _activeThisFrame.Clear();
        if (lod0PatchArr != null)
        {
            foreach (var patch in lod0PatchArr)
            {
                _activeThisFrame.Add(patch);
            }
        }

        // 2. 正向遍历：处理需要显示/创建的对象 (复杂度 O(N))
        foreach (var patchId in _activeThisFrame)
        {
            if (_poolDict.TryGetValue(patchId, out var holder))
            {
                // 对象存在：续命 + 激活
                holder.Lifetime = _maxLifetime;
                if (!holder.Go.activeSelf) holder.Go.SetActive(true);
            }
            else
            {
                // 对象不存在：创建
                CreateNewPatch(patchId);
            }
        }

        // 3. 反向遍历：处理需要隐藏/回收的对象 (复杂度 O(M))
        // 注意：遍历字典时不能修改字典，所以我们用一个临时列表记录死亡名单
        List<Vector4Int> toRemove = new List<Vector4Int>();

        foreach (var kvp in _poolDict)
        {
            var id = kvp.Key;
            var holder = kvp.Value;

            // 检查这个 ID 是否在当前帧的活跃列表中
            if (!_activeThisFrame.Contains(id)) // HashSet.Contains 是 O(1)
            {
                // 不活跃：扣血
                holder.Lifetime -= Time.deltaTime;
                holder.Go.SetActive(false);

                if (holder.Lifetime <= 0)
                {
                    toRemove.Add(id);
                }
            }
        }

        // 4. 彻底销毁超时对象
        foreach (var id in toRemove)
        {
            DestroyPatch(id);
        }
    }

    private void CreateNewPatch(Vector4Int id)
    {
        // 调用外部传入的生成逻辑
        Mesh mesh;
        GameObject go = _createLogic(id, out mesh);

        if (go.transform.parent == null)
        {
            go.transform.SetParent(_rootTransform);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
        }
            
        
        
        LOD0ResourceHolder holder = new LOD0ResourceHolder
        {
            Go = go,
            Mesh = mesh,
            Lifetime = _maxLifetime
        };

        _poolDict[id] = holder;
    }

    private void DestroyPatch(Vector4Int id)
    {
        if (_poolDict.TryGetValue(id, out var holder))
        {
            if (holder.Go != null) UnityEngine.Object.Destroy(holder.Go);
            if (holder.Mesh != null) UnityEngine.Object.Destroy(holder.Mesh);
            _poolDict.Remove(id);
        }
    }

    public void ClearAll()
    {
        foreach (var kvp in _poolDict)
        {
            if (kvp.Value.Go != null) UnityEngine.Object.Destroy(kvp.Value.Go);
            if (kvp.Value.Mesh != null) UnityEngine.Object.Destroy(kvp.Value.Mesh);
        }
        _poolDict.Clear();
        _activeThisFrame.Clear();
    }
}

