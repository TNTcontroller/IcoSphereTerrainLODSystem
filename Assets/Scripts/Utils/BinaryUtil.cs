using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using UnityEngine;

public static class BinaryUtil
{
    private static SurrogateSelector CreateSurrogateSelector()
    {
        var selector = new SurrogateSelector();
        var context = new StreamingContext(StreamingContextStates.All);
        
        selector.AddSurrogate(typeof(Vector2), context, new Vector2Surrogate());
        selector.AddSurrogate(typeof(Vector3), context, new Vector3Surrogate());
        selector.AddSurrogate(typeof(Vector4), context, new Vector4Surrogate());
        
        return selector;
    }

    public static byte[] Serialize<T>(T obj)
    {
        if (obj == null)
            return null;

        using (var ms = new MemoryStream())
        {
#pragma warning disable SYSLIB0011
            var formatter = new BinaryFormatter();
            formatter.SurrogateSelector = CreateSurrogateSelector();
            formatter.Serialize(ms, obj);
#pragma warning restore SYSLIB0011
            return ms.ToArray();
        }
    }

    public static T Deserialize<T>(byte[] data)
    {
        if (data == null || data.Length == 0)
            return default;

        using (var ms = new MemoryStream(data))
        {
#pragma warning disable SYSLIB0011
            var formatter = new BinaryFormatter();
            formatter.SurrogateSelector = CreateSurrogateSelector();
            return (T)formatter.Deserialize(ms);
#pragma warning restore SYSLIB0011
        }
    }
}

public class Vector2Surrogate : ISerializationSurrogate
{
    public void GetObjectData(object obj, SerializationInfo info, StreamingContext context)
    {
        Vector2 v = (Vector2)obj;
        info.AddValue("x", v.x);
        info.AddValue("y", v.y);
    }

    public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector selector)
    {
        Vector2 v = (Vector2)obj;
        v.x = info.GetSingle("x");
        v.y = info.GetSingle("y");
        return v;
    }
}

public class Vector3Surrogate : ISerializationSurrogate
{
    public void GetObjectData(object obj, SerializationInfo info, StreamingContext context)
    {
        Vector3 v = (Vector3)obj;
        info.AddValue("x", v.x);
        info.AddValue("y", v.y);
        info.AddValue("z", v.z);
    }

    public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector selector)
    {
        Vector3 v = (Vector3)obj;
        v.x = info.GetSingle("x");
        v.y = info.GetSingle("y");
        v.z = info.GetSingle("z");
        return v;
    }
}

public class Vector4Surrogate : ISerializationSurrogate
{
    public void GetObjectData(object obj, SerializationInfo info, StreamingContext context)
    {
        Vector4 v = (Vector4)obj;
        info.AddValue("x", v.x);
        info.AddValue("y", v.y);
        info.AddValue("z", v.z);
        info.AddValue("w", v.w);
    }

    public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector selector)
    {
        Vector4 v = (Vector4)obj;
        v.x = info.GetSingle("x");
        v.y = info.GetSingle("y");
        v.z = info.GetSingle("z");
        v.w = info.GetSingle("w");
        return v;
    }
}