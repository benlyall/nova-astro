using Microsoft.Extensions.Logging.Abstractions;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

public sealed class ImagingPresetTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "nova-presets-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private ImagingPresetService Create() => new(Opts.Create(new NovaOptions { ConfigDirectory = _folder }),
        new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance));

    [Fact]
    public void AreKeptByNameWithTheirFramesAndOrder()
    {
        var presets = Create();
        Assert.Empty(presets.All);
        presets.Save(new ImagingPreset(" SHO ", [new("Ha", 300, 24, Gain: 200, Binning: 2), new("OIII", 300, 24, Enabled: false)], SequenceOrder.Cycle));
        presets.Save(new ImagingPreset("LRGB", [new("L", 120, 60)]));

        var again = Create().All;
        Assert.Equal(["LRGB", "SHO"], again.Select(p => p.Name));
        Assert.Equal(SequenceOrder.Cycle, again[1].Order);
        Assert.Equal([new("Ha", 300, 24, Gain: 200, Binning: 2), new("OIII", 300, 24, Enabled: false)], again[1].Rows);
    }

    [Fact]
    public void TheSameNameReplacesAndDeletingRemoves()
    {
        var presets = Create();
        presets.Save(new ImagingPreset("LRGB", [new("L", 120, 60)]));
        presets.Save(new ImagingPreset("lrgb", [new("L", 60, 10)]));
        Assert.Equal(60, Assert.Single(presets.All).Rows[0].ExposureSeconds);

        presets.Delete("lrgb");
        Assert.Empty(Create().All);
        Assert.Throws<ArgumentException>(() => presets.Delete("lrgb"));
    }

    [Fact]
    public void RefusesWhatAPlanCouldntUse()
    {
        var presets = Create();
        Assert.Throws<ArgumentException>(() => presets.Save(new ImagingPreset(" ", [new("L", 120, 60)])));
        Assert.Throws<ArgumentException>(() => presets.Save(new ImagingPreset("Empty", [])));
        Assert.Throws<ArgumentException>(() => presets.Save(new ImagingPreset("Long", [new("L", 9000, 60)])));
        Assert.Throws<ArgumentException>(() => presets.Save(new ImagingPreset("No rows", null!)));
        Assert.Empty(presets.All);
    }

    [Fact]
    public void AnUnreadableFileIsIgnored()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "imaging-presets.json"), "{ not json");
        Assert.Empty(Create().All);
    }
}
