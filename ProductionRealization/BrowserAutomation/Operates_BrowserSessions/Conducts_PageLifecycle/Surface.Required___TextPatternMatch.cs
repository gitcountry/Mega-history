//◆ Required declaration of one bounded text-pattern match this unit asks a stateless engine for.
//◆ Best-known arts: dependency inversion; explicit bounded external work.
//◇ Minimal sufficiency: two operations over one received budget; no session, cache or option surface.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ What one evaluation established. Matched and NotMatched are the engine's own settled answers over text
    //◆  that was actually read. Undecided is every unestablished reading -- the engine's own ceiling reached, or
    //◆  the operation's budget or the caller's withdrawal ending it -- and is never a mismatch: a comparison
    //◆  owner may not read it as false, so it cannot become a negated pass.
    //◇ Undecided is deliberately the zero value, so a vector entry nobody wrote says nothing was established
    //◇ there rather than claiming a match. An enum whose default asserted the strongest outcome would make a
    //◇ position that was never evaluated indistinguishable from one that was.
    internal enum TextPatternDecision { Undecided, Matched, NotMatched }

    //◆ One stateless pattern engine. Validation and evaluation are separate on purpose: a pattern this engine
    //◆  cannot compile must be known before any page is used, which an evaluation taken after an observation
    //◆  could never establish.
    //◆ IsValid asks only whether the pattern itself compiles. It takes no budget because it reads no page and
    //◆  makes no observation; its caller has already admitted the operation's cut.
    //◆ Decide evaluates one already-read value against one already-validated pattern inside the remaining
    //◆  budget its caller hands it, and applies its own fixed ceiling within that. It never reads a clock of its
    //◆  own, never retries and never holds state between calls, so two calls with the same arguments are two
    //◆  independent evaluations and no order between them is implied.
    internal interface ITextPatternMatch
    {
        bool IsValid(string pattern);
        TextPatternDecision Decide(string pattern, string observed, TimeSpan remaining);
    }
}
