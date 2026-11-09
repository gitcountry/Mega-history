//◆ Scope:        Derive readiness from already observed facts without reading or modifying a source.
//◆ Best-known arts: functional core; explicit state classification.
//◇ Minimal sufficiency: one calculation reports running, pending, published or unknown without another view store.

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public interface IReadinessRules
    {
        //◆ Meaning:
        //◆   From:       A typed local Failed publication.
        //◆   Warrants:   It alone establishes finalization failure.
        //◆   Excludes:   Missing or damaged source.
        //◆ Invariant:    Configured-copy failure stays visible without erasing a verified local final result.
        Readiness Derive(ReadinessFacts facts);
    }
}
