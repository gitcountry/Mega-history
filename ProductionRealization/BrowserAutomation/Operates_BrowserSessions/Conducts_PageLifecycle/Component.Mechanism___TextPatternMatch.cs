//◆ Scope:        Evaluate one authored text pattern against one observed value through the framework engine.
//◆ Best-known arts: invariant culture; bounded match timeout; stateless evaluation.
//◇ Minimal sufficiency: two static framework calls; no cache, handle, session or option surface.
using System;
using System.Text.RegularExpressions;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Match the authored pattern against the whole observed value with invariant culture and
    //◆               case-sensitive defaults. Authored case folding must be explicit.
    //◇ Reason:
    //◇   Choice:     Use the framework’s static calls.
    //◇   Because:    The mechanism owns no compiled handle or cache. Framework cache state is not a premise.
    internal sealed class TextPatternMatch : ITextPatternMatch
    {
        //◆ Invariant:    The evaluation ceiling is bounded by the caller’s remaining operation budget.
        private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(1);
        //◇ Assumption:
        //◇   Source:     Framework pattern engine
        //◇   Fact:       A nonpositive timeout is refused, so an expired budget returns Undecided before evaluation.
        private static readonly TimeSpan Least = TimeSpan.FromMilliseconds(1);

        //◆ Meaning:
        //◆   From:       IsValid
        //◆   Warrants:   Whether a non-null pattern compiles.
        //◆   Excludes:   A decision about any observed text.
        public bool IsValid(string pattern)
        {
            if (pattern == null) return false;
            try
            {
                Regex.IsMatch(string.Empty, pattern, RegexOptions.CultureInvariant, Least);
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (RegexMatchTimeoutException) { return true; }
        }

        //◆ Meaning:
        //◆   From:       Matched or NotMatched
        //◆   Warrants:   The engine reached a settled decision.
        //◆ Meaning:
        //◆   From:       Undecided
        //◆   Warrants:   Missing value, exhausted budget, engine ceiling or a rejected pattern prevented a decision.
        public TextPatternDecision Decide(string pattern, string observed, TimeSpan remaining)
        {
            if (pattern == null || observed == null) return TextPatternDecision.Undecided;
            TimeSpan allowed = remaining < Ceiling ? remaining : Ceiling;
            if (allowed < Least) return TextPatternDecision.Undecided;
            try
            {
                return Regex.IsMatch(observed, pattern, RegexOptions.CultureInvariant, allowed)
                    ? TextPatternDecision.Matched : TextPatternDecision.NotMatched;
            }
            catch (RegexMatchTimeoutException) { return TextPatternDecision.Undecided; }
            catch (ArgumentException) { return TextPatternDecision.Undecided; }
        }
    }
}
