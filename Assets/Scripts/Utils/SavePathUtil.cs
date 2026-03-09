using System.IO;
using UnityEngine;

public static class SavePathUtil
{
    public static string GetSaveDirectory()
    {
        var path = Path.Combine(Application.persistentDataPath, "Saves");
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);
        return path;
    }

    public static string GetPlanetSavePath(string planetId)
    {
        return Path.Combine(GetSaveDirectory(), $"{planetId}.planet");
    }
}