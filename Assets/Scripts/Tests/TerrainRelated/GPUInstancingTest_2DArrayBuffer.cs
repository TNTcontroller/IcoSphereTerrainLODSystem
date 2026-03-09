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
public struct PatchDataStruct_2DArray
{
    public uint _LODLayer;
    public uint _IsTopVertexUp; //1代表朝上
    public uint _PatchPosU;         // 拆分uint2的u分量
    public uint _PatchPosW;         // 拆分uint2的w分量
    public uint treeId;
}

public class GPUInstancingTest_2DArrayBuffer : MonoBehaviour
{
    public float triangleSize = 2f; // 三角形边长
    [Header("分割参数")]
    public int lod0_map_exp = 3; // 高度图的一块LOD0的区域内，每条边的段数 = 2^exp（exp=3 → 8段）

    // public int lodMaxCountExpInOneFace=0; //20面体的一个面能放下的lodMax区块个数=4^lodMaxCountExpInOneFace，注意是4不是2。不需要了，这个逻辑太冗余
    [Range(0,4)]
    public int LOD0MeshSize_delta_exp = 0; // mesh的每条边的段数 = 2^exp（exp=3 → 8段），这里的exp=lod0_map_exp + LOD0MeshSize_delta_exp，当为0的时候mesh和lod0_map的分辨率相同
    public int maxLOD = 0; //最大的LOD层级，最大的lod层级所对应的N_lod就是高度图的N
        
    private Material mat;
    private NativeArray<Vector4> triangleData;
    // private Texture2D posTex;
    private Texture2DArray posTexArray;
    // public Texture2D visualizeTex;
    private Mesh _triangleMesh;
    private RenderParams renderParams;
    private MaterialPropertyBlock matPropBlock;
    private GraphicsBuffer commandBuffer;
    private GraphicsBuffer.IndirectDrawIndexedArgs[] commandData;
    
    // Start is called before the first frame update
    void Start()
    {
        Debug.Log("sizeof(PatchDataStruct)"+Marshal.SizeOf<PatchDataStruct_2DArray>().ToString());
        //初始属性设置
        var n_lod0_map = 1 << lod0_map_exp;
        var n_map_global = 1<<(lod0_map_exp + maxLOD);
        var n_mesh = n_lod0_map * (1<<LOD0MeshSize_delta_exp);
        var size_map = n_map_global + 1;
        // int face_count = 20 * (1 << (lodMaxCountExpInOneFace))*(1 << (lodMaxCountExpInOneFace));//20面体球总共有多少个lodMax的块
        int face_count = 20;
        Debug.Log(Marshal.SizeOf(typeof(Vector4)));
        triangleData = new NativeArray<Vector4>(size_map * size_map, Allocator.Persistent); 
        Debug.Log(triangleData.Length);
        mat = new Material(Shader.Find("Awaken/Patch_2DArrayBuffer"));
        
        // 2. 生成三角形Mesh
        _triangleMesh = TerrainGenUtil.CreateTriangleMesh(lod0_map_exp + LOD0MeshSize_delta_exp, triangleSize);
        if (_triangleMesh == null) return;

        //3.生成三角形的数据（）
        var _terrainDataRuntime = this.GetOrAddComponent<CelestialBodyTerrainDataRuntime>();
        _terrainDataRuntime.InitTerrainData(5f, 1f, 1f, lod0_map_exp, maxLOD, LOD0MeshSize_delta_exp, 0, ShapeType.EarthLike);
        _terrainDataRuntime.CalculateHeights();
        Vector3[] unitSphereVertices = _terrainDataRuntime.UnitSphereVertices;
        int singleTriangleVertCount = TerrainGenUtil.GetTriangleVertCountByN(1 << (lod0_map_exp + LOD0MeshSize_delta_exp));

        // //3.1 用第一个三角形的数据生成高度图，也就是[0,singleTriangleVertCount)
        // //复制数据到Vector3[]
        // Vector3[] firstTriangleVertices = new Vector3[singleTriangleVertCount];
        // Array.Copy(unitSphereVertices, 0, firstTriangleVertices, 0, singleTriangleVertCount);
        // posTex = this.CreatePositionTexture(firstTriangleVertices, n_map_global);
        //3.1，用所有数据生成一个高度图数组Texture2DArray
        posTexArray = this.CreatePositionTexture2DArray(unitSphereVertices, n_map_global, face_count);
        // visualizeTex = new Texture2D(size_map, size_map, TextureFormat.RGBAFloat, false, true);
        // Graphics.CopyTexture(posTexArray, 0, 0, visualizeTex, 0,0);

        //4.GPU instancing相关
        //填充patch数据
        int maxDiverseCount = face_count*(1 << maxLOD)*(1 << maxLOD);//可能细分的最大patch数量
        ComputeBuffer patchBuffer = new ComputeBuffer(maxDiverseCount, Marshal.SizeOf(typeof(PatchDataStruct_2DArray)));
        PatchDataStruct_2DArray[] patchData = new PatchDataStruct_2DArray[maxDiverseCount];
        List<PatchDataStruct_2DArray> segmentConsumeList = new List<PatchDataStruct_2DArray>();//用于存储细分的根节点
        List<PatchDataStruct_2DArray> segmentResultList = new List<PatchDataStruct_2DArray>();
        List<PatchDataStruct_2DArray> finalResultList = new List<PatchDataStruct_2DArray>();
        segmentConsumeList.Add(new PatchDataStruct_2DArray{
            _LODLayer = (uint)maxLOD,
            _IsTopVertexUp = 1,
            _PatchPosU = 0,
            _PatchPosW = 0,
            treeId = 0,
        });
        int currLod = maxLOD;
        //先尝试用cpu细分
        while(currLod>0) 
        {
            for(int i=0; i<segmentConsumeList.Count; i++)
            {
                PatchDataStruct_2DArray segment = segmentConsumeList[i];
                //评价函数，判断是否需要细分，此时测试，默认为true
                if(true){//需要细分
                    uint childTriN = (uint)n_map_global >> (maxLOD-(int)(segment._LODLayer)+1);
                    //子节点0、子节点1、子节点2、子节点3分别是父节点的U子三角形、V子三角形、W子三角形、中心子三角形，U、V、W方向和父节点相同，中心子三角形与父节点方向相反
                    PatchDataStruct_2DArray child0 = new PatchDataStruct_2DArray{//U子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp,
                        _PatchPosU = segment._PatchPosU + childTriN,
                        _PatchPosW = segment._PatchPosW,
                        treeId = segment.treeId,
                    };
                    PatchDataStruct_2DArray child1 = new PatchDataStruct_2DArray{//V子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp,
                        _PatchPosU = segment._PatchPosU,
                        _PatchPosW = segment._PatchPosW,
                        treeId = segment.treeId,
                    };
                    PatchDataStruct_2DArray child2 = new PatchDataStruct_2DArray{//W子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp,
                        _PatchPosU = segment._PatchPosU,
                        _PatchPosW = segment._PatchPosW + childTriN,
                        treeId = segment.treeId,
                    };
                    PatchDataStruct_2DArray child3 = new PatchDataStruct_2DArray{//中心子三角形
                        _LODLayer = segment._LODLayer - 1,
                        _IsTopVertexUp = segment._IsTopVertexUp==1?0u:1u,
                        _PatchPosU = segment._PatchPosU + childTriN,
                        _PatchPosW = segment._PatchPosW + childTriN,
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
        
        //(2)所有实例相同，经常变的属性
        mat.SetInteger(Shader.PropertyToID("_N_lod0_map"), n_lod0_map);
        mat.SetInteger("_LOD0MeshSize_delta_exp", LOD0MeshSize_delta_exp);
        mat.SetInteger("_MaxLOD", maxLOD);
        //（3）一个lodMax块三角形内共享，但20个面不同的属性
        mat.SetTexture("_PositionTexArray", posTexArray);
        //(4）所有实例不同的属性
        mat.SetBuffer("_patchBuffer", patchBuffer);
        
        commandBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
        commandData = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
        commandData[0].indexCountPerInstance = _triangleMesh.GetIndexCount(0);
        commandData[0].instanceCount = (uint)(finalResultList.Count);Debug.Log("待设置实例数量：" + (uint)finalResultList.Count);Debug.Log("结构体赋值后：" + commandData[0].instanceCount);
        commandBuffer.SetData(commandData);
        
        renderParams = new RenderParams(mat);
        renderParams.camera = Camera.main;
        renderParams.shadowCastingMode = ShadowCastingMode.On;
        renderParams.worldBounds = new Bounds(Vector3.zero, 10000*Vector3.one);
        renderParams.receiveShadows = true;
        renderParams.material = mat;
        renderParams.camera = SceneView.lastActiveSceneView.camera;
        // renderParams.camera = Camera.main;
        // renderParams.matProps = matPropBlock;

    }



    // Update is called once per frame
    void Update()
    {
        
        Graphics.RenderMeshIndirect(renderParams, _triangleMesh, commandBuffer, 1);
        
    }


    Texture2D CreatePositionTexture(
            Vector3[] vertices,
            int n
        )
    {
        int size = n + 1;

        Texture2D newTex = new Texture2D(
            size,
            size,
            TextureFormat.RGBAFloat,
            false,
            true // linear
        );

        newTex.wrapMode = TextureWrapMode.Clamp; //uv、采样超出范围则截断，采样到边缘像素
        newTex.filterMode = FilterMode.Point; // 非常重要,防止插值，blocky up close意思是近距离看一块一块的

        Color[] pixels = new Color[size * size];

        // 初始化为 0（未使用区域）
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;

        for (int w = 0; w <= n; w++)
        {
            for (int u = 0; u <= n - w; u++)
            {
                Vector3 pos = vertices[TerrainGenUtil.IntCentroidCoordTo1DIdx(u, n - u - w, w, n)];

                triangleData[w * size + u] = new Vector4(
                    pos.x,
                    pos.y,
                    pos.z,
                    1.0f
                );
            }
        }

        // tex.SetPixels(pixels);
        // tex.Apply(false, true);
        newTex.SetPixelData(triangleData, 0);
        newTex.Apply(false, false);

        return newTex;


        // Texture2DArray test = new Texture2DArray(,);
        // test.SetPixelData();
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="vertices">所有顶点位置数据</param>
    /// <param name="n">一个lodMax块的全局n</param>
    /// <param name="faceCount">lodMax块的数量</param>
    /// <returns></returns>
    Texture2DArray CreatePositionTexture2DArray(
        Vector3[] vertices,
        int n, int faceCount
    )
    {
        int size = n + 1;

        Texture2DArray texArray = new Texture2DArray(
            size, size, faceCount, TextureFormat.RGBAFloat, false, true
        );

        texArray.wrapMode = TextureWrapMode.Clamp; //uv、采样超出范围则截断，采样到边缘像素
        texArray.filterMode = FilterMode.Point; // 非常重要,防止插值，blocky up close意思是近距离看一块一块的
        
        var vertCountPerLodMax = TerrainGenUtil.GetTriangleVertCountByN(n);
        for (int faceId = 0; faceId < faceCount; faceId++)
        {
            for (int w = 0; w <= n; w++)
            {
                for (int u = 0; u <= n - w; u++)
                {
                    Vector3 pos = vertices[faceId * vertCountPerLodMax + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, n - u - w, w, n)];

                    triangleData[w * size + u] = new Vector4(
                        pos.x,
                        pos.y,
                        pos.z,
                        1.0f
                    );
                }
            }
            
            texArray.SetPixelData(triangleData, 0, faceId);
        }

        return texArray;
    }
    
    private void OnDestroy()
    {
        triangleData.Dispose();
        commandBuffer.Dispose();
        
    }
}
