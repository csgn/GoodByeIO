using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;

namespace GoodByeIO.Service
{
    /// <summary>Klasore "reddet" kurali ekler/kaldirir; sirasi bozuk izin listelerini once duzeltir.</summary>
    public static class DenyAcl
    {
        public static void Edit(string path, SecurityIdentifier sid, FileSystemRights rights, bool add)
        {
            var dir = new DirectoryInfo(path);
            var sec = dir.GetAccessControl(AccessControlSections.Access);
            if (!sec.AreAccessRulesCanonical) sec = Canonical(sec); // .NET sirasi bozuk listeyi degistirmeyi reddeder
            var rule = new FileSystemAccessRule(sid, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny);
            if (add) sec.AddAccessRule(rule); else sec.RemoveAccessRule(rule);
            dir.SetAccessControl(sec);
        }

        // Windows'un bekledigi sira: acik reddet, acik izin ver, sonra miras alinanlar.
        static DirectorySecurity Canonical(DirectorySecurity sec)
        {
            var raw = new RawSecurityDescriptor(sec.GetSecurityDescriptorBinaryForm(), 0);
            var aces = raw.DiscretionaryAcl.Cast<GenericAce>().OrderBy(a =>
                a.IsInherited ? 2 : a.AceType == AceType.AccessDenied || a.AceType == AceType.AccessDeniedObject ? 0 : 1).ToList();
            var acl = new RawAcl(raw.DiscretionaryAcl.Revision, aces.Count);
            for (int i = 0; i < aces.Count; i++) acl.InsertAce(i, aces[i]);
            raw.DiscretionaryAcl = acl;
            var bytes = new byte[raw.BinaryLength];
            raw.GetBinaryForm(bytes, 0);
            var res = new DirectorySecurity();
            res.SetSecurityDescriptorBinaryForm(bytes, AccessControlSections.Access);
            return res;
        }
    }
}
