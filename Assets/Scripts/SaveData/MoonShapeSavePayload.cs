using System;
using UnityEngine;

[Serializable]
public sealed class MoonShapeSavePayload
{
    public CraterSettings craterSettings;
    public SimpleNoiseSettings shapeNoise;
    public RidgeNoiseSettings ridgeNoise;
    public RidgeNoiseSettings ridgeNoise2;

    public Vector4 testParams;
}
