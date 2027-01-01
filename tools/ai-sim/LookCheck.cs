// "look": which scout looks at a zone nobody has looked at, and when its trip is over (AiLook.cs; Virgil V920, 1 Jan 2027). It checks the choice, not how many scouts come back: only a match shows that.
using FreedomArrow;
static class LookCheck
{
    internal static int Run()
    {
        int bad = 0, n = 0; void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL " + what); } }
        AiLook.Place P(int id, float x = 0, float z = 2000, int points = 4, int owner = -1, int looked = -1, bool going = false) => new() { Id = id, X = x, Z = z, Points = points, Owner = owner, Looked = looked, Going = going };
        AiLook.Scout S(int unit, float x = 0, float z = 0, bool drives = true, bool free = true, int bot = 8) => new() { Unit = unit, Bot = bot, X = x, Z = z, Cost = 60, Drives = drives, Free = free };
        List<AiLook.Place> L(params AiLook.Place[] l) => l.ToList(); List<AiLook.Scout> T(params AiLook.Scout[] l) => l.ToList(); var two = T(S(1), S(2, 0, 500, bot: 9));
        bool Goes(float age, List<AiLook.Place> p, List<AiLook.Scout> s) => new AiLook().Start(age, p, s);
        var a = new AiLook(); Check("two scouts: the nearer one goes", a.Start(420, L(P(5)), two) && a is { Unit: 2, Bot: 9, Zone: 5, Way: 1500 }); Check("one trip at a time", !a.Start(500, L(P(5), P(6)), T(S(1), S(3))));
        Check("before 420 s nobody", !Goes(419, L(P(5)), two)); Check("one scout stays with the groups", !Goes(600, L(P(5)), T(S(1)))); Check("only a helicopter: nobody", !Goes(600, L(P(5)), T(S(1, drives: false))));
        Check("two helicopters: nobody", !Goes(600, L(P(5)), T(S(1, drives: false), S(2, drives: false)))); a = new AiLook(); Check("a helicopter stays, the vehicle goes, however far", a.Start(600, L(P(5)), T(S(1, 0, 1900, drives: false), S(2, 0, -4000))) && a.Unit == 2);
        Check("the other one is in repair: nobody", !Goes(600, L(P(5)), T(S(1), S(2, free: false)))); a = new AiLook(); Check("the nearest is in repair, two others: the next one goes", a.Start(600, L(P(5)), T(S(1, 0, 1500, free: false), S(2), S(3, 0, 700))) && a.Unit == 3);
        Check("a group goes there: nobody", !Goes(600, L(P(5, going: true)), two)); Check("ours: nobody", !Goes(600, L(P(5, owner: 1)), two)); Check("nobody's zone counts as not ours", Goes(600, L(P(5, owner: 0)), two)); Check("under 4 points: nobody", !Goes(600, L(P(5, points: 3)), two));
        Check("looked at 599 s ago: nobody", !Goes(900, L(P(5, looked: 599)), two)); Check("600 s ago: somebody", Goes(900, L(P(5, looked: 600)), two));
        a = new AiLook(); Check("of two zones the nearest pair", a.Start(600, L(P(5), P(6, 0, 1200, points: 8)), two) && a is { Zone: 6, Unit: 2 }); a = new AiLook(); Check("as far: the dearer zone", a.Start(600, L(P(5, 100, 500), P(6, -100, 500, points: 8)), two) && a.Zone == 6);
        // the end
        AiLook Out(float at = 600) { var l = new AiLook(); l.Start(at, L(P(5)), two); return l; }
        a = Out(); Check("on its way: it goes on", a.End(700, L(P(5)), true, (0, 900)) == "" && a.On && a.Nearest == 1100); Check("looked at: done", a.End(760, L(P(5, looked: 0)), true, (0, 1400)) == "looked at" && !a.On && a.Nearest == 600);
        Check("another zone may be next at once", a.Start(761, L(P(5, looked: 1), P(6)), two)); a = Out(); Check("a look of long ago is none", a.End(700, L(P(5, looked: 650)), true, (0, 900)) == "");
        a = Out(); Check("419 s: it goes on", a.End(1019, L(P(5)), true, (0, 900)) == ""); Check("420 s: time over", a.End(1020, L(P(5)), true, null) == "time over" && !a.On); Check("then the zone is quiet", !a.Start(1619, L(P(5)), two)); Check("another zone is not", a.Start(1619, L(P(5), P(6, 0, 9000)), two) && a.Zone == 6);
        a = Out(); a.End(1020, L(P(5)), true, null); Check("after 600 s it gets a scout again", a.Start(1620, L(P(5)), two)); a = Out(); Check("lost: over, and quiet", a.End(650, L(P(5)), false, null) == "lost" && !a.Start(1249, L(P(5)), two) && a.Start(1250, L(P(5)), two));
        a = Out(); Check("lost in the moment it saw it: it was worth it", a.End(650, L(P(5, looked: 1)), false, null) == "looked at"); a = Out(); a.Stop(); Check("switched off: over, not quiet", !a.On && a.Start(610, L(P(5)), two));
        // off is off
        Check("look_zone is 0 when nobody sends it", Tune.LookZone.Today == 0f && Tune.LookZone.Value == 0f); Check("only the general's team has the rule", AiRules.LookZone.On(true) && !AiRules.LookZone.On(false));
        Console.WriteLine($"look: {n - bad} of {n} passed"); return bad == 0 ? 0 : 1;
    }
}
