using NivalisModdingToolkit;

public sealed class GreetingSettingsTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(20, 10)]
    [InlineData(8, 3)]
    public void ValidValuesArePreserved(float range, float duration)
    {
        Assert.Equal(new GreetingSettings(range, duration), GreetingSettings.FromValues(
            new Dictionary<string, float> { ["range"] = range, ["duration"] = duration }));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(21, 3)]
    [InlineData(8, 0)]
    [InlineData(8, 11)]
    [InlineData(float.NaN, 3)]
    [InlineData(8, float.PositiveInfinity)]
    public void InvalidValuesAreRejected(float range, float duration) => Assert.Throws<ArgumentException>(() =>
        GreetingSettings.FromValues(new Dictionary<string, float> { ["range"] = range, ["duration"] = duration }));

    [Fact]
    public void MissingAndUnknownValuesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => GreetingSettings.FromValues(new Dictionary<string, float> { ["range"] = 8 }));
        Assert.Throws<ArgumentException>(() => GreetingSettings.FromValues(new Dictionary<string, float> { ["range"] = 8, ["duration"] = 3, ["unknown"] = 1 }));
    }

    [Fact]
    public void SettingsPersistAndCorruptFilesFallBackToDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"greeting-settings-{Guid.NewGuid():N}.json");
        var logs = new List<string>();
        try
        {
            Assert.Equal(new GreetingSettings(), GreetingSettings.Load(path, logs.Add));
            Assert.Empty(logs);
            new GreetingSettings(12, 5).Save(path);
            Assert.Equal(new GreetingSettings(12, 5), GreetingSettings.Load(path, logs.Add));
            new GreetingSettings(4, 2).Save(path);
            Assert.Equal(new GreetingSettings(4, 2), GreetingSettings.Load(path, logs.Add));
            Assert.False(File.Exists(path + ".tmp"));
            File.WriteAllText(path, "{\"Range\":999,\"Duration\":3}");
            Assert.Equal(new GreetingSettings(), GreetingSettings.Load(path, logs.Add));
            Assert.Single(logs);
        }
        finally { File.Delete(path); File.Delete(path + ".tmp"); }
    }
}
