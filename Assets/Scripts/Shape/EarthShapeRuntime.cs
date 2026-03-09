/*
 * 文件名：EarthShapeRuntime.cs
 * 功能：计算类似地球表面的地形起伏
 * 
 * 参考来源：
 * 原作者：Sebastian Lague
 * 仓库地址：https://github.com/SebLague/Solar-System/tree/Episode_02
 * 协议类型：MIT License
 * 复用范围：给computeShader传递参数
 * 本地修改：部分参数放到payload中，方便存储
 * 
 * 本文件遵循MIT协议，保留原作者版权声明，特此标注。
 * 作者（TNTcompiler）：15221714108@163.com
 * 日期：2026-03-09
 */

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu (menuName = "Awaken/Shape/Earth Shape")]
public class EarthShapeRuntime : CelestialBodyShapeRuntime
{
    // [Header ("Continent settings")]
    // public float oceanDepthMultiplier = 5;
    // public float oceanFloorDepth = 1.5f;
    // public float oceanFloorSmoothing = 0.5f;
    // public float mountainBlend = 1.2f; // Determines how smoothly the base of mountains blends into the terrain
    // [Header ("Noise settings")]
    // public SimpleNoiseSettings continentNoise;
    // public SimpleNoiseSettings maskNoise;
    // public RidgeNoiseSettings ridgeNoise;
    // public Vector4 testParams;

	[SerializeField]
    public EarthShapeSavePayload payload;

    public void Init(ShapeSaveData data, EarthShapeSavePayload load)
	{
		base.Init(data);
		this.payload = load;
	}
    public void Init(int seed)
    {
	    base.Init(ShapeType.EarthLike);
	    
		this.seed = seed;
	    this.payload = new EarthShapeSavePayload();
	    payload.continentNoise = new SimpleNoiseSettings();
	    payload.maskNoise = new SimpleNoiseSettings();
	    payload.ridgeNoise = new RidgeNoiseSettings();
    }

    protected override void SetShapeData () {
        var prng = new PRNG (seed);
        payload.continentNoise.SetComputeValues (heightMapCompute, prng, "_continents");
        payload.ridgeNoise.SetComputeValues (heightMapCompute, prng, "_mountains");
        payload.maskNoise.SetComputeValues (heightMapCompute, prng, "_mask");

        heightMapCompute.SetFloat ("oceanDepthMultiplier", payload.oceanDepthMultiplier);
        heightMapCompute.SetFloat ("oceanFloorDepth", payload.oceanFloorDepth);
        heightMapCompute.SetFloat ("oceanFloorSmoothing", payload.oceanFloorSmoothing);
        heightMapCompute.SetFloat ("mountainBlend", payload.mountainBlend);
        heightMapCompute.SetVector ("params", payload.testParams);

        //

    }
}
