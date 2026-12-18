using System;
using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

public class FakeUserManager : IUserManager
{
    public readonly List<UserDto> Users = new List<UserDto>();
    readonly HashSet<string> _managed = new HashSet<string>();

    public IReadOnlyList<UserDto> ListLocalUsers()
    {
        foreach (var u in Users) u.Managed = _managed.Contains(u.Sid);
        return Users.ToList();
    }
    public bool Create(string name, string password, out string sid)
    {
        sid = "S-NEW-" + name;
        Users.Add(new UserDto { Name = name, Sid = sid });
        MarkManaged(sid);
        return true;
    }
    public bool Delete(string sid)
    {
        if (!IsManaged(sid)) return false;
        Users.RemoveAll(u => u.Sid == sid); _managed.Remove(sid); return true;
    }
    public bool IsManaged(string sid) { return _managed.Contains(sid); }
    public void MarkManaged(string sid) { _managed.Add(sid); }
}
