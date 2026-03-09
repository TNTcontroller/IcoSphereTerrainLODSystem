/*
 * 文件名：MoonShapeRuntime.cs
 * 功能：计算类似月球表面的地形起伏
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

using UnityEngine;

[CreateAssetMenu (menuName = "Awaken/Shape/Moon Shape")]
public class MoonShapeRuntime : CelestialBodyShapeRuntime {

	// public CraterSettings craterSettings;
	// public SimpleNoiseSettings shapeNoise;
	// public RidgeNoiseSettings ridgeNoise;
	// public RidgeNoiseSettings ridgeNoise2;
	public Vector4 testParams;
	
	public MoonShapeSavePayload payload;

	// public MoonShapeRuntime(ShapeSaveData data, MoonShapeSavePayload payload):base(data)
	// {
	// 	this.payload = payload;
	// }
	public void Init(ShapeSaveData data, MoonShapeSavePayload load)
	{
		base.Init(data);
		this.payload = load;
	}
	
	public void Init(int seed)
	{
		base.Init(ShapeType.MoonLike);
	    
		this.seed = seed;
		this.payload = new MoonShapeSavePayload();
		payload.craterSettings = new CraterSettings();
		payload.ridgeNoise = new RidgeNoiseSettings();
		payload.ridgeNoise2 = new RidgeNoiseSettings();
		payload.shapeNoise = new SimpleNoiseSettings();
	}
	
	protected override void SetShapeData () {
		var prng = new PRNG (seed);

		SetCraterSettings (prng, seed, randomize);
		SetShapeNoiseSettings (prng, randomize);
		SetRidgeNoiseSettings (prng, randomize);
		heightMapCompute.SetVector ("testParams", payload.testParams);
	}

	void SetCraterSettings (PRNG prng, int craterSeed, bool randomizeValues) {
		if (randomizeValues) {
			var chance = new Chance (prng);
			if (chance.Percent (70)) { // Medium amount of mostly small to medium craters
				payload.craterSettings.SetComputeValues (heightMapCompute, craterSeed, prng.Range (100, 700), new Vector2 (0.01f, 0.1f), 0.57f);
			} else if (chance.Percent (15)) { // Many small craters
				payload.craterSettings.SetComputeValues (heightMapCompute, craterSeed, prng.Range (800, 1800), new Vector2 (0.01f, 0.08f), 0.74f);
			} else if (chance.Percent (15)) { // A few large craters
				payload.craterSettings.SetComputeValues (heightMapCompute, craterSeed, prng.Range (50, 150), new Vector2 (0.01f, 0.2f), 0.4f);
			}
		} else {
			payload.craterSettings.SetComputeValues (heightMapCompute, craterSeed);
		}
	}

	void SetShapeNoiseSettings (PRNG prng, bool randomizeValues) {
		const string suffix = "_shape";
		if (randomizeValues) {
			var chance = new Chance (prng);
			SimpleNoiseSettings randomizedShapeNoise = new SimpleNoiseSettings () {
				numLayers = 4, lacunarity = 2, persistence = 0.5f
			};

			if (chance.Percent (80)) { // Minor deformation
				randomizedShapeNoise.elevation = Mathf.Lerp (0.2f, 3, prng.ValueBiasLower (0.3f));
				randomizedShapeNoise.scale = prng.Range (1.5f, 2.5f);
			} else if (chance.Percent (20)) { // Major deformation
				randomizedShapeNoise.elevation = Mathf.Lerp (3, 8, prng.ValueBiasLower (0.4f));
				randomizedShapeNoise.scale = prng.Range (0.3f, 1);
			}

			// Assign settings
			randomizedShapeNoise.SetComputeValues (heightMapCompute, prng, suffix);

		} else {
			payload.shapeNoise.SetComputeValues (heightMapCompute, prng, suffix);
		}
	}

	void SetRidgeNoiseSettings (PRNG prng, bool randomizeValues) {
		const string ridgeSuffix = "_ridge";
		const string detailSuffix = "_ridge2";
		if (randomizeValues) {
			// Randomize ridge mask
			var randomizedMaskNoise = new SimpleNoiseSettings () {
				numLayers = 4, lacunarity = 2, persistence = 0.6f, elevation = 1
			};
			randomizedMaskNoise.scale = prng.Range (0.5f, 2f);

			// Randomize ridge noise
			var chance = new Chance (prng);
			var randomizedRidgeNoise = new RidgeNoiseSettings () {
				numLayers = 4, power = 3, gain = 1, peakSmoothing = 2
			};

			randomizedRidgeNoise.elevation = Mathf.Lerp (1, 7, prng.ValueBiasLower (0.3f));
			randomizedRidgeNoise.scale = prng.Range (1f, 3f);
			randomizedRidgeNoise.lacunarity = prng.Range (1f, 5f);
			randomizedRidgeNoise.persistence = 0.42f;
			randomizedRidgeNoise.power = prng.Range (1.5f, 3.5f);

			randomizedRidgeNoise.SetComputeValues (heightMapCompute, prng, ridgeSuffix);
			randomizedMaskNoise.SetComputeValues (heightMapCompute, prng, detailSuffix);

		} else {
			payload.ridgeNoise.SetComputeValues (heightMapCompute, prng, ridgeSuffix);
			payload.ridgeNoise2.SetComputeValues (heightMapCompute, prng, detailSuffix);
		}
	}

	public override void ReleaseBuffers () {
		base.ReleaseBuffers ();
		payload.craterSettings.ReleaseBuffers ();

	}

}