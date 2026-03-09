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
