using System;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.VisualScripting;
using UnityEngine.Serialization;

namespace Tests.TerrainRelated
{
    public class TriangleGenerateAnd2DBufferTest : MonoBehaviour
    {
        public float triangleSize = 2f; // 三角形边长
        [Range(0, 100)]
        public int target_idx = 0;
        public int patchLODLayer;
        [Header("分割参数")]
        public int lod0_map_exp = 3; // 高度图的一块LOD0的区域内，每条边的段数 = 2^exp（exp=3 → 8段）
        [Range(0,4)]
        public int LOD0MeshSize_delta_exp = 0; // mesh的每条边的段数 = 2^exp（exp=3 → 8段），这里的exp=lod0_map_exp + LOD0MeshSize_delta_exp，当为0的时候mesh和lod0_map的分辨率相同
        public Vector2Int PatchPos = new Vector2Int(0, 0);
        public bool isTopVertexUp = true;
        public int maxLOD = 0; //最大的LOD层级，最大的lod层级所对应的N_lod就是高度图的N
        
        Material mat;
        Texture2D tex;
        private NativeArray<Vector4> data;
        void Start()
        {
            var n_map_lod0 = 1 << lod0_map_exp;
            var n_map_global = n_map_lod0 * (1 << maxLOD);
            var n_mesh = n_map_lod0 * (1<<LOD0MeshSize_delta_exp);
            var size_map = n_map_global + 1;
            data = new NativeArray<Vector4>(size_map*size_map, Allocator.Persistent);
            
            // 1. 获取MeshFilter和MeshRenderer
            MeshFilter meshFilter = GetComponent<MeshFilter>();
            MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
            
            // 2. 生成三角形Mesh
            Mesh triangleMesh = TerrainGenUtil.CreateTriangleMesh(lod0_map_exp + LOD0MeshSize_delta_exp, triangleSize);
            if (triangleMesh == null) return;
            meshFilter.mesh = triangleMesh;

            mat = new Material(Shader.Find("Awaken/CentroidUVAnd2DBufferShow"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetInteger(Shader.PropertyToID("_N_lod0_map"), n_map_lod0);
            mat.SetInteger(Shader.PropertyToID("_LOD0MeshSize_delta_exp"), LOD0MeshSize_delta_exp);
            
            //----------由全局idx计算target_idx_mesh-----------------
            // //把target_idx转化为绝对u、w坐标
            // int u_absolute,v_absolute,w_absolute;
            // (u_absolute,v_absolute,w_absolute) = TerrainGenUtil.TriVertIdxToIntCentroidCoord(target_idx, n_map_global);
            // //然后把绝对u、w坐标转化为相对u、w坐标
            // int u_relative,v_relative,w_relative;
            // (u_relative,v_relative,w_relative) = TerrainGenUtil.TriVertIntCentroidCoordToRelative(
            //     u_absolute,v_absolute,w_absolute,
            //     true,
            //     PatchPos,patchLODLayer,n_map_lod0
            // );
            // //把相对u、w坐标转化为mesh的u、w坐标
            // (int u_mesh,int v_mesh,int w_mesh) = TerrainGenUtil.TriVertIntCentroidCoordRelativeToMesh(
            //     u_relative,v_relative,w_relative,
            //     n_mesh,LOD0MeshSize_delta_exp
            // );
            // //最后把mesh的u、w坐标转化为target_idx_mesh
            // int target_idx_mesh = TerrainGenUtil.IntCentroidCoordTo1DIdx(u_mesh,v_mesh,w_mesh,n_mesh);
            int target_idx_mesh = TerrainGenUtil.TriVertIntIdxToMeshIdx(
                target_idx,n_map_global,n_map_lod0,
                isTopVertexUp,PatchPos,patchLODLayer,
                LOD0MeshSize_delta_exp
            );
            //---------------计算结束-----------------

            mat.SetInteger(Shader.PropertyToID("_TargetIdx_mesh"), target_idx_mesh);
            mat.SetInteger(Shader.PropertyToID("_LODLayer"), patchLODLayer);
            mat.SetInteger(Shader.PropertyToID("_MaxLOD"), maxLOD);
            mat.SetVector(Shader.PropertyToID("_PatchPos"), new Vector4(PatchPos.x, PatchPos.y, 0, 0));
            mat.SetInteger(Shader.PropertyToID("_IsTopVertexUp"), isTopVertexUp? 1 : 0);
            
            //-----------给数据贴图填充数据-----------------
            // //（1）按照target_idx指定的位置填充数据
            // //初始化位置数据贴图
            // var vertices = new List<Vector3>();
            // for (int w_ = 0; w_ <= n_map_global; w_++)
            // {
            //     for (int u_ = 0; u_ <= n_map_global - w_; u_++)
            //     {
            //         vertices.Add(new Vector3(0, 0, 0));
            //     }
            // }
            // var(_u_absolute,_v_absolute,_w_absolute) = TerrainGenUtil.TriVertIdxToIntCentroidCoord(target_idx, n_map_global);
            // vertices[_w_absolute * size_map + _u_absolute] = Vector3.up;
            //（2）填充一个patch所占的所有位置的数据（根据lod层级、patch位置、是否主顶点朝上）
            //初始化位置数据贴图
            var vertices = new List<Vector3>();
            var pivot = PatchPos;
            var(u_limit, _, w_limit) = TerrainGenUtil.TriVertIntCentroidCoordToAbsolute(
                0,n_map_lod0,0,
                isTopVertexUp,
                pivot,
                patchLODLayer,
                n_map_global
            );
            var(_, v_limit, _) = TerrainGenUtil.TriVertIntCentroidCoordToAbsolute(
                n_map_lod0, 0, 0,
                isTopVertexUp,
                pivot,
                patchLODLayer,
                n_map_global
            );

            for (int w_ = 0; w_ <= n_map_global; w_++)
            {
                for (int u_ = 0; u_ <= n_map_global - w_; u_++)
                {
                    var v_ = n_map_global - u_ - w_;
                    if(isTopVertexUp)
                    {//如果朝上
                        if(u_ >= u_limit && v_ >= v_limit && w_ >= w_limit)
                        {//在当前lod的这个patch的范围内
                            if(u_ == u_limit || v_ == v_limit || w_ == w_limit){
                                vertices.Add(Vector3.down);
                            }else{
                                vertices.Add(Vector3.up);
                            }
                            
                        }
                        else
                        {//不在范围内
                            vertices.Add(new Vector3(0, 0, 0));
                        }
                    }
                    else
                    {//如果朝下
                        if(u_ <= u_limit && v_ <= v_limit && w_ <= w_limit)
                        {//在当前lod的这个patch的范围内
                            if(u_ == u_limit || v_ == v_limit || w_ == w_limit){
                                vertices.Add(Vector3.down);
                            }else{
                                vertices.Add(Vector3.up);
                            }
                        }
                        else
                        {//不在范围内
                            vertices.Add(new Vector3(0, 0, 0));
                        }
                    }
                }
            }

            tex = CreatePositionTexture(vertices,n_map_global);
            mat.SetTexture("_PositionTex", tex);
            
            
            meshRenderer.material = mat;
        }

        
        int _last_target_idx = 0;
        void Update()
        {
            if (_last_target_idx != target_idx)
            {
                _last_target_idx = target_idx;
                var vertices = new List<Vector3>();
                //更新tex
                var n_map_lod0 = 1<<lod0_map_exp;
                var n_map_global = n_map_lod0 * (1 << maxLOD);
                int size_map = n_map_global + 1;//三角形一条边上的顶点数量

                var(_u_absolute,_v_absolute,_w_absolute) = TerrainGenUtil.TriVertIdxToIntCentroidCoord(target_idx, n_map_global);
                
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = Vector4.zero;
                }
                data[_w_absolute * size_map + _u_absolute] = new Vector4(0,1,0,0);
                tex.SetPixelData(data, 0);
                tex.Apply(false, false);
                mat.SetInteger(Shader.PropertyToID("_TargetIdx"), target_idx);
                // mat.SetTexture("_PositionTex", tex);
            }
        }
        
        Texture2D CreatePositionTexture(
            List<Vector3> vertices,
            int n
        )
        {
            int size = n + 1;

            Texture2D tex = new Texture2D(
                size,
                size,
                TextureFormat.RGBAFloat,
                false,
                true // linear
            );

            tex.wrapMode = TextureWrapMode.Clamp; //uv、采样超出范围则截断，采样到边缘像素
            tex.filterMode = FilterMode.Point; // 非常重要,防止插值，blocky up close意思是近距离看一块一块的

            Color[] pixels = new Color[size * size];

            // 初始化为 0（未使用区域）
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.clear;

            int idx = 0;

            for (int w = 0; w <= n; w++)
            {
                for (int u = 0; u <= n - w; u++)
                {
                    Vector3 pos = vertices[TerrainGenUtil.IntCentroidCoordTo1DIdx(u, n - u - w, w, n)];

                    data[w * size + u] = new Vector4(
                        pos.x,
                        pos.y,
                        pos.z,
                        1.0f
                    );
                }
            }

            // tex.SetPixels(pixels);
            // tex.Apply(false, true);
            tex.SetPixelData(data, 0);
            tex.Apply(false, false);

            return tex;
        }

        private void OnDestroy()
        {
            data.Dispose();
        }
    }
}