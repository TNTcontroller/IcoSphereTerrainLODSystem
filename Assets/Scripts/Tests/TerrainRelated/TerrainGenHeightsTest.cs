using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class TerrainGenHeightsTest : MonoBehaviour
{
    public float radius = 3f;
    public ShapeType shapeType;
    
    #region 20面体的每个面的采样点是否绘制
    public bool drawGizmos = true;
    public bool[] faceBool = new bool[20];
    public bool sphereOrIcosahedron = true;
    #endregion
    
    private CelestialBodyTerrainDataRuntime _terrainDataRuntime;

    public int resolution_exp=4;


    private float[] _heightsCache;
    float maxHeight = float.MinValue;
    float minHeight = float.MaxValue;
    void Start()
    {

        
        // //---------测试TriVertIdxToIntCentroidCoord是否正确------------
        // int n = 20;
        // int maxIdx = TerrainGenUtil.GetMaxIdxByN(n);
        // Debug.Log("maxIdx=" + maxIdx);
        // for (int idx = 0; idx <= maxIdx; idx++)
        // {
        //     Debug.Log("idx=" + idx);
        //     (int, int, int) coord = TerrainGenUtil.TriVertIdxToIntCentroidCoord(idx, n);
        //     Debug.Log("coord=" + coord);
        //     Debug.Assert(coord.Item1 + coord.Item2 + coord.Item3 == n, "u + v + w 必须等于 n");
        //     Debug.Assert(coord.Item1 >= 0 && coord.Item1 <= n, "u 必须在 [0, n] 范围内，u=" + coord.Item1);
        //     Debug.Assert(coord.Item2 >= 0 && coord.Item2 <= n, "v 必须在 [0, n] 范围内，v=" + coord.Item2);
        //     Debug.Assert(coord.Item3 >= 0 && coord.Item3 <= n, "w 必须在 [0, n] 范围内，w=" + coord.Item3);

        //     //检查IntCentroidCoordTo1DIdx是否正确
        //     Debug.Assert(TerrainGenUtil.IntCentroidCoordTo1DIdx(coord.Item1, coord.Item2, coord.Item3, n) == idx, "IntCentroidCoordTo1DIdx 必须正确");
        // }
        
        //尝试读取保存的地形数据，可能会有多个星球的地形数据
        var terrainSaveData = SaveService.Load("myFirstCelestialBody");
        if (terrainSaveData == null)
        {//没有保存的数据，则新创建个地形数据容器
            //初始化地形数据容器
            // terrainDataRuntime = new CelestialBodyTerrainDataRuntime(resolution_exp, ShapeType.MoonLike);
            _terrainDataRuntime = this.GetOrAddComponent<CelestialBodyTerrainDataRuntime>();
            _terrainDataRuntime.InitTerrainData(radius, 1f, 1f, resolution_exp,0,0, 0,shapeType);
            
            // ComputeShaderUtil.CreateStructuredBuffer(,unitSphereVertices);
            //调用 _terrainRuntime.shapeRuntime.CalculateHeights计算高度
            GenerateHeightMap();

            //
        }
        else
        {//读取本地保存的地形数据
            // terrainDataRuntime = new CelestialBodyTerrainDataRuntime(terrainSaveData);
        }


    }


    [ContextMenu("ReGenerate HeightMap")]
    void GenerateHeightMap()
    {
        _terrainDataRuntime.CalculateHeights();
        //遍历_terrainRuntime.Heights找到最大最小并打印
        _heightsCache = _terrainDataRuntime.Heights;
        for (int i = 0; i < _heightsCache.Length; i++)
        {
            maxHeight = Mathf.Max(maxHeight, _heightsCache[i]);
            minHeight = Mathf.Min(minHeight, _heightsCache[i]);
        }
        Debug.Log("maxHeight=" + maxHeight);
        Debug.Log("minHeight=" + minHeight);
    }
    
    [HideInInspector]
    public bool RegenerateHeight;
    void Update()
    {
        if (RegenerateHeight)
        {
            Debug.Log("RegenerateHeight");
            RegenerateHeight = false;
            GenerateHeightMap();
        }
        
        //给LOD系统传入当前相机的位置，更新地形
        var camPos = UnityEditor.SceneView.lastActiveSceneView.camera.transform.position;
        // var camPos = Camera.main.transform.position;
    }

    void OnDrawGizmos()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (!drawGizmos)
        {
            return;
        }
        
        // //--------------绘制20面体的每个顶点，检查位置是否正确，根据自身物体的坐标系-------------------
        // Gizmos.color = Color.red;
        // 
        // for (int i = 0; i < TerrainGenUtil.NormalizedIcosahedronVerts.Length; i++)
        // {
        //     Gizmos.DrawSphere(transform.TransformPoint(TerrainGenUtil.NormalizedIcosahedronVerts[i] * radius), 0.1f);
        // }

        // //----------------绘制20面体的每一个面的采样点，每个面采用不同的颜色--------------------
        // int n = 20;//20面体的每个三角形的一条边被分割成几份
        // //获取主相机的方向，只绘制朝向摄像机的面
        // // var camDir = Camera.main.transform.forward;
        // var camPos = UnityEditor.SceneView.lastActiveSceneView.camera.transform.position;
        // // var camDir = UnityEditor.SceneView.lastActiveSceneView.camera.transform.forward;
        // Vector3 camDir;
        // for (int i = 0; i < 20; i++)
        // {
        //     if (!faceBool[i])
        //     {
        //         continue;
        //     }
        //     Gizmos.color = Color.HSVToRGB(i / 20f, 1, 1);
        //     for (int w = 0; w <= n; w++)
        //     {
        //         for (int u = 0; u <= n - w; u++)
        //         {
        //             int v = n - w - u;
        //             Vector3 pos;
        //             if (!sphereOrIcosahedron)
        //             {
        //                 // 20面体
        //                 pos = transform.TransformPoint(radius * TerrainGenUtil.GetNormalizedIcosahedronVertByIntCentroidCoord(i, u, v, w, n));
        //             }
        //             else
        //             {
        //                 // 20面体球
        //                 pos = transform.TransformPoint(radius * TerrainGenUtil.GetNormalizedIcosphereVertByIntCentroidCoord(i, u, v, w, n));
        //             }
        //             camDir = (pos - camPos).normalized;
        //             if (Vector3.Dot(camDir, pos) < 0)
        //             {
        //                 Gizmos.DrawSphere(
        //                     pos,
        //                    0.1f
        //                 );
        //             }
        //
        //         }
        //     }
        // }

        //----------------从数据容器中读取数据，绘制出点，检查是否正确生成高度--------------------
        // Gizmos.color = Color.green;
        var camPos = UnityEditor.SceneView.lastActiveSceneView.camera.transform.position;
        Vector3[] unitSphereVertices = _terrainDataRuntime.UnitSphereVertices;
        
        for (int i = 0; i < unitSphereVertices.Length; i++)
        {
            Vector3 pos = transform.TransformPoint((unitSphereVertices[i].normalized * _heightsCache[i]));
            var camDir = (pos - camPos).normalized;
            if (Vector3.Dot(camDir, pos) > 0)
            {
                continue;
            }
            //最大高度为白色，高度为1则为绿色，最小高度为蓝色，做插值得到画的球的颜色
            Color color;
            if(_heightsCache[i]>1){
                color = Color.Lerp(Color.green, Color.white, (_heightsCache[i] - minHeight) / (maxHeight - 1));
            }else{
                color = Color.Lerp(Color.blue, Color.green, (_heightsCache[i] - minHeight) / (1-minHeight));
            }
        
            Gizmos.color = color;
            // pos = transform.TransformPoint(pos);
            Gizmos.DrawSphere(
                pos,
                0.1f
            );
        }

    }
}
