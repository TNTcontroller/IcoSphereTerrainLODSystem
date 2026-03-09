using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using System;

[Serializable]
public sealed class ShapeSaveData
{
    public ShapeType type;

    public int seed;

    // 子类私有数据（二进制块）
    public byte[] payload;
}

public static class ShapeSaveBuilder
{
    public static ShapeSaveData Build(CelestialBodyShapeRuntime shapeRuntime)
    {
        var shapeSaveData =  new ShapeSaveData{
            seed = shapeRuntime.seed,
        };
        if (shapeRuntime is MoonShapeRuntime)
        {//这个shape是
            byte[] bytes = BinaryUtil.Serialize<MoonShapeSavePayload>(((MoonShapeRuntime)shapeRuntime).payload);
            shapeSaveData.payload = bytes;
            shapeSaveData.type = ShapeType.MoonLike;
        }else if (shapeRuntime is EarthShapeRuntime)
        {
            byte[] bytes = BinaryUtil.Serialize<EarthShapeSavePayload>(((EarthShapeRuntime)shapeRuntime).payload);
            shapeSaveData.payload = bytes;
            shapeSaveData.type = ShapeType.EarthLike;
        }
        
        return shapeSaveData;
    }
}