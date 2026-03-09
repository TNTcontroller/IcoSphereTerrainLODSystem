using System.IO;
using UnityEngine;

public static class SaveService
{
    private const int SAVE_VERSION = 1;

    /// <summary>
    /// 暂时只考虑全局存档，不考虑多个存档，以后再重构
    /// </summary>
    /// <param name="planetId"></param>
    /// <param name="data"></param>
    public static void Save(string planetId, CelestialBodyTerrainSaveData data)
    {
        var path = SavePathUtil.GetPlanetSavePath(planetId);

        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            // Header
            bw.Write(SAVE_VERSION);
            bw.Write(Application.version);

            // Body
            var bytes = BinaryUtil.Serialize(data);
            bw.Write(bytes.Length);
            bw.Write(bytes);
        }
    }

    /// <summary>
    /// 暂时只考虑全局存档，不考虑多个存档，以后再重构
    /// </summary>
    /// <param name="planetId"></param>
    /// <returns></returns>
    public static CelestialBodyTerrainSaveData Load(string planetId)
    {
        var path = SavePathUtil.GetPlanetSavePath(planetId);
        if (!File.Exists(path))
            return null;

        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
        using (var br = new BinaryReader(fs))
        {
            int version = br.ReadInt32();
            string gameVersion = br.ReadString();

            int length = br.ReadInt32();
            var bytes = br.ReadBytes(length);

            return BinaryUtil.Deserialize<CelestialBodyTerrainSaveData>(bytes);
        }
    }
}