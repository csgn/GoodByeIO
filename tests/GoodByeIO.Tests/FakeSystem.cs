using System;
using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;

public class FakeRegistry : IRegistry
{
    public readonly Dictionary<string, string> Strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, int> _d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> ThrowOnPath = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static string K(string p, string n) { return p + "||" + n; }

    public int? GetDword(string path, string name) { int v; return _d.TryGetValue(K(path, name), out v) ? (int?)v : null; }
    public void SetDword(string path, string name, int value)
    {
        if (ThrowOnPath.Contains(path)) throw new UnauthorizedAccessException("denied " + path);
        _d[K(path, name)] = value;
    }
    public void Delete(string path, string name) { _d.Remove(K(path, name)); Strings.Remove(K(path, name)); }
    public string GetString(string path, string name) { string v; return Strings.TryGetValue(K(path, name), out v) ? v : null; }
    public void SetString(string path, string name, string value) { Strings[K(path, name)] = value; }
    public IReadOnlyList<string> ValueNames(string path)
    {
        var pre = path + "||";
        return _d.Keys.Concat(Strings.Keys).Where(k => k.StartsWith(pre, StringComparison.OrdinalIgnoreCase))
            .Select(k => k.Substring(pre.Length)).Distinct().ToList();
    }
}

public class FakeServices : IServices
{
    public readonly HashSet<string> Present = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Spooler", "bthserv", "Audiosrv", "AudioEndpointBuilder" };
    public readonly HashSet<string> Running = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Spooler", "bthserv", "Audiosrv", "AudioEndpointBuilder" };
    public bool Exists(string n) { return Present.Contains(n); }
    public bool IsRunning(string n) { return Running.Contains(n); }
    public void Stop(string n) { Running.Remove(n); }
    public void Start(string n) { Running.Add(n); }
}

public class FakeDevices : IDeviceControl
{
    public bool Supported = true;
    public readonly List<DeviceInfo> Devices = new List<DeviceInfo>();
    public bool IsSupported { get { return Supported; } }
    public IReadOnlyList<DeviceInfo> List() { return Devices.ToList(); }
    public bool Disable(string id) { var d = Devices.FirstOrDefault(x => x.InstanceId == id); if (d == null) return false; d.Disabled = true; return true; }
    public bool Enable(string id) { var d = Devices.FirstOrDefault(x => x.InstanceId == id); if (d == null) return false; d.Disabled = false; return true; }
}
