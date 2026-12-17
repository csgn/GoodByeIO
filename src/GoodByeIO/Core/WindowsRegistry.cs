using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace GoodByeIO.Core
{
    public class WindowsRegistry : IRegistry
    {
        static RegistryKey Base() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public int? GetDword(string path, string name)
        {
            using (var b = Base()) using (var k = b.OpenSubKey(path))
            {
                var v = k == null ? null : k.GetValue(name);
                return v is int ? (int?)(int)v : null;
            }
        }

        public void SetDword(string path, string name, int value)
        {
            using (var b = Base()) using (var k = b.CreateSubKey(path))
                k.SetValue(name, value, RegistryValueKind.DWord);
        }

        public void Delete(string path, string name)
        {
            using (var b = Base()) using (var k = b.OpenSubKey(path, true))
                if (k != null) k.DeleteValue(name, false);
        }

        public string GetString(string path, string name)
        {
            using (var b = Base()) using (var k = b.OpenSubKey(path))
                return k == null ? null : k.GetValue(name) as string;
        }

        public void SetString(string path, string name, string value)
        {
            using (var b = Base()) using (var k = b.CreateSubKey(path))
                k.SetValue(name, value, RegistryValueKind.String);
        }

        public IReadOnlyList<string> ValueNames(string path)
        {
            using (var b = Base()) using (var k = b.OpenSubKey(path))
                return k == null ? new List<string>() : k.GetValueNames().ToList();
        }
    }
}
