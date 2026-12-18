using System;
using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    public enum Role { Admin, Viewer, Blocked }

    /// <summary>
    /// Windows account (SID) -> role, stored under HKLM\SOFTWARE\GoodByeIO\Roles.
    /// With no role assigned at all (legacy) everyone is Admin; once any role is assigned
    /// (strict) every unassigned SID is Viewer (restricted). Admin is exempt from restrictions.
    /// </summary>
    public class RoleStore
    {
        public const string RolesPath = @"SOFTWARE\GoodByeIO\Roles";
        readonly IRegistry _reg;

        public RoleStore(IRegistry reg) { _reg = reg; }

        public bool IsConfigured { get { return _reg.ValueNames(RolesPath).Count > 0; } }

        public Role GetRole(string sid)
        {
            var v = sid == null ? null : _reg.GetString(RolesPath, sid);
            if (v != null) { Role r; if (Enum.TryParse(v, true, out r)) return r; }
            return IsConfigured ? Role.Viewer : Role.Admin;
        }

        public void SetRole(string sid, Role role) { _reg.SetString(RolesPath, sid, role.ToString()); }

        public void Remove(string sid) { _reg.Delete(RolesPath, sid); }

        public IReadOnlyList<KeyValuePair<string, Role>> List()
        {
            return _reg.ValueNames(RolesPath).Select(sid =>
            {
                Role r; Enum.TryParse(_reg.GetString(RolesPath, sid) ?? "", true, out r);
                return new KeyValuePair<string, Role>(sid, r);
            }).ToList();
        }
    }
}
