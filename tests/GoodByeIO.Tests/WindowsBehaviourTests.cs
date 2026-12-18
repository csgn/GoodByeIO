using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using GoodByeIO.Core;
using GoodByeIO.Service;
using Xunit;

// Bugs that depend on real Windows behaviour: WMI query, SCM start type, a non-canonical permission list.
public class WindowsBehaviourTests
{
    [Fact]
    public void DriveQuery_WorksWithRealDiskIds_AndFindsTheSystemDrive()
    {
        var letters = new System.Collections.Generic.List<string>();
        using (var disks = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_DiskDrive"))
            foreach (ManagementObject d in disks.Get())
                letters.AddRange(DriveQuery.LogicalDisks((string)d["DeviceID"]).Select(x => x.Key));
        Assert.Contains(Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\'), letters);
    }

    [Theory]
    [InlineData(2, "auto")]
    [InlineData(3, "demand")]
    [InlineData(4, "disabled")]
    [InlineData(null, null)]
    [InlineData(0, null)]
    public void StartType_IsMappedForServiceManager(int? start, string expected)
    {
        Assert.Equal(expected, WindowsServices.ScStartType(start));
    }

    [Fact]
    public void DenyRule_CanBeAddedAndRemoved_EvenWhenAclIsNotCanonical()
    {
        var dir = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "gbio-acl-" + Guid.NewGuid().ToString("N")));
        dir.Create();
        var me = WindowsIdentity.GetCurrent().User.Value;
        var guests = new SecurityIdentifier(WellKnownSidType.BuiltinGuestsSid, null);
        var broken = new DirectorySecurity();
        broken.SetSecurityDescriptorSddlForm("D:P(A;OICI;FA;;;" + me + ")(D;OICI;CC;;;BU)", AccessControlSections.Access);
        // The denied group is one added to an allow that is removed right after, so we do not lock ourselves out.
        dir.SetAccessControl(broken);
        try
        {
            Assert.False(dir.GetAccessControl(AccessControlSections.Access).AreAccessRulesCanonical);
            Func<int> denies = () => dir.GetAccessControl(AccessControlSections.Access).GetAccessRules(true, false, typeof(SecurityIdentifier))
                .Cast<FileSystemAccessRule>().Count(r => r.IdentityReference.Equals(guests) && r.AccessControlType == AccessControlType.Deny);

            DenyAcl.Edit(dir.FullName, guests, FileSystemRights.ListDirectory, true);
            Assert.Equal(1, denies());
            DenyAcl.Edit(dir.FullName, guests, FileSystemRights.ListDirectory, false);
            Assert.Equal(0, denies());
        }
        finally
        {
            var open = new DirectorySecurity();
            open.SetSecurityDescriptorSddlForm("D:P(A;OICI;FA;;;" + me + ")", AccessControlSections.Access);
            dir.SetAccessControl(open);
            dir.Delete(true);
        }
    }
}
