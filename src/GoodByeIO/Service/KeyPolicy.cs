namespace GoodByeIO.Service
{
    public static class KeyPolicy
    {
        /// <summary>
        /// Whether the plugged-in key drive (Master USB) must be closed to a restricted user: no reading, no changing.
        /// Yes while protection is on, paused by the key or at the sign-in screen; no for an administrator.
        /// </summary>
        public static bool ShouldClose(bool restrictedUser, bool active, bool paused, bool locked)
        {
            return restrictedUser && (active || paused || locked);
        }
    }
}
