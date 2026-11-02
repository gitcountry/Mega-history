//◆ Holds independently transcribed pinned-wiki business truth and exact source identity.
using System.Collections.Generic;

namespace Mega.Tests.ProductGoals
{
    //◆ Expected business values come only from the pinned wikis, never from runtime output or GIGA's oracle.
    internal static class GigaWalkingTruth
    {
        internal const string Wiki = @"fitnesse-vs1\FitNesseRoot\GigaVs1Suite\WalkingGreen.wiki";
        internal const string WikiSha256 = "7615de884b648d9c1bfa6d724b3b93da93475054661add48945baf9cb5f45cad";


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


        internal const string User = "lab.user";
        internal const string Password = "giga-only";
        internal const string Viewport = "1280x800";
        internal const string PayRun = "PR-LOCAL-042";
        internal const string Employee = "EMP-017";
        internal const string Code = "REG";
        internal const string Hours = "7.5";

        //◇ Save/grid/decoy counts distinguish a real Quick Entry effect from a neighbouring Save control.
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

        //◆ Compare the sealed finalGigaStateFields in envelope order; exclude the fixture-authored timeline.
        //◇ Text is quoted and counts bare, matching the sealed record's JSON rendering.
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
