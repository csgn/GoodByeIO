using System;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Installation is allowed only once the user has accepted the agreement.</summary>
    public static class Agreement
    {
        public const string AcceptFlag = "--accept-license";
        public const string InstallArguments = "--install " + AcceptFlag;

        public static bool Accepted(string[] args)
        {
            return args.Any(a => string.Equals(a, AcceptFlag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
