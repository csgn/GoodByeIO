using System.Collections.Generic;

namespace GoodByeIO.Core
{
    public interface IRegistry
    {
        int? GetDword(string path, string name);
        void SetDword(string path, string name, int value);
        void Delete(string path, string name);
        string GetString(string path, string name);
        void SetString(string path, string name, string value);
        IReadOnlyList<string> ValueNames(string path);
    }

    public interface IServices
    {
        bool Exists(string name);
        bool IsRunning(string name);
        void Stop(string name);
        void Start(string name);
    }

    public class DeviceInfo
    {
        public string InstanceId;
        public string Name;
        public Category? Category; // null = HID / other
        public bool IsHid;
        public bool Disabled;
    }

    public interface IDeviceControl
    {
        bool IsSupported { get; }
        IReadOnlyList<DeviceInfo> List();
        bool Disable(string instanceId);
        bool Enable(string instanceId);
    }

    public class CheckRow
    {
        public Category Category;
        public string Item;
        public string Expected;
        public string Actual;
        public bool Ok;
    }

    public class ApplyResult
    {
        public bool Success { get { return Failed == 0; } }
        public int Failed;
    }
}
