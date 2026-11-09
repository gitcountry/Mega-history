//◆ Scope: Evaluate one authored text pattern against one observed value through the framework engine.
//◆ Best-known arts: invariant culture; bounded match timeout; stateless evaluation.
//◇ Minimal sufficiency: two static framework calls; no cache, handle, session or option surface.
using System;
using System.Text.RegularExpressions;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Pass the observed string unchanged to the invariant-culture pattern engine. Case sensitivity is
    //◆               the default; anchors and case folding come from the authored pattern.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use the framework’s static calls.
    //◇   Because:    The mechanism owns no compiled handle or cache. Framework cache state is not a premise.
    internal sealed class TextPatternMatch : ITextPatternMatch
    {
        //◆ Invariant:    Cap evaluation at the smaller of the engine ceiling and remaining budget. Under one
        //◆               millisecond, return Undecided without invoking the engine.
        private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(1);
        //◇ CiteReliedOnFact:
        //◇   Source:     Framework pattern engine
        //◇   Fact:       A finite evaluation cannot use a zero timeout.
        private static readonly TimeSpan Least = TimeSpan.FromMilliseconds(1);

        //◆ BoundInference:
        //◆   From:       IsValid
        //◆   Warrants:   Whether a non-null pattern compiles. This check decides no observed text.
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

        //◆ BoundInference:
        //◆   From:       Matched or NotMatched
        //◆   Warrants:   The engine reached a settled decision.
        //◆ BoundInference:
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
