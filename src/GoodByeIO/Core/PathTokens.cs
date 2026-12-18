using System;

namespace GoodByeIO.Core
{
    /// <summary>Stores per-user paths with %USERPROFILE% so they stay valid for other accounts and computers.</summary>
    public static class PathTokens
    {
        public const string Token = "%USERPROFILE%";

        public static string Collapse(string path, string usersDir)
        {
            var pre = usersDir.TrimEnd('\\') + "\\";
            if (path == null || !path.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) return path;
            var rest = path.Substring(pre.Length);
            int i = rest.IndexOf('\\');
            var who = i < 0 ? rest : rest.Substring(0, i);
            if (who.Equals("Public", StringComparison.OrdinalIgnoreCase)) return path;
            return Token + (i < 0 ? "" : rest.Substring(i));
        }

        public static string Expand(string path, string userProfile)
        {
            if (path == null || !path.StartsWith(Token, StringComparison.OrdinalIgnoreCase)) return path;
            return userProfile == null ? null : userProfile.TrimEnd('\\') + path.Substring(Token.Length);
        }
    }
}
