using BAModManager.Core;
int bad = 0; string? user = null; bool answer = true; int asked = 0; bool wipe = false;
var clouds = new Dictionary<string, Dictionary<string, string>>(); var log = new List<string>();
DeckSync.Account = () => user; DeckSync.Choice? pick = DeckSync.Choice.Both; DeckSync.Offer? offer = null;
DeckSync.Choose = o => { asked++; offer = o; return pick; };
string D() => TestFolder.Decks!;
void Write(string rel, string text) { var p = Path.Combine(D(), rel + ".dek"); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, text); }
Dictionary<string, string> Read() => Directory.GetFiles(D(), "*.dek", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(D(), f)[..^4].Replace('\\', '/'), File.ReadAllText);
string Show() => string.Join(" ", Read().OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value));
void Upload() => clouds[user!] = Read();
void Login(string who) { if (wipe) foreach (var f in Directory.GetFiles(D(), "*.dek", SearchOption.AllDirectories)) File.Delete(f); else if (user != null) foreach (var n in clouds.GetValueOrDefault(user) ?? new()) File.Delete(Path.Combine(D(), n.Key + ".dek")); user = who; foreach (var (n, t) in clouds.GetValueOrDefault(who) ?? new()) Write(n, t); }
void Reset() { TestFolder.Decks = Directory.CreateTempSubdirectory("decks").FullName; AppSettings.FolderPath = Directory.CreateTempSubdirectory("app").FullName; clouds.Clear(); log.Clear(); user = null; answer = true; pick = DeckSync.Choice.Both; asked = 0; }
bool Ask(string q) { asked++; return answer; }
void Launcher() { DeckGuard.AfterModdedSession(log.Add); DeckSync.Run(false, Ask, log.Add); }
void Game(Action play, bool upload = true, bool watched = true) { DeckGuard.BeforeLaunch(true, Ask, log.Add); play(); if (upload) Upload(); if (watched) { DeckGuard.AfterModdedSession(log.Add); DeckSync.Run(true, Ask, log.Add); } }
void Is(string what, string want, int? questions = null) { var got = Show(); bool ok = got == want && (questions == null || asked == questions); if (!ok) { bad++; Console.WriteLine($"FAIL {what}\n   want {want} ({questions})\n   got  {got} ({asked})\n   " + string.Join("\n   ", log)); } else Console.WriteLine("ok   " + what); }

foreach (var up in new[] { true, false })   // does Steam upload what the launcher put in the folder, and does a sign-in take every deck away or only the uploaded ones?
foreach (var w in new[] { true, false })
{
    wipe = w; var u = (up ? "" : ", nothing uploaded") + (w ? ", all wiped" : "");
    Reset(); Login("A"); Write("Van", "v1"); Write("FreedomArrow/Tank", "t1"); Upload(); Launcher(); Is("one account: nothing touched", "FreedomArrow/Tank=t1 Van=v1", 0);
    Login("B"); Is("Steam empties the folder", ""); Launcher(); Is("first switch: asked once, both folders back" + u, "FreedomArrow/Tank=t1 Van=v1", 1);
    Game(() => { Write("FreedomArrow/Tank", "t2"); Write("FreedomArrow/New", "n1"); }, up); Is("edited and new deck as B", "FreedomArrow/New=n1 FreedomArrow/Tank=t2 Van=v1", 1);
    Login("A"); Launcher(); Is("back to A: B's edit wins over A's old cloud copy" + u, "FreedomArrow/New=n1 FreedomArrow/Tank=t2 Van=v1", 1);
    Game(() => File.Delete(Path.Combine(D(), "FreedomArrow/New.dek")), up); Login("B"); Launcher(); Is("a deck deleted as A stays deleted as B" + u, "FreedomArrow/Tank=t2 Van=v1", 1);
    Login("A"); Launcher(); Login("B"); Launcher(); Login("A"); Launcher(); Is("three more switches: nothing doubles" + u, "FreedomArrow/Tank=t2 Van=v1", 1);
}
wipe = true;
// both accounts have their own deck with the same name
Reset(); clouds["B"] = new() { ["FreedomArrow/New battlegroup"] = "bbb", ["FreedomArrow/OnlyB"] = "ob" }; Login("A"); Write("FreedomArrow/New battlegroup", "aaa"); Upload(); Launcher(); Login("B"); Launcher();
Is("same name, other deck: both kept", "FreedomArrow/New battlegroup=bbb FreedomArrow/New battlegroup (2)=aaa FreedomArrow/OnlyB=ob", 1);
Login("A"); Launcher(); Is("... and the same set as A", "FreedomArrow/New battlegroup=bbb FreedomArrow/New battlegroup (2)=aaa FreedomArrow/OnlyB=ob", 1);
Login("C"); Launcher(); Is("a third account: asked too", "FreedomArrow/New battlegroup=bbb FreedomArrow/New battlegroup (2)=aaa FreedomArrow/OnlyB=ob", 2);
// whose decks? the three other answers
void Two(DeckSync.Choice? p) { Reset(); pick = p; clouds["B"] = new() { ["V"] = "vb", ["FreedomArrow/Same"] = "bbb", ["FreedomArrow/OnlyB"] = "ob" }; Login("A"); Write("FreedomArrow/Same", "aaa"); Write("FreedomArrow/OnlyA", "oa"); Write("W", "wa"); Upload(); Launcher(); Login("B"); Launcher(); }
const string setA = "FreedomArrow/OnlyA=oa FreedomArrow/Same=aaa W=wa", setB = "FreedomArrow/OnlyB=ob FreedomArrow/Same=bbb V=vb";
foreach (var up in new[] { true, false })
{
    void Round() { if (up) Upload(); Login("A"); Launcher(); if (up) Upload(); Login("B"); Launcher(); }
    Two(DeckSync.Choice.OtherAccount); Is("decks of the account before: exactly those", setA, 1); Round(); Is("... also after there and back" + (up ? "" : ", nothing uploaded"), setA, 1);
    Two(DeckSync.Choice.ThisAccount); Is("decks of this account: exactly those", setB, 1); if (up) Upload(); Login("A"); Launcher(); Is("... and the first account gets them, its own go" + (up ? "" : ", nothing uploaded"), setB, 1); if (up) Upload(); Login("B"); Launcher(); Is("... and back", setB, 1);
    Two(DeckSync.Choice.Apart); Is("apart: B's own", setB, 1); Game(() => Write("V", "vb2"), true); Login("A"); Launcher(); Is("apart: A's own", setA, 1); Login("B"); Launcher(); Is("apart: B's edit stays B's", setB.Replace("vb", "vb2"), 1);
}
Two(DeckSync.Choice.OtherAccount); if (string.Join(",", offer!.OtherAccount) != "OnlyA,Same,W" || string.Join(",", offer.ThisAccount) != "OnlyB,Same,V") { bad++; Console.WriteLine("FAIL names in the question"); }
int zips = Directory.GetFiles(DeckGuard.BackupDir, "*.zip").Count(z => { using var a = System.IO.Compression.ZipFile.OpenRead(z); return a.GetEntry("OnlyB.dek") != null || a.GetEntry("V.dek") != null; }); if (zips != 2) { bad++; Console.WriteLine("FAIL replaced decks are in the backups: " + zips); } else Console.WriteLine("ok   the replaced decks are in the deck backups");
Two(null); Is("closed without an answer: nothing changed", setB, 1); pick = DeckSync.Choice.OtherAccount; Launcher(); Is("... asked again", setA, 2);
Login("C"); pick = DeckSync.Choice.Apart; Launcher(); Is("a third account apart", "", 3); Write("C1", "c"); Upload(); Login("A"); Launcher(); Is("... the other two still share", setA, 3); Login("C"); Launcher(); Is("... C has its own", "C1=c", 3);
Two(DeckSync.Choice.Both); DeckSync.ChooseAgain(); Launcher(); pick = DeckSync.Choice.ThisAccount; Login("A"); Launcher(); Is("choose again in Settings: asked at the next change", setA, 2); Login("B"); Launcher(); Is("... and the mixed set is gone as B", setA, 2);
// a third account when two share: each answer for all three
foreach (var (p, want) in new[] { (DeckSync.Choice.OtherAccount, setA), (DeckSync.Choice.ThisAccount, "C1=c FreedomArrow/Same=ccc"), (DeckSync.Choice.Both, "C1=c FreedomArrow/OnlyA=oa FreedomArrow/Same=ccc FreedomArrow/Same (2)=aaa W=wa") })
{
    Two(DeckSync.Choice.OtherAccount); Upload(); clouds["C"] = new() { ["C1"] = "c", ["FreedomArrow/Same"] = "ccc" }; pick = p;
    Login("C"); Launcher(); Is($"third account, {p}", want, 2); if (offer!.Sharing != 2 || offer.Apart != 0) { bad++; Console.WriteLine("FAIL the question counts 2 sharing accounts"); }
    Upload(); Login("A"); Launcher(); Is("... as A", want, 2); Upload(); Login("B"); Launcher(); Is("... as B", want, 2); Upload(); Login("C"); Launcher(); Is("... as C again", want, 2);
}
Two(DeckSync.Choice.Apart); Login("C"); pick = DeckSync.Choice.OtherAccount; Launcher(); Is("third account after one kept apart: the decks of the one that is not", setA, 2); if (offer!.Sharing != 1 || offer.Apart != 1) { bad++; Console.WriteLine("FAIL the question counts 1 and 1"); }
// switched there and back without the launcher
Reset(); Login("A"); Write("X", "x1"); Upload(); Launcher(); Login("B"); Launcher(); Game(() => Write("FreedomArrow/Y", "y"), false); Login("A"); Launcher(); Login("B"); Login("A"); Is("Steam alone: Y is gone", "X=x1"); Launcher(); Is("there and back unseen: asked, put back", "FreedomArrow/Y=y X=x1", 2);
answer = false; File.Delete(Path.Combine(D(), "X.dek")); Launcher(); Is("deleted outside a watched game: No is respected", "FreedomArrow/Y=y", 3); Launcher(); Is("... and not asked again", "FreedomArrow/Y=y", 3);
// one account: deleting in vanilla without the launcher is never a question
Reset(); Login("A"); Write("X", "x"); Write("Z", "z"); Upload(); Launcher(); File.Delete(Path.Combine(D(), "X.dek")); Launcher(); Is("one account: own deletions respected", "Z=z", 0);
// launcher closed during the game, then another account: the vanilla check must not push A's decks over B's
Reset(); clouds["B"] = new() { ["V"] = "vb" }; Login("A"); Write("V", "va"); Write("FreedomArrow/M", "m"); File.WriteAllText(Path.Combine(D(), "FreedomArrow", "freedom-arrow-import.txt"), ""); Upload(); Launcher(); Game(() => { }, true, watched: false); Login("B"); Launcher(); Is("launcher closed in between: both V kept", "FreedomArrow/M=m V=vb V (2)=va", 1);
// Steam closed or folder empty for a moment
Reset(); Login("A"); Write("X", "x"); Upload(); Launcher(); foreach (var f in Directory.GetFiles(D())) File.Delete(f); Launcher(); user = null; Launcher(); Login("B"); Launcher(); Is("folder empty while A still counts as signed in: nothing forgotten", "X=x", 1);
Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED"); return bad;
