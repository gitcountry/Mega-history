//◆ Scope: Require one bounded evaluation from a stateless text-pattern engine.
//◆ Best-known arts: dependency inversion; explicit bounded external work.
//◇ Minimal sufficiency: two operations over one received budget; no session, cache or option surface.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ BoundInference:
    //◆   From:       Pattern decision
    //◆   Warrants:   Matched and NotMatched are settled decisions over read text. Undecided leaves the result
    //◆               unestablished under either polarity, including engine ceiling, operation lapse or withdrawal.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Make Undecided the zero value.
    //◇   Because:    An unwritten vector position must establish nothing.
    internal enum TextPatternDecision { Undecided, Matched, NotMatched }

    //◆ Duty:
    //◆   Actor:      Caller
    //◆   Do:         Admit the original cut and validate compilation before using a page. Pass an already-read value,
    //◆               validated pattern and the remaining budget to Decide.
    //◆ Invariant:    IsValid only compiles. Decide takes the smaller of the supplied budget and the engine ceiling. The
    //◆               engine keeps no clock, retry, state or ordering across independent calls.
    internal interface ITextPatternMatch
    {
        bool IsValid(string pattern);
        TextPatternDecision Decide(string pattern, string observed, TimeSpan remaining);
    }
}
