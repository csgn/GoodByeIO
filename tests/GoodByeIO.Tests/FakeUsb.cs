using System.Collections.Generic;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

public class FakeUsb : IUsbKeyService
{
    public List<DriveDto> Drives = new List<DriveDto> { new DriveDto { Letter = "E:", Label = "KEY", DeviceId = @"USB\VID_1&PID_2\SER", Size = "8 GB" } };
    public void Disarm() { }
    public int Reconnects;
    public void Reconnect() { Reconnects++; }
    public bool KeyReady { get; set; }
    public int KeyOfferId { get; set; }
    public IReadOnlyList<DriveDto> ListDrives() { return Drives; }
    public bool Prepare(string letter, out string deviceId, out string hash)
    {
        var d = Drives.Find(x => x.Letter == letter);
        deviceId = d == null ? null : d.DeviceId; hash = d == null ? null : "HASH";
        return d != null;
    }
}
