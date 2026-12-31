using MelonLoader;
namespace FreedomArrow;
// The address of our server (Osama 30 and 31 Dec 2026, thread 1573418243715113213, "can we build a fix for him"): an internet provider's or router's web
// protection answered for freedomarrow.app in our place, so the player could install the mod but never got into the lobbies. The launcher (1.1.28) tests
// the connection before PLAY; when only the second address gets through, it starts the game with FREEDOM_ARROW_MIRROR=1. That address is our own Worker
// fa-mirror, which passes the same paths to the same servers. No other address can be given here.
static class FaSite
{
    const string Main="https://freedomarrow.app",Mirror="https://fa-mirror.freedomarrow.workers.dev";
    public static readonly bool OnMirror=Environment.GetEnvironmentVariable("FREEDOM_ARROW_MIRROR")=="1";
    public static readonly string Root=OnMirror?Mirror:Main;
    public static readonly string[] Roots={Main,Mirror};
    public static void Log()=>MelonLogger.Msg($"FREEDOM_ARROW_SITE: {Root}{(OnMirror?" (the launcher could not reach freedomarrow.app)":"")}");
}
