//◆ Holds independently transcribed pinned-wiki business truth and exact source identity.
using System.Collections.Generic;

namespace Mega.Tests.ProductGoals
{
    //◆ Closed truth was transcribed independently from pinned WalkingGreen.wiki before any run.
    //◆ Exact WikiSha256 guards source drift; no runtime oracle/GIGA path supplies expected business values.
    internal static class GigaWalkingTruth
    {
        internal const string Wiki = @"fitnesse-vs1\FitNesseRoot\GigaVs1Suite\WalkingGreen.wiki";
        internal const string WikiSha256 = "7615de884b648d9c1bfa6d724b3b93da93475054661add48945baf9cb5f45cad";

        //◆ The independently transcribed walking-soft pinned wiki and its own exact SHA-256, read and
        //◆  verified by hand against D:/GW/gp-9213177 before this truth was authored, the same guard Wiki/
        //◆  WikiSha256 already give the green path.
        internal const string SoftWiki = @"fitnesse-vs1\FitNesseRoot\GigaVs1Suite\WalkingSoft.wiki";
        internal const string SoftWikiSha256 = "def620d8d7102b5749ef14a65a8255f30e6ae967fa338324a984e5097ab6aed3";
        internal const string SoftRuntimeProfile = "soft";

        //◆ GIGA's oracle release marker identifies sealed business records; launcher-only commits do not move it.
        internal const string RuntimeCoordinate = "74afd976bc2f299d6394742f1335360ef1566902";
        //◆ The checkout pin separately binds the accepted launcher and its runtime sources.
        internal const string CheckoutCoordinate = "9213177f4e096bd604d2dab1864c7af5d51f0516";
        internal const string ScenarioId = "vs1-walking";
        internal const string ScenarioVersion = "1";
        internal const string RuntimeProfile = "green";

        //◆ The scoped walking path's own values: the lab credentials the fixture accepts, the one open pay
        //◆  run, the one ready employee target, its code and hours, and the viewport the wiki asks for.
        internal const string User = "lab.user";
        internal const string Password = "giga-only";
        internal const string Viewport = "1280x800";
        internal const string PayRun = "PR-LOCAL-042";
        internal const string Employee = "EMP-017";
        internal const string Code = "REG";
        internal const string Hours = "7.5";

        //◆ The texts the wiki checks: the session and completion states around the supported boundary, the
        //◆  two visible Save labels the scoped path must distinguish, the expected toast, and the save/grid/decoy
        //◆  counts that separate one real Quick Entry effect from a neighbouring decoy click.
        internal const string SessionState = "Logged out";
        internal const string Completion = "Completed";
        internal const string VisibleSaveLabels = "2";
        internal const string Toast = "Quick Entry saved";
        internal const string GridRows = "1";
        internal const string SaveAttempts = "1";
        internal const string SaveEffects = "1";
        internal const string DecoySaves = "0";
        //◆ WalkingSoft.wiki's own literal expected toast: the real confirmation (Toast, above) never
        //◆  arrives for this profile, so this mismatch text is what the wiki itself accepts.
        internal const string SoftToast = "Draft stored; confirmation unavailable";

        //◆ The sealed record's own factual final state for this path, as the oracle envelope's
        //◆  finalGigaStateFields name them and as JSON.stringify(record, null, 2) prints them: a string value is
        //◆  quoted and a count is bare. timeline is deliberately absent: its entries are the GIGA fixture's own
        //◆  narration, not transcribed truth. The member order is the envelope's.
        internal static List<KeyValuePair<string, string>> FinalState()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("phase", "\"logged-out\""),
                new KeyValuePair<string, string>("completionState", "\"" + Completion + "\""),
                new KeyValuePair<string, string>("resetCount", "0"),
                new KeyValuePair<string, string>("selectedPayRun", "\"" + PayRun + "\""),
                new KeyValuePair<string, string>("selectedEmployee", "\"" + Employee + "\""),
                new KeyValuePair<string, string>("selectedCode", "\"" + Code + "\""),
                new KeyValuePair<string, string>("hours", "\"" + Hours + "\""),
                new KeyValuePair<string, string>("readiness", "\"ready\""),
                new KeyValuePair<string, string>("saveAttemptCount", SaveAttempts),
                new KeyValuePair<string, string>("saveEffectCount", SaveEffects),
                new KeyValuePair<string, string>("gridRowCount", GridRows),
                new KeyValuePair<string, string>("decoySaveClickCount", DecoySaves),
            };
        }
    }
}
