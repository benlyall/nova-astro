using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Nova.Server.Services;

/// <summary>A target's frames under a name ("LRGB broadband"), to fill in another target's with.</summary>
public sealed record ImagingPreset(string Name, IReadOnlyList<SequenceRow> Rows, SequenceOrder Order = SequenceOrder.ByRow);

/// <summary>
/// The Plan tab's imaging presets: only the frames and their order, never a target, its times or the night's settings
/// (saved plans keep those). In ~/.config/nova/imaging-presets.json, so every browser has them.
/// </summary>
public sealed class ImagingPresetService
{
    private const int MaxRows = 100;

    private readonly ActivityLog _log;
    private readonly string _file;
    private readonly object _sync = new();
    private readonly List<ImagingPreset> _presets;

    public ImagingPresetService(IOptions<NovaOptions> options, ActivityLog log)
    {
        _log = log;
        _file = Path.Combine(options.Value.ResolveConfigDirectory(), "imaging-presets.json");
        _presets = Load();
    }

    /// <summary>Every preset, by name.</summary>
    public IReadOnlyList<ImagingPreset> All
    {
        get
        {
            lock (_sync) return _presets.ToList();
        }
    }

    /// <summary>Saves a preset, replacing one of the same name.</summary>
    /// <exception cref="ArgumentException">It has no name, or its frames can't be used.</exception>
    public void Save(ImagingPreset preset)
    {
        var name = preset.Name?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("Give the preset a name");
        if (name.Length > 60) throw new ArgumentException("Preset names can be at most 60 characters");
        if (preset.Rows is null || preset.Rows.Any(r => r is null)) throw new ArgumentException("Add at least one row of frames");
        if (preset.Rows.Count > MaxRows) throw new ArgumentException($"A preset can have at most {MaxRows} rows");
        // The same checks as a plan's frames.
        var plan = new Sequence("", null, new SequenceStart(CoolCamera: false, CenterTarget: false), [],
            Targets: [new SequenceTargetPlan(null, preset.Rows.ToList(), preset.Order)]);
        if (plan.Validate() is { } problem) throw new ArgumentException(problem);

        lock (_sync)
        {
            _presets.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            _presets.Add(preset with { Name = name });
            _presets.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            Write();
        }
        _log.Info($"Imaging preset '{name}' saved");
    }

    public void Delete(string name)
    {
        lock (_sync)
        {
            if (_presets.RemoveAll(p => p.Name == name) == 0) throw new ArgumentException($"There's no imaging preset '{name}'");
            Write();
        }
        _log.Info($"Imaging preset '{name}' deleted");
    }

    private List<ImagingPreset> Load()
    {
        try
        {
            if (File.Exists(_file))
                return (JsonSerializer.Deserialize<List<ImagingPreset>>(File.ReadAllText(_file), Sequence.Json) ?? [])
                    .Where(p => p is { Name: not null, Rows: not null }).ToList();
        }
        catch (Exception ex)
        {
            _log.Warn($"Ignoring unreadable {_file}: {ex.Message}");
        }
        return [];
    }

    private void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_presets, Sequence.Json));
        }
        catch (Exception ex)
        {
            _log.Error($"Could not save {_file}", ex);
        }
    }
}
