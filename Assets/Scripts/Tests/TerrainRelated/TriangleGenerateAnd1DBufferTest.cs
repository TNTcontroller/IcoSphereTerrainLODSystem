using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class TriangleGenerateAnd1DBufferTest : MonoBehaviour
{
    [Header("分割参数")]
    public int resolution_exp = 3; // 每条边的段数 = 2ⁿ（n=3 → 8段）
    public float triangleSize = 2f; // 三角形边长

    [Range(0, 100)]
    public int target_idx = 0;

    struct VertexData
    {
        public Vector3 positionWS;
    }

    Material mat;
    ComputeBuffer buffer;
    void Start()
    {
        // 1. 获取MeshFilter和MeshRenderer
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();

        // 2. 生成三角形Mesh
        Mesh triangleMesh = TerrainGenUtil.CreateTriangleMesh(resolution_exp, triangleSize);
        if (triangleMesh == null) return;

        // 3. 赋值Mesh并设置材质（默认白色材质）
        meshFilter.mesh = triangleMesh;
        mat = new Material(Shader.Find("Awaken/CentroidUVAnd1DBufferShow"));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetInt("_N", 1<<resolution_exp);
        mat.SetInt("_TargetIdx", 0);

        buffer = new ComputeBuffer(
            triangleMesh.vertexCount,
            sizeof(float) * 3,
            ComputeBufferType.Structured
        );
        var vertexPositions = new VertexData[buffer.count];
        vertexPositions[0].positionWS = Vector3.up;
        buffer.SetData(vertexPositions);
        mat.SetBuffer("_VertexBuffer", buffer);


        meshRenderer.material = mat;
    }

    // // 【可选】运行时修改n，重新生成Mesh（结合之前的ContextMenu）
    // [ContextMenu("Regenerate Triangle Mesh")]
    // public void RegenerateMesh()
    // {
    //     if (!Application.isPlaying) return;
    //     MeshFilter meshFilter = GetComponent<MeshFilter>();
    //     meshFilter.mesh = TerrainGenUtil.CreateTriangleMesh(resolution_exp, triangleSize);
    // }

    int last_target_idx = 0;
    void Update()
    {
        // mat.SetInt("_TargetIdx", (int)(Time.time) % TerrainGenUtil.GetTriangleVertCountByN(1 << resolution_exp)-1);
        if(last_target_idx != target_idx)
        {
            last_target_idx = target_idx;
            mat.SetInt("_TargetIdx", target_idx);
            
            var vertexPositions = new VertexData[buffer.count];
            if (target_idx < buffer.count)
            {
                vertexPositions[target_idx].positionWS = Vector3.up;                
            }
            buffer.SetData(vertexPositions);
        }
    }

    private void OnDestroy()
    {
        buffer?.Dispose();
    }
}
