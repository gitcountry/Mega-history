//◆ Evaluates one authored text pattern against one observed value through the framework engine.
//◆ Best-known arts: invariant culture; bounded match timeout; stateless evaluation.
//◇ Minimal sufficiency: two static framework calls; no cache, handle, session or option surface.
using System;
using System.Text.RegularExpressions;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ The engine is asked for exactly what it is: a culture-invariant, case-sensitive match of the authored
    //◆  pattern against the whole observed value, under a finite ceiling. No option is offered, so a pattern
    //◆  that wants case folding states it itself.
    //◇ The framework's own static call is used rather than a constructed instance, so this type holds no
    //◇ compiled handle and no cache of its own; the framework's internal cache is the framework's business and
    //◇ nothing here depends on it being warm, present or shared.
    internal sealed class TextPatternMatch : ITextPatternMatch
    {
        //◆ The engine's own ceiling for one evaluation. The caller's remaining budget wins whenever it is
        //◆  shorter, so a pattern can never outlive the operation it belongs to, and this bound is what keeps a
        //◆  pathological pattern from running to the whole operation's budget on its own.
        private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(1);
        //◆ The engine refuses a nonpositive timeout, so an already-exhausted budget is answered as the
        //◆  unestablished reading it is rather than by asking for an impossible evaluation.
        private static readonly TimeSpan Least = TimeSpan.FromMilliseconds(1);

        //◆ Whether the engine can compile this pattern at all. A null pattern and one it rejects are both
        //◆  invalid, and nothing else is: this says nothing about any value.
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

        //◆ One evaluation of one read value. A settled answer is Matched or NotMatched. Everything else is
        //◆  Undecided: an absent value, an exhausted budget, the ceiling reached, or a pattern that turns out
        //◆  not to compile after all -- none of which is a mismatch, so none can become a negated pass.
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
