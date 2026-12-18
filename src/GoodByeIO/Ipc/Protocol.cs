using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace GoodByeIO.Ipc
{
    public static class Cmd
    {
        public const string Status = "status", Setup = "setup", Auth = "auth", Verify = "verify", Unlock = "unlock",
            Recover = "recover", Devices = "devices", Checks = "checks", Log = "log", ClearLog = "clearlog",
            Activate = "activate", Deactivate = "deactivate", Apply = "apply", Settings = "settings",
            ChangePassword = "changepw", RegenRecovery = "regenrecovery", Drives = "drives",
            PrepareKey = "preparekey", RemoveKey = "removekey", Uninstall = "uninstall",
            Users = "users", CreateUser = "createuser", DeleteUser = "deleteuser", SetRole = "setrole",
            StopService = "stopservice", Update = "update", GetProfile = "getprofile", Apps = "apps",
            CreateMaster = "createmaster", RemoveMaster = "removemaster", UseKey = "usekey", Sessions = "sessions", InspectConfig = "inspectconfig", ImportConfig = "importconfig";
    }

    public static class Err
    {
        public const string Auth = "auth", Wrong = "wrong", Locked = "locked", NotSet = "notset", Already = "already",
            Active = "active", Empty = "empty", Unknown = "unknown", Partial = "partial", Usb = "usb", Internal = "internal",
            NoService = "noservice", Forbidden = "forbidden";
    }

    [DataContract] public class SettingsDto
    {
        [DataMember] public bool StartWithWindows;
        [DataMember] public bool Tamper;
    }

    [DataContract] public class StatusDto
    {
        [DataMember] public bool Active;
        [DataMember] public bool PasswordSet;
        [DataMember] public bool HasRecovery;
        [DataMember] public bool SessionLocked;
        [DataMember] public ProfileDto Profile; // restrictions applying to the calling user
        [DataMember] public SettingsDto Settings;
        [DataMember] public bool DeviceControlSupported;
        [DataMember] public bool UsbKeyConfigured;
        [DataMember] public int LockRemainingSec;
        [DataMember] public string Version;
        [DataMember] public string Role;
        [DataMember] public bool Monitoring;
        [DataMember] public bool KeyOffer;
        [DataMember] public bool Paused;   // paused because the key is plugged in
        [DataMember] public int ResumeId;  // increases each time the key is removed and protection comes back
        [DataMember] public int KeyOfferId;
        [DataMember] public int KeyAnsweredId; // the last insertion the user has answered
        [DataMember] public int ViolationId;
        [DataMember] public string ViolationKind;
        [DataMember] public string ActiveSid;
    }

    [DataContract] public class DeviceDto
    {
        [DataMember] public string Id;
        [DataMember] public string Name;
        [DataMember] public string Category;
        [DataMember] public bool IsHid;
        [DataMember] public bool Disabled;
    }

    [DataContract] public class CheckDto
    {
        [DataMember] public string Category;
        [DataMember] public string Item;
        [DataMember] public string Expected;
        [DataMember] public string Actual;
        [DataMember] public bool Ok;
    }

    [DataContract] public class LogDto
    {
        [DataMember] public string Time;
        [DataMember] public string Level;
        [DataMember] public string Message;
    }

    [DataContract] public class UserDto
    {
        [DataMember] public string Name;
        [DataMember] public string Sid;
        [DataMember] public bool Disabled;
        [DataMember] public bool Managed;
        [DataMember] public string Role;
        [DataMember] public bool IsCurrent; // the administrator making the request
    }

    [DataContract] public class DriveDto
    {
        [DataMember] public string Letter;
        [DataMember] public string Label;
        [DataMember] public string DeviceId;
        [DataMember] public string Size;
        [DataMember] public bool HasMaster; // the drive holds Master USB files
    }

    [DataContract] public class ProfileDto
    {
        [DataMember] public string[] Categories;
        [DataMember] public string[] Devices;
        [DataMember] public string[] Apps;
        [DataMember] public string[] Folders;
        [DataMember] public string[] Drives;
        [DataMember] public bool AllowShell;
        [DataMember] public string[] AllowedDevices;
        [DataMember] public string[] AllowedTools;
    }

    [DataContract] public class AppDto
    {
        [DataMember] public string Name;
        [DataMember] public string Path;
    }

    [DataContract] public class NewUserDto
    {
        [DataMember] public string Name;
        [DataMember] public string Password;
    }

    [DataContract] public class Request
    {
        [DataMember] public string Cmd;
        [DataMember] public string Source; // settings to write to the Master USB: "all", "default" or an account SID
        [DataMember] public string MasterPassword; // password that opens the Master USB configuration
        [DataMember] public string Token;
        [DataMember] public string Password;
        [DataMember] public string NewPassword;
        [DataMember] public string RecoveryKey;
        [DataMember] public ProfileDto Profile;
        [DataMember] public NewUserDto[] NewUsers;
        [DataMember] public SettingsDto Settings;
        [DataMember] public string Drive;
        [DataMember] public string Name;
        [DataMember] public string RoleName;
        [DataMember] public string Sid;
    }

    [DataContract] public class Response
    {
        [DataMember] public bool Ok;
        [DataMember] public bool Final = true;
        [DataMember] public string Error;
        [DataMember] public string Progress;
        [DataMember] public int Failed;
        [DataMember] public string Token;
        [DataMember] public string RecoveryKey;
        [DataMember] public StatusDto Status;
        [DataMember] public DeviceDto[] Devices;
        [DataMember] public CheckDto[] Checks;
        [DataMember] public LogDto[] Log;
        [DataMember] public DriveDto[] Drives;
        [DataMember] public UserDto[] Users;
        [DataMember] public string Sid;
        [DataMember] public ProfileDto Profile;
        [DataMember] public AppDto[] Apps;
        [DataMember] public bool ReplaceAll; // importing changes the restrictions of every account

        public static Response Fail(string err) { return new Response { Ok = false, Error = err }; }
        public static Response Success() { return new Response { Ok = true }; }
        public static Response Step(string key) { return new Response { Ok = true, Final = false, Progress = key }; }
    }

    public static class Json
    {
        public static string Write<T>(T obj)
        {
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(ms, obj);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static T Read<T>(string json)
        {
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(ms);
        }
    }
}
