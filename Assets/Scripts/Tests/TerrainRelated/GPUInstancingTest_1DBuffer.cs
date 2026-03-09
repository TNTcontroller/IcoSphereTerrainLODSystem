using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using Unity.VisualScripting;
using UnityEngine.Rendering;
using System;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine.UIElements;

// struct patch_data_struct
// {
//     //--------树内属性
//     uint _LODLayer;//定义当前patch所处的lod层级
//     bool _IsTopVertexUp;//定义当前三角形的patch的上顶点是否朝上,1为朝上，0为朝下
//     uint2 _PatchPos; //定义当前patch的位置，用一个(u,w)表示，三角形在全局高度图坐标系中的位置
//     //-------树外属性
//     uint treeId; //第几棵四叉树，用于索引Texture2DArray，没有这个属性就无法知道自己的位置
// };
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct PatchDataStruct_1DBuffer
{
    public uint _LODLayer;
    public uint _IsTopVertexUp; //1代表朝上
    public uint _PatchPosU;         // 拆分uint2的u分量
    public uint _PatchPosW;         // 拆分uint2的w分量
    public uint treeId;
}

public class GPUInstancingTest_1DBuffer : MonoBehaviour
{
    public Color _BaseColor = Color.white;
    public float triangleSize = 2f; // 三角形边长
    [Header("分割参数")]
    public int lod0_map_exp = 3; // 高度图的一块LOD0的区域内，每条边的段数 = 2^exp（exp=3 → 8段）

    // public int lodMaxCountExpInOneFace=0; //20面体的一个面能放下的lodMax区块个数=4^lodMaxCountExpInOneFace，注意是4不是2。不需要了，这个逻辑太冗余
    [Range(0,4)]
    public int LOD0MeshSize_delta_exp = 0; // mesh的每条边的段数 = 2^exp（exp=3 → 8段），这里的exp=lod0_map_exp + LOD0MeshSize_delta_exp，当为0的时候mesh和lod0_map的分辨率相同
    public int maxLOD = 0; //最大的LOD层级，最大的lod层级所对应的N_lod就是高度图的N
    public float planetRadius=20f;

    Material mat;
    Texture2D tex;
    // private NativeArray<Vector4> triangleData;
    private NativeArray<Vector3> allTriangleData;
    // private Texture2D posTex;
    private ComputeBuffer positionBuffer;
    private ComputeBuffer normalBuffer;
    Mesh _triangleMesh;
    RenderParams renderParams;
    MaterialPropertyBlock matPropBlock;
    GraphicsBuffer commandBuffer;
    private GraphicsBuffer.IndirectDrawIndexedArgs[] commandData;
    
    private readonly int ICO_FACE_COUNT = 20;
    // Start is called before the first frame update
    void Start()
    {
        Debug.Log("sizeof(PatchDataStruct_2DBuffer)"+Marshal.SizeOf<PatchDataStruct_2DBuffer>().ToString());
        //1.初始属性设置
        var n_lod0_map = 1 << lod0_map_exp;
        var n_map_facet = 1<<(lod0_map_exp + maxLOD);
        var n_mesh = n_lod0_map * (1<<LOD0MeshSize_delta_exp);
        var size_map = n_map_facet + 1;
        
        Debug.Log("Sizeof Vector4:"+Marshal.SizeOf(typeof(Vector4)));
        // triangleData = new NativeArray<Vector4>(size_map * size_map, Allocator.Persistent);
        // Debug.Log("triangleData.Length:"+triangleData.Length);
        allTriangleData = new NativeArray<Vector3>(ICO_FACE_COUNT * size_map * size_map, Allocator.Persistent);
        Debug.Log("allTriangleData.Length:"+allTriangleData.Length);
        mat = new Material(Shader.Find("Awaken/Patch_1DBuffer"));
        
        // 2. 生成三角形Mesh
        _triangleMesh = TerrainGenUtil.CreateTriangleMesh(lod0_map_exp + LOD0MeshSize_delta_exp, triangleSize);
        if (_triangleMesh == null) return;

        //3.生成三角形的数据（）
        var _terrainDataRuntime = this.GetOrAddComponent<CelestialBodyTerrainDataRuntime>();
        _terrainDataRuntime.InitTerrainData(planetRadius, 0.2f, 1f, lod0_map_exp, maxLOD, LOD0MeshSize_delta_exp, 1, ShapeType.EarthLike);
        _terrainDataRuntime.CalculateHeights();
        Vector3[] SphereVertices = _terrainDataRuntime.UnitSphereVertices;
        // Vector3[] SphereNormals = _terrainDataRuntime.Normals;
        float[] heights = _terrainDataRuntime.Heights;
        Debug.Log("heights占用的存储空间为"+heights.Length*4+"byte");
        //对unitSphereVertices进行缩放
        for(int i=0;i<SphereVertices.Length;i++)
        {
            SphereVertices[i] *= heights[i];
        }
        // int singleTriangleVertCount = TerrainGenUtil.GetTriangleVertCountByN(1 << (lod0_map_exp + LOD0MeshSize_delta_exp));

        // //3.1 用第一个三角形的数据生成高度图，也就是[0,singleTriangleVertCount)
        // //复制数据到Vector3[]
        // Vector3[] firstTriangleVertices = new Vector3[singleTriangleVertCount];
        // Array.Copy(unitSphereVertices, 0, firstTriangleVertices, 0, singleTriangleVertCount);
        // posTex = this.CreatePositionTexture(firstTriangleVertices, n_map_facet);
        //3.1，用所有数据生成一个高度图数组Texture2DArray
        // var posTexArray = this.CreatePositionTexture2DArray(unitSphereVertices, n_map_facet, face_count);
        // Texture2D posTex = this.CreatePositionTexture(unitSphereVertices, n_map_facet, PATCH_X_STACK_COUNT, PATCH_Y_STACK_COUNT);
        //3.1，用所有数据生成一个高度缓冲ComputeBuffer
        positionBuffer = this.CreateSparseDataBuffer(SphereVertices, n_map_facet);
        // normalBuffer = this.CreateSparseDataBuffer(SphereNormals, n_map_facet);
        //4.GPU instancing相关
        //填充patch数据
        int maxDiverseCount = ICO_FACE_COUNT*(1 << maxLOD)*(1 << maxLOD);//可能细分的最大patch数量
        ComputeBuffer patchBuffer = new ComputeBuffer(maxDiverseCount, Marshal.SizeOf(typeof(PatchDataStruct_1DBuffer)));
        PatchDataStruct_1DBuffer[] patchData = new PatchDataStruct_1DBuffer[maxDiverseCount];
        List<PatchDataStruct_1DBuffer> segmentConsumeList = new List<PatchDataStruct_1DBuffer>();//用于存储细分的根节点
        List<PatchDataStruct_1DBuffer> segmentResultList = new List<PatchDataStruct_1DBuffer>();
        List<PatchDataStruct_1DBuffer> finalResultList = new List<PatchDataStruct_1DBuffer>();
        // segmentConsumeList.Add(new PatchDataStruct_1DBuffer{
        //     _LODLayer = (uint)maxLOD,
        //     _IsTopVertexUp = 1,
        //     _PatchPosU = 0,
        //     _PatchPosW = 0,
        //     treeId=0,
        // });
        for (int i = 0; i < ICO_FACE_COUNT; i++)
        {
            segmentConsumeList.Add(new PatchDataStruct_1DBuffer{
                _LODLayer = (uint)maxLOD,
                _IsTopVertexUp = 1,
                _PatchPosU = 0,
                _PatchPosW = 0,
                treeId = (uint)i,
            });
        }
        int currLod = maxLOD;
        //先尝试用cpu细分
        while(currLod>0) 
        {
            for(int i=0; i<segmentConsumeList.Count; i++)
            {
                PatchDataStruct_1DBuffer segment = segmentConsumeList[i];
                //评价函数，判断是否需要细分，此时测试，默认为true
                if(true){//需要细分
                    int childTriN = n_map_facet >> (maxLOD-(int)(segment._LODLayer)+1);
                    PatchDataStruct_1DBuffer child0,child1,child2,child3;

                    //子节点0、子节点1、子节点2、子节点3分别是父节点的U子三角形、V子三角形、W子三角形、中心子三角形，U、V、W方向和父节点相同，中心子三角形与父节点方向相反
                    child0 = new PatchDataStruct_1DBuffer{//U子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp,
                        _PatchPosU = segment._PatchPosU + (uint)(segment._IsTopVertexUp == 1u ? childTriN : (-childTriN)),
                        _PatchPosW = segment._PatchPosW,
                        treeId = segment.treeId,
                    };
                    child1 = new PatchDataStruct_1DBuffer{//V子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp,
                        _PatchPosU = segment._PatchPosU,
                        _PatchPosW = segment._PatchPosW,
                        treeId = segment.treeId,
                    };
                    child2 = new PatchDataStruct_1DBuffer{//W子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp,
                        _PatchPosU = segment._PatchPosU,
                        _PatchPosW = segment._PatchPosW + (uint)(segment._IsTopVertexUp == 1u ? childTriN : (-childTriN)),
                        treeId = segment.treeId,
                    };
                    child3 = new PatchDataStruct_1DBuffer{//中心子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp==1u?0u:1u,
                        _PatchPosU = segment._PatchPosU + (uint)(segment._IsTopVertexUp == 1u ? childTriN : (-childTriN)),
                        _PatchPosW = segment._PatchPosW + (uint)(segment._IsTopVertexUp == 1u ? childTriN : (-childTriN)),
                        treeId = segment.treeId,
                    };     
                    
                    
                    segmentResultList.Add(child0);
                    segmentResultList.Add(child1);
                    segmentResultList.Add(child2);
                    segmentResultList.Add(child3);
                }else{//不需要细分
                    finalResultList.Add(segment);
                }
            }

            //清空consumeList
            segmentConsumeList.Clear();
            //交换consumeList和resultList
            (segmentConsumeList,segmentResultList) = (segmentResultList,segmentConsumeList);

            currLod--;
        }
        //consumeList剩下的加入finalResultList
        finalResultList.AddRange(segmentConsumeList);
        //复制finalResultList到patchData
        finalResultList.CopyTo(patchData);
        patchBuffer.SetData(patchData);
        
        
        // MaterialPropertyBlock matPropBlock = new MaterialPropertyBlock();
        // matPropBlock.SetTexture("_PositionTexArray", posTexArray);
        //(1)所有实例相同，不变的属性
        mat.SetColor(Shader.PropertyToID("_BaseColor"), _BaseColor);
        mat.SetFloat(Shader.PropertyToID("_Radius"), planetRadius);//这个参数不直接用来控制网格位置，只是用于着色辅助计算
        mat.SetInteger(Shader.PropertyToID("_N_lod0_map"), n_lod0_map);
        mat.SetInteger(Shader.PropertyToID("_LOD0MeshSize_delta_exp"), LOD0MeshSize_delta_exp);
        mat.SetInteger(Shader.PropertyToID("_MaxLOD"), maxLOD);
        //(2)所有实例相同，经常变的属性
        mat.SetMatrix(Shader.PropertyToID("_ObjectToWorld"), this.transform.localToWorldMatrix);
        //（3）一个lodMax块三角形内共享，但20个面不同的属性
        mat.SetBuffer(Shader.PropertyToID("_VertexBuffer"), positionBuffer);
        // mat.SetBuffer(Shader.PropertyToID("_NormalBuffer"), normalBuffer);
        //(4）所有实例不同的属性
        mat.SetBuffer(Shader.PropertyToID("_patchBuffer"), patchBuffer);
        
        commandBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
        commandData = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        commandData[0].indexCountPerInstance = _triangleMesh.GetIndexCount(0);
        commandData[0].instanceCount = (uint)(finalResultList.Count);Debug.Log("待设置实例数量：" + (uint)finalResultList.Count);Debug.Log("结构体赋值后：" + commandData[0].instanceCount);
        // commandData[0].instanceCount = 1;
        commandBuffer.SetData(commandData);
        
        renderParams = new RenderParams(mat); //新建这个struct必须传入mat，经测试不传入的话instancing会失败
        // renderParams.camera = Camera.main;
        renderParams.camera = SceneView.lastActiveSceneView.camera;
        renderParams.shadowCastingMode = ShadowCastingMode.On;
        renderParams.worldBounds = new Bounds(Vector3.zero, 10000*Vector3.one);
        renderParams.receiveShadows = true;
        // renderParams.material = mat; //这个似乎不起作用
        // renderParams.camera = Camera.main;
        // renderParams.matProps = matPropBlock;

    }



    // Update is called once per frame
    void Update()
    {
        mat.SetMatrix(Shader.PropertyToID("_ObjectToWorld"), this.transform.localToWorldMatrix);
        Graphics.RenderMeshIndirect(renderParams, _triangleMesh, commandBuffer, 1);
        
    }


    /// <summary>
    /// 根据x/y方向堆叠的数量来创建贴图
    /// </summary>
    /// <param name="vertices"></param>
    /// <param name="n"></param>
    /// <param name="xStackCount"></param>
    /// <param name="yStackCount"></param>
    /// <returns></returns>
    // Texture2D CreatePositionTexture(
    //         Vector3[] vertices,
    //         int n, int xStackCount, int yStackCount
    //     )
    // {
    //     int sizeOfFacet = n + 1;

    //     Texture2D newTex = new Texture2D(
    //         sizeOfFacet * xStackCount,
    //         sizeOfFacet * yStackCount,
    //         TextureFormat.RGBAFloat,
    //         false,
    //         true // linear
    //     );

    //     newTex.wrapMode = TextureWrapMode.Clamp; //uv、采样超出范围则截断，采样到边缘像素
    //     newTex.filterMode = FilterMode.Point; // 非常重要,防止插值，blocky up close意思是近距离看一块一块的

    //     // Color[] pixels = new Color[sizeOfFacet * sizeOfFacet];
    //     //
    //     // // 初始化为 0（未使用区域）
    //     // for (int i = 0; i < pixels.Length; i++)
    //     //     pixels[i] = Color.clear;

    //     for (int y = 0; y < yStackCount; y++)
    //     {
    //         for (int x = 0; x < xStackCount; x++)
    //         {
    //             int faceId = x + y * xStackCount;
    //             for (int w = 0; w <= n; w++)
    //             {
    //                 for (int u = 0; u <= n - w; u++)
    //                 {
    //                     var vertCountPerLodMax = TerrainGenUtil.GetTriangleVertCountByN(n);
    //                     Vector3 pos = vertices[faceId * vertCountPerLodMax + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, n - u - w, w, n)];

    //                     int y_global = w + y*sizeOfFacet;
    //                     int x_global = u + x*sizeOfFacet;
    //                     int id_global = y_global * xStackCount * sizeOfFacet + x_global;
    //                     allTriangleData[id_global] = new Vector4(
    //                         pos.x,
    //                         pos.y,
    //                         pos.z,
    //                         1.0f
    //                     );
    //                 }
    //             }
    //         }
    //     }
        

    //     // tex.SetPixels(pixels);
    //     // tex.Apply(false, true);
    //     newTex.SetPixelData(allTriangleData, 0);
    //     newTex.Apply(false, false);

    //     return newTex;


    //     // Texture2DArray test = new Texture2DArray(,);
    //     // test.SetPixelData();
    // }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="vertices">所有顶点位置数据</param>
    /// <param name="n">一个lodMax块的全局n</param>
    /// <param name="faceCount">lodMax块的数量</param>
    /// <returns></returns>
    // Texture2DArray CreatePositionTexture2DArray(
    //     Vector3[] vertices,
    //     int n, int faceCount
    // )
    // {
    //     int size = n + 1;

    //     Texture2DArray texArray = new Texture2DArray(
    //         size, size, faceCount, TextureFormat.RGBAFloat, false, true
    //     );

    //     texArray.wrapMode = TextureWrapMode.Clamp; //uv、采样超出范围则截断，采样到边缘像素
    //     texArray.filterMode = FilterMode.Point; // 非常重要,防止插值，blocky up close意思是近距离看一块一块的
        
    //     var vertCountPerLodMax = TerrainGenUtil.GetTriangleVertCountByN(n);
    //     for (int faceId = 0; faceId < faceCount; faceId++)
    //     {
    //         for (int w = 0; w <= n; w++)
    //         {
    //             for (int u = 0; u <= n - w; u++)
    //             {
    //                 Vector3 pos = vertices[faceId * vertCountPerLodMax + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, n - u - w, w, n)];

    //                 triangleData[w * size + u] = new Vector4(
    //                     pos.x,
    //                     pos.y,
    //                     pos.z,
    //                     1.0f
    //                 );
    //             }
    //         }
            
    //         texArray.SetPixelData(triangleData, 0, faceId);
    //     }

    //     return texArray;
    // }


    ComputeBuffer CreateSparseDataBuffer(Vector3[] vertices,
        int n)
    {
        int size = n + 1;

        ComputeBuffer newBuffer = new ComputeBuffer(ICO_FACE_COUNT * size * size, Marshal.SizeOf(typeof(Vector3)));
        var vertCountPerLodMax = TerrainGenUtil.GetTriangleVertCountByN(n);
        for (int faceId = 0; faceId < ICO_FACE_COUNT; faceId++)
        {
            for (int w = 0; w <= n; w++)
            {
                for (int u = 0; u <= n - w; u++)
                {
                    Vector3 data = vertices[faceId * vertCountPerLodMax + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, n - u - w, w, n)];

                    allTriangleData[faceId * size * size + w * size + u] = data;
                }
            }
            
        }
        //复制allTriangleData到newBuffer
        newBuffer.SetData(allTriangleData);
        return newBuffer;
    }
    
    private void OnDestroy()
    {
        allTriangleData.Dispose();
        commandBuffer?.Dispose();
        positionBuffer?.Dispose();
    }
}
