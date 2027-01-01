using System.Net.Http;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// The server's numbers that count from the first second of a "vs AI ChatGPT" match: the starting points and the income of each bot on the general's side (Lateralus 28 Dec 2026, 20:43, thread 1568104480459722894: "For the server-side bot income, we should
// probably do it properly"; before, a number came with the general's first answer, after the starting points were paid and the opening was planned).
// - The host asks the matchmaking server (hub Program.cs /ai/numbers -> tools/ai-general/bridge.py, tune.json) while his lobby is open, every 30 s (VsAiLobby.Record), so the answer is there before the map loads. A guest does not ask: the bots buy with
//   the points on the host's PC, and a PC never sends the points of a bot.
// - start_factor: UnevenStart.cs ApplyGptStart. income_factor: Commander.GeneralReset; from the general's first answer on it follows his answers (Tune.Read).
// - quick_mortar_deck: Commander.BuildDeck (Virgil V808). No answer: 0, decks are drawn as always.
// - No answer, an old server or a wrong number: VsAiLobby.GptStart and GptIncome, as in every build until now. No hook.
static class StartNumbers
{
    static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(5)};
    static volatile string answer="",problem="";static float askedAt=-999f;static string said="";
    static int round;   // an answer that comes after Forget is not taken
    internal static void Ask()
    {
        Say();float now=Time.unscaledTime;if(now-askedAt<30f)return;askedAt=now;string url=Commander.AiRoot+"/numbers";int mine=round;
        _=Task.Run(async()=>
        {
            try{string t=await http.GetStringAsync(url).ConfigureAwait(false);if(t.Length>2000)throw new InvalidDataException("answer too long");if(mine==round){answer=t;problem="";}}
            catch(Exception e){if(mine==round)problem=(e.InnerException??e).Message;}   // the last answer stays
        });
    }
    // this PC does not host the match after all (VsAiLobby.Forget)
    internal static void Forget(){round++;answer=problem=said="";askedAt=-999f;}
    static void Say()
    {
        string s=answer!=""?FormattableString.Invariant($"start x {Start}, income x {Income}"):problem!=""?$"none ({problem}): start x {VsAiLobby.GptStart}, income x {VsAiLobby.GptIncome}":"";
        if(s==""||s==said)return;said=s;MelonLogger.Msg("FREEDOM_ARROW_START_NUMBERS of the server for the general's side: "+s);
    }
    internal static float Start=>Tune.One(answer,Tune.StartFactor)??VsAiLobby.GptStart;
    internal static bool QuickMortarDeck=>Tune.One(answer,Tune.QuickMortarDeck) is >=.5f;   // Commander.BuildDeck
    internal static float Income=>Tune.One(answer,Tune.IncomeFactor)??VsAiLobby.GptIncome;
}
