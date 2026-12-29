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
