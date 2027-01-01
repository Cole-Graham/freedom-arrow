namespace FreedomArrow.Conquest;
// Team sizes and money, as plain numbers (Lateralus 28 Dec 2026 21:06, thread Lateralus2: "1. Yes 2. No"). No game types: mod/economy-tests checks this file.
static class TeamSizeRule
{
    // a side with fewer players and bots than the other plays as if it had the larger size: starting points, flat income, cards. No upper limit (his answer 2)
    public static float Bonus(int own, int enemy) => own > 0 && enemy > own ? (float)enemy / own : 1f;
    // those who stay share the flat income of those who are away: own = who joined, bots too; nobody left = nothing to share
    public static float Leavers(int own, int away) => away > 0 && away < own ? (float)own / (own - away) : 1f;
    // what to set so that the game pays exactly perSecond x bonus x leavers. native = the game's own multiplier on this PC (NetworkUserRoomStateHandler.IncomeMultiplayer), which it applies to every player here, enemy bots too
    public static float Rate(float perSecond, float bonus, float leavers, float native) => perSecond * bonus * leavers / (native > 0f ? native : 1f);
}
// Time a slow PC loses. The game counts at most 0.1 s for a frame, so under 10 frames a second its clock falls behind and the income of that PC with it (20 of 230 hosts of matches against the AI on 31 Dec 2026, the worst lost a third). Players are paid for
// the lost time at the next income tick; bots are not: more bot money is more units and a slower PC (Lateralus 31 Dec 2026 22:44: "yeah do it for players only")
sealed class CutTime
{
    public const float Limit = 5f;   // seconds of one frame at most: in a long freeze the server may share the income with the team already
    float lost;
    // real = the true length of the frame, game = what the game counted, scale = the speed of the battle, 0 while it is paused
    public void Frame(float real, float game, float scale) { if (scale > 0f && real > game) lost += Math.Max(0f, Math.Min(real, Limit) - game) * scale; }
    public float Take() { float l = lost; lost = 0f; return l; }
}
