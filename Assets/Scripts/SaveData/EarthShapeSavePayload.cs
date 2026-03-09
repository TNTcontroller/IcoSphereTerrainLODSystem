using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class EarthShapeSavePayload
{
    [Header ("Continent settings")]
    public float oceanDepthMultiplier = 5;
    public float oceanFloorDepth = 1.5f;
    public float oceanFloorSmoothing = 0.5f;
    public float mountainBlend = 1.2f; // Determines how smoothly the base of mountains blends into the terrain
    [Header ("Noise settings")]
    public SimpleNoiseSettings continentNoise;
    public SimpleNoiseSettings maskNoise;
    public RidgeNoiseSettings ridgeNoise;
    public Vector4 testParams;
    
}
