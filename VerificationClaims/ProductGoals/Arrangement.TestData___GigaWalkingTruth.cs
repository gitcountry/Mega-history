// ◆ The pinned GIGA walking-green static truth, transcribed once into closed values: its authored wiki identity, the
//   application facts the course drives and reads, and the final application state an independent record must show.
using System.Collections.Generic;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Closed data only. These values are transcribed from
    //   fitnesse-vs1/FitNesseRoot/GigaVs1Suite/WalkingGreen.wiki and the pinned apparatus BEFORE any run, as that
    //   scenario manifest's STATIC_EXPECTED_TRUTH / BEFORE_OR_INDEPENDENTLY_OF_RUN reference requires. Nothing here
    //   is read from a run, from the oracle record or from GIGA at run time, and no GIGA path is hardcoded: the
    //   checkout that holds Wiki is an explicit test-only input.
    // [Constraint] Lifetime: run. The transcription's basis is the pinned wiki file's exact bytes, so WikiSha256 is
    //   the one fact that establishes the transcription did not silently drift from its source.
    internal static class GigaWalkingTruth
    {
        internal const string Wiki = @"fitnesse-vs1\FitNesseRoot\GigaVs1Suite\WalkingGreen.wiki";
        internal const string WikiSha256 = "7615de884b648d9c1bfa6d724b3b93da93475054661add48945baf9cb5f45cad";

        // [Constraint] The frozen Walking release coordinate the pinned manifest, dependency list and every sealed
        //   record carry as gigaRepositoryCoordinate. It identifies which GIGA build produced a record; it names
        //   nothing about Mega and is never compared with a Mega identity.
        internal const string RuntimeCoordinate = "74afd976bc2f299d6394742f1335360ef1566902";
        internal const string ScenarioId = "vs1-walking";
        internal const string ScenarioVersion = "1";
        internal const string RuntimeProfile = "green";

        // [Constraint] The scoped walking path's own values: the lab credentials the fixture accepts, the one open pay
        //   run, the one ready employee target, its code and hours, and the viewport the wiki asks for.
        internal const string User = "lab.user";
        internal const string Password = "giga-only";
        internal const string Viewport = "1280x800";
        internal const string PayRun = "PR-LOCAL-042";
        internal const string Employee = "EMP-017";
        internal const string Code = "REG";
        internal const string Hours = "7.5";

        // [Constraint] The texts the wiki checks: the session and completion states around the supported boundary, the
        //   two visible Save labels the scoped path must distinguish, the expected toast, and the save/grid/decoy
        //   counts that separate one real Quick Entry effect from a neighbouring decoy click.
        internal const string SessionState = "Logged out";
        internal const string Completion = "Completed";
        internal const string VisibleSaveLabels = "2";
        internal const string Toast = "__MEGA_PRIVATE_WRONG_TOAST__";
        internal const string GridRows = "1";
        internal const string SaveAttempts = "1";
        internal const string SaveEffects = "1";
        internal const string DecoySaves = "0";

        // [Constraint] The sealed record's own factual final state for this path, as the oracle envelope's
        //   finalGigaStateFields name them and as JSON.stringify(record, null, 2) prints them: a string value is
        //   quoted and a count is bare. timeline is deliberately absent: its entries are the GIGA fixture's own
        //   narration, not transcribed truth. The member order is the envelope's.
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
