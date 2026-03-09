using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class ShapeFactory
{
    public static CelestialBodyShapeRuntime CreateRuntimeShape(ShapeSaveData data)
    {
        switch (data.type)
        {
            case ShapeType.MoonLike:
                var moonPayload = BinaryUtil.Deserialize<MoonShapeSavePayload>(data.payload);
                // return new MoonShapeRuntime(data, payload);
                var moonShapeRuntime = ScriptableObject.CreateInstance<MoonShapeRuntime>();
                moonShapeRuntime.Init(data, moonPayload);
                return moonShapeRuntime;
            case ShapeType.EarthLike:
                var earthPayload = BinaryUtil.Deserialize<EarthShapeSavePayload>(data.payload);
                // return new MoonShapeRuntime(data, payload);
                var earthShapeRuntime = ScriptableObject.CreateInstance<EarthShapeRuntime>();
                earthShapeRuntime.Init(data, earthPayload);
                return earthShapeRuntime;
            default:
                throw new System.NotSupportedException($"ShapeType {data.type} not supported");
        }
    }

    public static T CreateRuntimeShape<T>(int seed) where T : CelestialBodyShapeRuntime
    {
        if(typeof(T) == typeof(MoonShapeRuntime)){
            MoonShapeRuntime moonShapeRuntime = ScriptableObject.CreateInstance<MoonShapeRuntime>();
            moonShapeRuntime.Init(seed);
            return moonShapeRuntime as T;
        }else if(typeof(T) == typeof(EarthShapeRuntime)){
            EarthShapeRuntime earthShapeRuntime = ScriptableObject.CreateInstance<EarthShapeRuntime>();
            earthShapeRuntime.Init(seed);
            return earthShapeRuntime as T;
        }else{
            throw new System.NotSupportedException($"ShapeType {typeof(T)} not supported");
        }
    }
}
