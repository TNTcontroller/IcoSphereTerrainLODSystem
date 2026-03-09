using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class TerrainGenUtil
{
    private readonly static double goldenRatio = 1.618033988749895;
    public readonly static float goldenRatioFloat = (float)goldenRatio;

    public readonly static Vector3[] IcosahedronVerts = new Vector3[] {
        //x=0平面上的辅助长方形的4个顶点
        new Vector3(0, goldenRatioFloat, 1), //v0
        new Vector3(0, -goldenRatioFloat, 1),
        new Vector3(0, -goldenRatioFloat, -1),
        new Vector3(0, goldenRatioFloat, -1),
        //y=0平面上的辅助长方形的4个顶点
        new Vector3(1, 0, goldenRatioFloat), //v4
        new Vector3(1, 0, -goldenRatioFloat),
        new Vector3(-1, 0, -goldenRatioFloat),
        new Vector3(-1, 0, goldenRatioFloat),
        //z=0平面上的辅助长方形的4个顶点
        new Vector3(goldenRatioFloat, 1, 0), //v8
        new Vector3(-goldenRatioFloat, 1, 0),
        new Vector3(-goldenRatioFloat, -1, 0),
        new Vector3(goldenRatioFloat, -1, 0), //v11
    };

    public readonly static int[] IcosahedronTriangles = new int[] {
        //以下三角形统一按照从20面体外部看是顺时针的顺序排列，尽量参考下图
        //     W
        //    / \
        //   /   \
        //  /     \
        // /V______U\
        //以1个辅助长方形的短边和另一个辅助长方形的顶点构成的三角形（12个）
        //x=0四个
        //短边在+y方向, 顶点+x方向
        3, 0, 8,
        //短边在+y方向, 顶点-x方向
        0, 3, 9,
        //短边在-y方向, 顶点+x方向
        1, 2, 11,
        //短边在-y方向, 顶点-x方向
        2, 1, 10,
        //y=0四个
        //短边在+z方向，顶点+y方向
        7, 4, 0,
        //短边在+z方向，顶点-y方向
        4, 7, 1,
        //短边在-z方向，顶点+y方向
        5, 6 ,3,
        //短边在-z方向，顶点-y方向
        6, 5, 2,
        //z=0四个
        //短边在+x方向，顶点+z方向
        4, 11, 8,
        //短边在+x方向，顶点-z方向
        11, 5, 8,
        //短边在-x方向，顶点+z方向
        10, 7, 9,
        //短边在-x方向，顶点-z方向
        6, 10, 9,

        //以三个辅助长方形的顶点构成的三角形（8个）
        //+x+y+z
        4, 8, 0,
        //-x+y+z
        9, 7, 0,
        //-x+y-z
        6, 9, 3,
        //+x+y-z
        8, 5, 3,
        //+x-y+z
        1, 11, 4,
        //-x-y+z
        10, 1, 7,
        //-x-y-z
        2, 10, 6,
        //+x-y-z
        11, 2, 5
    };




    public static Vector3[] NormalizedIcosahedronVerts = Vector3BatchNormalize(IcosahedronVerts);

    /// <summary>
    /// 通过整数重心坐标获取归一化20面体（中心到12个顶点的距离为1）的顶点位置
    /// </summary>
    /// <param name="u"></param>
    /// <param name="v"></param>
    /// <param name="w"></param>
    /// <param name="n">这个20面体的三角形的边被细分为n段</param>
    /// <returns></returns>
    public static Vector3 GetNormalizedIcosahedronVertByIntCentroidCoord(int triangleIdx, int u, int v, int w, int n)
    {
        Debug.Assert(triangleIdx >= 0 && triangleIdx < 20, "triangleIdx 必须在 [0, 20) 范围内");
        Debug.Assert(u + v + w == n, "u + v + w 必须等于 n");
        int vertexUIdx = IcosahedronTriangles[triangleIdx * 3];
        int vertexVIdx = IcosahedronTriangles[triangleIdx * 3 + 1];
        int vertexWIdx = IcosahedronTriangles[triangleIdx * 3 + 2];
        return (NormalizedIcosahedronVerts[vertexUIdx] * u + NormalizedIcosahedronVerts[vertexVIdx] * v + NormalizedIcosahedronVerts[vertexWIdx] * w) / n;
    }

    public static Vector3 GetNormalizedIcosphereVertByIntCentroidCoord(int triangleIdx, int u, int v, int w, int n)
    {
        return GetNormalizedIcosahedronVertByIntCentroidCoord(triangleIdx, u, v, w, n).normalized;
    }

    static Vector3[] Vector3BatchNormalize(Vector3[] verts)
    {
        Vector3[] normalizedVerts = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            normalizedVerts[i] = verts[i].normalized;
        }
        return normalizedVerts;
    }

    /// <summary>
    /// 计算三角形前w行总共的顶点数量
    /// </summary>
    /// <param name="w"></param>
    /// <param name="n"></param>
    /// <returns></returns>
    static int Sum_Of_W_Row(int w, int n)
    {
        Debug.Assert(w >= 0 && w <= n+1, "w 必须在 [0, n+1] 范围内");
        return (w * (2 * n - w + 3)) / 2;
    }

    /// <summary>
    /// 计算三角形第w行的顶点数量
    /// </summary>
    /// <param name="w"></param>
    /// <param name="n"></param>
    /// <returns></returns>
    static int SumOfCurrentRow(int w, int n)
    {
        Debug.Assert(w >= 0 && w <= n+1, "w 必须在 [0, n+1] 范围内");
        return n-w+1;
    }
    
    public static int IntCentroidCoordTo1DIdx(int u, int v, int w, int n)
    {
        Debug.Assert(u >= 0 && u <= n, "u 必须在 [0, n] 范围内");
        Debug.Assert(v >= 0 && v <= n, "v 必须在 [0, n] 范围内");
        Debug.Assert(w >= 0 && w <= n+1, "w 必须在 [0, n] 范围内");
        Debug.Assert(u + v + w == n, "u + v + w 必须等于 n");
        int S_w = Sum_Of_W_Row(w, n);
        return S_w + u;
    }

    public static (int, int, int) TriVertIdxToIntCentroidCoord(int idx, int n)
    {
        Debug.Assert(idx >= 0 && idx < GetTriangleVertCountByN(n), "idx 必须在 [0, GetTriangleVertCountByN(n)) 范围内");
        //找到使得S(w,n) <= idx < S(w+1,n)的w
        int w = 0;
        int S_w = 0;
        // while (S_w <= idx)
        // {
        //     w++;
        //     S_w = Sum_Of_W_Row(w, n);
        // }
        // w--;
        // S_w = Sum_Of_W_Row(w, n);
        //改为采用二分查找
        int left = 0;
        int right = n+1;
        while (left < right)
        {
            int mid = (left + right) / 2;
            if (Sum_Of_W_Row(mid, n) <= idx)
            {
                left = mid + 1;
            }
            else
            {
                right = mid;
            }
        }
        w = left - 1;
        S_w = Sum_Of_W_Row(w, n);

        int u = idx - S_w;
        int v = n - u - w;

        return (u, v, w);
    }


    //-----------------改主意了，考虑无重复顶点太复杂，不如就在修改顶点高度的时候同时修改重复的地方，毕竟修改顶点高度的频率是很低的----------------------------
    // /// <summary>
    // /// 
    // /// </summary>
    // /// <param name="sphereVertIdx">20面体球的球顶点的无重复的总索引</param>
    // /// <param name="n"></param>
    // /// <returns>20面体球的三角形索引，顶点索引</returns>
    // public static (int, int) SphereVertIdxToTriVertIdx(int sphereVertIdx, int n)
    // {
    //     // Debug.Assert(sphereVertIdx >= 0 && , "sphereVertIdx 必须在 [0, ] 范围内");
    //     // return sphereVertIdx;
    // }

    // /// <summary>
    // /// 
    // /// </summary>
    // /// <param name="triVertIdx"></param>
    // /// <param name="n"></param>
    // /// <returns>20面体球的球顶点的无重复的总索引</returns>
    // public static int TriVertIdxToSphereVertIdx(int triVertIdx, int n)
    // {
    //     // Debug.Assert(triVertIdx >= 0 && triVertIdx <= GetMaxIdxByN(n), "triVertIdx 必须在 [0, GetMaxIdxByN(n)] 范围内");
    //     // return triVertIdx;
    // }

    public static int GetTriangleVertCountByN(int n)
    {
        return Sum_Of_W_Row(n+1, n);
    }


    //-------20面体球的30条棱的所属规则如下-----------
    //（1）以三个辅助长方形的顶点构成的三角形（8个）自身数据结构不拥有棱和顶点
    //（2）以1个辅助长方形的短边和另一个辅助长方形的顶点构成的三角形（总共12个）中伸向坐标轴正方向的“那个三角形”（12个中的6个）拥有辅助长方形的那条棱和该辅助长方形的顶点，
    //     并拥有与另一个辅助长方形连线的那2条棱

    /// <summary>
    /// 获取一个20面体单位球的采样的所有顶点坐标，（不剔除重叠的顶点）
    /// 从0到19的三角形，依次排列过去
    /// </summary>
    /// <param name="n"></param>
    /// <returns></returns>
    /// <exception cref="System.NotImplementedException"></exception>
    public static Vector3[] GetUnitSphereVertices(int n)
    {
        int triVertCount = GetTriangleVertCountByN(n);
        int sphereVertCount = triVertCount * 20; //包括重叠的顶点
        Debug.Log("顶点数据内存占用为"+(sphereVertCount*3f/1024f/1024f)+"MB");
        Vector3[] verts = new Vector3[sphereVertCount];
        for(int triangleIdx = 0; triangleIdx < 20; triangleIdx++)
        {
            for(int w=0; w<=n; w++)
            {
                for(int u=0; u<=n-w; u++)
                {
                    int v = n - u - w;
                    int idx = IntCentroidCoordTo1DIdx(u, v, w, n);
                    verts[triVertCount * triangleIdx + idx] = GetNormalizedIcosphereVertByIntCentroidCoord(triangleIdx, u, v, w, n);
                }
            }
        }
        
        return verts;
    }

    /// <summary>
    /// 返回一个用于计算星球表面法线的列表，长度为输入参数verts的长度的两倍，
    /// 具体方法是在球面上构建一个正交基，沿着方向前进一小步
    /// 例如[采样点0x偏移,采样点0y偏移]
    /// </summary>
    /// <param name="verts">只用来读取，不会修改</param>
    /// <param name="epsilon">步长</param>
    /// <returns>返回一个用于计算星球表面法线的列表，长度为输入参数verts的长度的两倍</returns>
    public static Vector3[] GetSphereNormalCalculateSamplePoints(in Vector3[] verts, float epsilon=0.01f)
    {
        Vector3[] normalSamplePoints = new Vector3[verts.Length*2];
        // float3 up = abs(n̂.y) < 0.99 ? float3(0,1,0) : float3(1,0,0);
        for(int i=0;i<verts.Length;i++)
        {
            Vector3 n = Vector3.Normalize(verts[i]);
            Vector3 up = Mathf.Abs(n.y) < 0.99 ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0);
            Vector3 t1 = Vector3.Normalize(Vector3.Cross(up, n));
            Vector3 t2 = Vector3.Normalize(Vector3.Cross(n, t1));
            Vector3 n1 = Vector3.Normalize(n + epsilon * t1);
            Vector3 n2 = Vector3.Normalize(n + epsilon * t2);
            normalSamplePoints[i*2+0] = n1;
            normalSamplePoints[i*2+1] = n2;
        }
        // Vector3 up = Mathf.Abs(verts)
        return normalSamplePoints;
    }



    /// <summary>
    /// 创建每条边为2ⁿ段分割的三角形Mesh
    /// </summary>
    /// <param name="resolution_exp">分割幂次：每条边的段数 = 2ⁿ</param>
    /// <param name="size">三角形的边长（基础大小）</param>
    /// <returns>生成的三角形Mesh</returns>
    public static Mesh CreateTriangleMesh(int resolution_exp, float size = 2f)
    {
        // 1. 校验参数：n≥0，避免2ⁿ为0或负数
        if (resolution_exp < 0)
        {
            Debug.LogError("n必须≥0（2ⁿ段数需为正整数）");
            return null;
        }

        // 2. 计算每条边的分割段数（2ⁿ）
        // int segments = (int)Mathf.Pow(2, n);
        int n = 1 << resolution_exp;

        // 3. 定义基础三角形的3个顶点（正三角形，中心在原点）
        Vector3 A = new Vector3(-size / 2, 0, -size / (2 * Mathf.Sqrt(3))); // 左下
        Vector3 B = new Vector3(size / 2, 0, -size / (2 * Mathf.Sqrt(3)));  // 右下
        Vector3 C = new Vector3(0, 0, size / Mathf.Sqrt(3));                // 顶部

        // 4. 生成所有顶点（边分割点 + 内部顶点）
        List<Vector3> vertices = new List<Vector3>();
        //改成从底边开始，逐行生成，按照整数重心坐标的遍历顺序，也就是从(0,n,0)开始，逐行遍历到(0,0,n)
        //6. TEST:往uv2中填充数据，分别代表着三角形顶点重心坐标的u和v
        List<Vector2> uv2 = new List<Vector2>();
        for(int w=0; w<=n; w++)
        {
            // 当前行的进度：，0=底边AB，1=顶部C
            float t = (float)w / n;
            // 当前行的起始点（A到C的插值）
            Vector3 startPoint = Vector3.Lerp(A, C, t);
            // 当前行的结束点（B到C的插值）
            Vector3 endPoint = Vector3.Lerp(B, C, t);
            //当前行被分割成多少条边
            float rowSegments = n-w;
            for(int u=0; u<=n-w; u++)
            {
                int v = n - u - w;
                uv2.Add(new Vector2(u, w));//将u存进x分量，w存进y分量
                float colT;
                if (rowSegments == 0){
                    // 顶部只有1个点，避免除0，直接给出顶点
                    Vector3 vertex = C;
                    vertices.Add(vertex);
                }
                else{
                    colT = (float)u / rowSegments;
                    Vector3 vertex = Vector3.Lerp(startPoint, endPoint, colT);
                    vertices.Add(vertex);
                }
            }
        }

        // 5. 生成三角面索引（顺时针顺序，保证正面渲染）
        List<int> triangles = new List<int>();
        // 逐行生成三角面
        //改为从底边开始，按照重心坐标遍历顺序
        int vertexIndex;
        for (int w=0; w<=n-1; w++)
        {
            for (int u=0; u<=n-w-1; u++)
            {
                int v = n - u - w;
                vertexIndex = IntCentroidCoordTo1DIdx(u, v, w, n);
                
                if(u==0)
                {//u=0只有1个三角形
                    //当前点 → 下一行同列 → 当前行下一列
                    triangles.Add(vertexIndex);
                    triangles.Add(vertexIndex + SumOfCurrentRow(w, n));
                    triangles.Add(vertexIndex + 1);
                }else{
                    //u=1到n-w-1都有2个三角形
                    //第一个三角面：当前点 → 下一行同列 → 当前行下一列
                    triangles.Add(vertexIndex);
                    triangles.Add(vertexIndex + SumOfCurrentRow(w, n));
                    triangles.Add(vertexIndex + 1);

                    // 第二个三角面：当前点 → 下一行上一列 → 下一行同列
                    triangles.Add(vertexIndex);
                    triangles.Add(vertexIndex + SumOfCurrentRow(w, n) - 1);
                    triangles.Add(vertexIndex + SumOfCurrentRow(w, n));
                }
                
            }
        }

        // 7. 创建Mesh并赋值数据
        Mesh mesh = new Mesh();
        mesh.name = $"Triangle_2^{resolution_exp}Segments";
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.uv2 = uv2.ToArray();

        // 7. 补充Mesh必要数据（保证渲染正常）
        mesh.RecalculateNormals(); // 重新计算法线（光照正确）
        // mesh.RecalculateUVs();     // 自动生成UV（纹理正确）
        mesh.RecalculateBounds();  // 重新计算包围盒（避免裁剪错误）
        // mesh.Optimize();           // 优化Mesh（提升渲染性能）
        return mesh;
    }

    ///<summary>
    /// 把高度图全局的重心坐标转化为对应lod层级的相对坐标
    /// </summary>
    /// <param name="u_absolute">三角形顶点的整数重心坐标的u分量</param>
    /// <param name="v_absolute">三角形顶点的整数重心坐标的v分量</param>
    /// <param name="w_absolute">三角形顶点的整数重心坐标的w分量</param>
    /// <param name="isTopVertexUp">三角形顶点是否是顶部顶点</param>
    /// <param name="patchPos">三角形所在的patch的整数坐标</param>
    /// <param name="patchLODLayer">三角形所在的patch的LOD层级</param>
    /// <param name="n_map_lod0">LOD0层的地图大小</param>
    /// <returns>三角形顶点的相对坐标</returns>
    public static (int u_relative, int v_relative, int w_relative) TriVertIntCentroidCoordToRelative(
        int u_absolute, int v_absolute, int w_absolute, bool isTopVertexUp, Vector2Int patchPos, int patchLODLayer, int n_map_lod0
    )
    {
        int temp = isTopVertexUp ? 1 : -1;
        //如果绝对坐标转化成相对坐标不落在整数点，发出警告
        if((u_absolute - patchPos.x) % (1 << patchLODLayer) != 0 || (w_absolute - patchPos.y) % (1 << patchLODLayer) != 0)
        {
            Debug.LogWarning($"TriVertIntCentroidCoordToRelative: 绝对坐标({u_absolute}, {v_absolute}, {w_absolute}) 转化成相对坐标时，不落在整数点");
        }

        int u_relative = temp * (u_absolute - patchPos.x) / (1 << patchLODLayer); 
        int w_relative = temp * (w_absolute - patchPos.y) / (1 << patchLODLayer);
        int v_relative = n_map_lod0 - u_relative - w_relative;

        return (u_relative, v_relative, w_relative);
    }

    public static (int u_absolute, int v_absolute, int w_absolute) TriVertIntCentroidCoordToAbsolute(
        int u_relative, int v_relative, int w_relative, bool isTopVertexUp, Vector2Int patchPos, int patchLODLayer, int n_map_global
    )
    {
        int temp = isTopVertexUp ? 1 : -1;
        int u_absolute = temp * u_relative * (1 << patchLODLayer) + patchPos.x;
        int w_absolute = temp * w_relative * (1 << patchLODLayer) + patchPos.y;
        int v_absolute = n_map_global - u_absolute - w_absolute;
        return (u_absolute, v_absolute, w_absolute);
    }

    /// <summary>
    /// 把重心相对坐标转化为mesh坐标
    /// </summary>
    /// <param name="u_relative">三角形顶点的相对坐标的u分量</param>
    /// <param name="v_relative">三角形顶点的相对坐标的v分量</param>
    /// <param name="w_relative">三角形顶点的相对坐标的w分量</param>
    /// <param name="n_mesh">LOD层级的mesh大小</param>
    /// <param name="LOD0MeshSize_delta_exp">LOD0层的mesh大小与LOD层级的mesh大小的指数差</param>
    /// <returns>三角形顶点的mesh坐标</returns>
    public static (int u_mesh, int v_mesh, int w_mesh) TriVertIntCentroidCoordRelativeToMesh(
        int u_relative, int v_relative, int w_relative, int n_mesh, int LOD0MeshSize_delta_exp
    )
    {
        int u_mesh = u_relative * (1 << LOD0MeshSize_delta_exp);
        int w_mesh = w_relative * (1 << LOD0MeshSize_delta_exp);
        int v_mesh = n_mesh - u_mesh - w_mesh;
        return (u_mesh, v_mesh, w_mesh);
    }

    /// <summary>
    /// 把全局idx转换成meshidx
    /// </summary>
    /// <param name="idx_global">三角形顶点的全局idx</param>
    /// <param name="n_map_global">全局高度图的一条边被采样点分割成几份</param>
    /// <param name="n_map_lod0">LOD0时的patch对应的高度图的子集的n</param>
    /// <param name="isTopVertexUp">三角形主顶点是否朝上</param>
    /// <param name="PatchPos">当前patch的pivot在全局高度图上的uw坐标</param>
    /// <param name="patchLODLayer">三角形所在的patch的LOD层级</param>
    /// <param name="LOD0MeshSize_delta_exp">LOD0层的mesh大小与LOD层级的mesh大小的指数差</param>
    /// <returns>mesh内部的1DIdx坐标</returns>
    public static int TriVertIntIdxToMeshIdx(
        int idx_global,
        int n_map_global,int n_map_lod0,
        bool isTopVertexUp, Vector2Int PatchPos,int patchLODLayer,
        int LOD0MeshSize_delta_exp
        )
    {
        int n_mesh = n_map_lod0 * (1<<LOD0MeshSize_delta_exp);

        int u_absolute,v_absolute,w_absolute;
        (u_absolute,v_absolute,w_absolute) = TerrainGenUtil.TriVertIdxToIntCentroidCoord(idx_global, n_map_global);
        //然后把绝对u、w坐标转化为相对u、w坐标
        int u_relative,v_relative,w_relative;
        (u_relative,v_relative,w_relative) = TerrainGenUtil.TriVertIntCentroidCoordToRelative(
            u_absolute,v_absolute,w_absolute,
            isTopVertexUp,
            PatchPos,patchLODLayer,n_map_lod0
        );
        //把相对u、w坐标转化为mesh的u、w坐标
        (int u_mesh,int v_mesh,int w_mesh) = TerrainGenUtil.TriVertIntCentroidCoordRelativeToMesh(
            u_relative,v_relative,w_relative,
            n_mesh,LOD0MeshSize_delta_exp
        );
        //最后把mesh的u、w坐标转化为target_idx_mesh
        int idx_mesh = TerrainGenUtil.IntCentroidCoordTo1DIdx(u_mesh,v_mesh,w_mesh,n_mesh);

        return idx_mesh;
    }


    /// <summary>
    /// 紧凑数组转化成稀疏数组
    /// </summary>
    /// <param name="compactDataArray"></param>
    /// <param name="nMapFacet"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public static T[] GetIcosphereSparseArray<T>(T[] compactDataArray, int nMapFacet) where T:struct
    {
        int size = nMapFacet + 1;
        var vertCountPerLodMaxCompact = TerrainGenUtil.GetTriangleVertCountByN(nMapFacet);
        T[] result= new T[20 * size * size];
        for (int faceId = 0; faceId < 20; faceId++)
        {
            for (int w = 0; w <= nMapFacet; w++)
            {
                for (int u = 0; u <= nMapFacet - w; u++)
                {
                    T data = compactDataArray[faceId * vertCountPerLodMaxCompact + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, nMapFacet - u - w, w, nMapFacet)];
        
                    result[faceId * size * size + w * size + u] = data;
                }
            }
            
        }
        
        return result;
    }

    public static void GetIcosphereSparseArray<T>(T[] compactDataArray, int nMapFacet, ref T[] reusedSparseArr)
    {
        int size = nMapFacet + 1;
        if (reusedSparseArr == null || reusedSparseArr.Length != 20 * size * size)
        {
            throw new Exception("无法复用Sparse数组");
        }
        var vertCountPerLodMaxCompact = TerrainGenUtil.GetTriangleVertCountByN(nMapFacet);
        // T[] result= new T[20 * size * size];
        
        for (int faceId = 0; faceId < 20; faceId++)
        {
            for (int w = 0; w <= nMapFacet; w++)
            {
                for (int u = 0; u <= nMapFacet - w; u++)
                {
                    T data = compactDataArray[faceId * vertCountPerLodMaxCompact + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, nMapFacet - u - w, w, nMapFacet)];
        
                    reusedSparseArr[faceId * size * size + w * size + u] = data;
                }
            }
            
        }
    }
    
    /// <summary>
    /// 稀疏数组转化成紧凑数组
    /// </summary>
    /// <param name="sparseDataArray"></param>
    /// <param name="nMapFacet"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public static T[] GetIcosphereCompactArray<T>(T[] sparseDataArray, int nMapFacet) where T : struct
    {
        int size = nMapFacet + 1;
        var vertCountPerLodMaxCompact = TerrainGenUtil.GetTriangleVertCountByN(nMapFacet);
        T[] result= new T[20 * TerrainGenUtil.GetTriangleVertCountByN(nMapFacet)];
        for (int faceId = 0; faceId < 20; faceId++)
        {
            for (int w = 0; w <= nMapFacet; w++)
            {
                for (int u = 0; u <= nMapFacet - w; u++)
                {
                    T data = sparseDataArray[faceId * size * size + w * size + u];
        
                    result[faceId * vertCountPerLodMaxCompact + TerrainGenUtil.IntCentroidCoordTo1DIdx(u, nMapFacet - u - w, w, nMapFacet)] = data;
                }
            }
            
        }
        return result;
    }
}
