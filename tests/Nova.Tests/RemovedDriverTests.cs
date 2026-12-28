using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Nova.Core.Equipment;
using Nova.Server.Services;
using Opts = Microsoft.Extensions.Options.Options;

namespace Nova.Tests;

/// <summary>Device choices and profiles once the driver behind a device is removed, and what "automatic" picks for the weather.</summary>
public sealed class RemovedDriverTests : IDisposable
{
    private const string Mount = "LX200 OnStep", MountDriver = "indi_lx200_OnStep";
    private const string Camera = "ZWO CCD ASI2600MM Pro", GuideCamera = "ZWO CCD ASI120MM Mini", CameraDriver = "indi_asi_ccd";
    private const int MountAndWeather = 1 | 1 << 7, Ccd = 1 << 1, Weather = 1 << 7;

    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "nova-removed-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<IDisposable> _servers = [];

    public void Dispose()
    {
        foreach (var server in _servers) server.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public async Task RemovingADriverForgetsItsDevicesAndLeavesTheRest()
    {
        var s = await StartAsync([MountDriver, CameraDriver], (Mount, MountDriver, MountAndWeather), (Camera, CameraDriver, Ccd));
        await s.Equipment.SelectAsync(DeviceKind.Camera, Camera, default);
        await s.Equipment.SelectAsync(DeviceKind.Mount, Mount, default);

        await s.Drivers.ApplyAsync([MountDriver], default);

        Assert.Equal(EquipmentSelection.None, s.Equipment.Selection.Camera);
        Assert.Equal(Mount, s.Equipment.Selection.Mount);
        Assert.Null(s.Equipment.Selection.Focuser); // automatic stays automatic
    }

    [Fact]
    public async Task AProfileLeavesOutADeviceWhoseDriverIsGoneButKeepsAnUnpluggedOne()
    {
        var s = await StartAsync([MountDriver, CameraDriver],
            (Mount, MountDriver, MountAndWeather), (Camera, CameraDriver, Ccd), (GuideCamera, CameraDriver, Ccd));
        await s.Equipment.SelectAsync(DeviceKind.Camera, Camera, default);

        // Unplugged, with the driver still showing the guide camera; also after NOVA restarts without ever seeing it.
        await s.Server.RemoveAsync(Camera);
        await WaitAsync(() => s.Equipment.Provider.Devices.All(d => d.Name != Camera));
        Assert.Equal(Camera, s.Profiles.Save("Unplugged", null).Devices.Camera);
        var again = await StartAsync([MountDriver, CameraDriver], (Mount, MountDriver, MountAndWeather), (GuideCamera, CameraDriver, Ccd));
        Assert.Equal(Camera, again.Profiles.Save("Unplugged", null).Devices.Camera);

        // The driver taken out of indi.env by hand, so nothing cleared the choice.
        WriteEnv([MountDriver]);
        Assert.Equal(EquipmentSelection.None, again.Profiles.Save("Removed", null).Devices.Camera);
    }

    [Fact]
    public async Task ADeviceFromBeforeDriversWereRememberedGoesOnceEveryDriverShowsItsDevice()
    {
        // As an older version left it: chosen, with its driver long gone.
        Directory.CreateDirectory(Path.Combine(_root, "config"));
        File.WriteAllText(Path.Combine(_root, "config", "equipment.indi.json"), $$"""{"Camera":"{{Camera}}"}""");

        // A chosen driver showing nothing may be the unplugged camera's: keep it.
        var unsure = await StartAsync([MountDriver, CameraDriver], (Mount, MountDriver, MountAndWeather));
        Assert.Equal(Camera, unsure.Profiles.Save("Mine", null).Devices.Camera);

        var sure = await StartAsync([MountDriver], (Mount, MountDriver, MountAndWeather));
        Assert.Equal(Camera, sure.Equipment.Selection.Camera);
        Assert.Equal(EquipmentSelection.None, sure.Profiles.Save("Mine", null).Devices.Camera);
    }

    [Fact]
    public async Task LoadingAnOldProfileLeavesOutDevicesItHasNoDriverFor()
    {
        var s = await StartAsync([MountDriver, CameraDriver], (Mount, MountDriver, MountAndWeather), (Camera, CameraDriver, Ccd));
        await s.Equipment.SelectAsync(DeviceKind.Camera, Camera, default);
        s.Profiles.Save("Old", null);
        var file = Path.Combine(_root, "config", "equipment-profiles.indi.json");
        var text = File.ReadAllText(file);
        Assert.Contains(CameraDriver, text);
        File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(text, $@",\s*""{CameraDriver}""", ""));

        var again = await StartAsync([MountDriver, CameraDriver], (Mount, MountDriver, MountAndWeather), (Camera, CameraDriver, Ccd));
        Assert.Equal([MountDriver], again.Profiles.Status.Profiles.Single().Drivers!);
        await again.Profiles.LoadAsync("Old", default);
        Assert.Equal(EquipmentSelection.None, again.Equipment.Selection.Camera);
        Assert.Equal(Mount, again.Equipment.Selection.Mount);
    }

    [Fact]
    public async Task AutomaticWeatherIsNeverAMountButItCanBeChosen()
    {
        var s = await StartAsync([MountDriver], (Mount, MountDriver, MountAndWeather));
        Assert.Null(s.Equipment.Weather);
        await s.Equipment.SelectAsync(DeviceKind.Weather, Mount, default);
        Assert.Equal(Mount, s.Equipment.Weather!.Name);

        await s.Equipment.SelectAsync(DeviceKind.Weather, null, default);
        await s.Server.DefineAsync("Weather Watcher", "indi_watcher_weather", Weather);
        await WaitAsync(() => s.Equipment.Weather is not null);
        Assert.Equal("Weather Watcher", s.Equipment.Weather!.Name);
    }

    private sealed record Nova(EquipmentService Equipment, DriverSetupService Drivers, EquipmentProfileService Profiles, Server Server);

    private void WriteEnv(string[] drivers) => File.WriteAllText(Path.Combine(_root, "indi.env"), $"INDI_DRIVERS=\"{string.Join(' ', drivers)}\"\n");

    private async Task<Nova> StartAsync(string[] drivers, params (string Name, string Driver, int Kinds)[] devices)
    {
        WriteEnv(drivers);
        foreach (var driver in new[] { MountDriver, CameraDriver }) File.WriteAllText(Path.Combine(_root, driver), "");
        var control = Path.Combine(_root, "control"); // indiserver's pipe; what's written to it doesn't matter here
        File.WriteAllText(control, "");
        var server = new Server();
        _servers.Add(server);
        var options = Opts.Create(new NovaOptions
        {
            Backend = "Indi", IndiHost = "127.0.0.1", IndiPort = server.Port, IndiControlFifo = control, Phd2AutoConnect = false,
            ConfigDirectory = Path.Combine(_root, "config"), IndiEnvFile = Path.Combine(_root, "indi.env"),
            IndiDriversFolder = _root, IndiBinFolders = [_root],
        });
        var log = new ActivityLog(new NullHubContext(), NullLogger<ActivityLog>.Instance);
        var equipment = new EquipmentService(options, log);
        var setup = new DriverSetupService(equipment, options, log);
        var guider = new NovaGuider(equipment, new OpticsService(equipment, options, log), options, log);
        var profiles = new EquipmentProfileService(equipment, setup, new MountBluetoothService(equipment, options, log),
            new GuiderService(options, log, guider), guider, options, log);
        await equipment.EnsureProviderConnectedAsync(default);
        foreach (var (name, driver, kinds) in devices) await server.DefineAsync(name, driver, kinds);
        await WaitAsync(() => devices.All(d => equipment.DriverOf(d.Name) == d.Driver && equipment.Provider.Devices.Any(p => p.Name == d.Name)));
        return new Nova(equipment, setup, profiles, server);
    }

    private static async Task WaitAsync(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++) await Task.Delay(25);
        Assert.True(done());
    }

    /// <summary>Just enough of indiserver: devices come and go when told.</summary>
    private sealed class Server : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Task<TcpClient> _client;

        public Server()
        {
            _listener.Start();
            _client = _listener.AcceptTcpClientAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public Task DefineAsync(string device, string driver, int kinds) => SendAsync(
            $"""<defTextVector device="{device}" name="DRIVER_INFO" state="Idle" perm="ro"><defText name="DRIVER_EXEC">{driver}</defText><defText name="DRIVER_INTERFACE">{kinds}</defText></defTextVector>""");

        public Task RemoveAsync(string device) => SendAsync($"""<delProperty device="{device}"/>""");

        private async Task SendAsync(string xml) => await (await _client).GetStream().WriteAsync(Encoding.UTF8.GetBytes(xml + "\n"));

        public void Dispose()
        {
            if (_client.IsCompletedSuccessfully) _client.Result.Dispose();
            _listener.Stop();
        }
    }
}
