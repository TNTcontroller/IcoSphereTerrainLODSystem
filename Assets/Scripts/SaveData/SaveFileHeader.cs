using System;

[Serializable]
public sealed class SaveFileHeader
{
    public int version;
    public string gameVersion;

    public SaveFileHeader(int version, string gameVersion)
    {
        this.version = version;
        this.gameVersion = gameVersion;
    }
}

