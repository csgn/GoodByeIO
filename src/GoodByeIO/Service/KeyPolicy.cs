namespace GoodByeIO.Service
{
    public static class KeyPolicy
    {
        /// <summary>
        /// Takili anahtar bellegi (Master USB) kisitli kullaniciya kapatilmali mi: icerigi okunamamali, degistirilememeli.
        /// Koruma acikken, anahtarla duraklatilmisken ve giris ekraninda evet; yonetici icin hayir.
        /// </summary>
        public static bool ShouldClose(bool restrictedUser, bool active, bool paused, bool locked)
        {
            return restrictedUser && (active || paused || locked);
        }
    }
}
