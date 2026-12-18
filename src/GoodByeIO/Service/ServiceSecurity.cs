using System;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>Access rights of the service and its settings key: while protected, Administrators cannot stop or change them.</summary>
    public static class ServiceSecurity
    {
        public const string ServiceName = "GoodByeIO";
        const string DefaultSddl = "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)";
        const string ProtectedSddl = "D:(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;SY)(A;;CCLCSWRPLOCRRC;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)";

        public static void Apply(bool protect, Logger log)
        {
            try
            {
                var psi = new ProcessStartInfo("sc.exe", "sdset " + ServiceName + " " + (protect ? ProtectedSddl : DefaultSddl)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(10000); }
            }
            catch (Exception ex) { log.Error("Service DACL update failed: " + ex.Message); }
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = b.CreateSubKey(@"SOFTWARE\GoodByeIO", RegistryKeyPermissionCheck.ReadWriteSubTree))
                {
                    var sec = new RegistrySecurity();
                    sec.SetAccessRuleProtection(true, false);
                    var inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
                    sec.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), RegistryRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
                    sec.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                        protect ? RegistryRights.ReadKey : RegistryRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
                    k.SetAccessControl(sec);
                }
            }
            catch (Exception ex) { log.Error("Settings key ACL update failed: " + ex.Message); }
        }
    }
}
