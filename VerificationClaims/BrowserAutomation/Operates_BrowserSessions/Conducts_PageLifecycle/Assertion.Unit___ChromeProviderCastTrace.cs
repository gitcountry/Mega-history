//◆ Scope: Diagnostic loops for branch w/cast-trace-1115 only; repeat the two whole-viewport cast courses with a trace.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed partial class ChromeProviderUnitTest
    {
        [Fact]
        public void CastTrace_AloneLoop_Traced()
        {
            CastTraceLoop("alone-traced", true, false);
        }

        [Fact]
        public void CastTrace_AloneLoop_Untraced()
        {
            CastTraceLoop("alone-untraced", false, false);
        }

        [Fact]
        public void CastTrace_AloneLoop_ChromeTraced()
        {
            _chromeTrace = true;
            try { CastTraceLoop("alone-chrometrace", true, false); }
            finally { _chromeTrace = false; }
        }

        [Fact]
        public void CastTrace_GroupPrefixLoop_Traced()
        {
            CastTraceLoop("prefix-traced", true, true);
        }

        private void CastTraceLoop(string arrangement, bool traced, bool prefix)
        {
            int rounds = 100;
            int parsed;
            string asked = Environment.GetEnvironmentVariable("MEGA_CT_ROUNDS");
            if (asked != null && int.TryParse(asked, NumberStyles.None, CultureInfo.InvariantCulture, out parsed) && parsed > 0) rounds = parsed;
            string dir = CastTraceFiles.Root(arrangement);
            CastTraceFiles.Append(dir, "start " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " rounds=" + rounds.ToString(CultureInfo.InvariantCulture) + " traced=" + traced + " prefix=" + prefix);
            int runs = 0;
            int failures = 0;
            for (int round = 1; round <= rounds; round++)
            {
                if (prefix)
                {
                    PrefixCase(dir, round, "RefusesStartup", ChromeProvider_RefusesStartupAndRetires_WhenTheDriverWitnessIsAbsent);
                    PrefixCase(dir, round, "OpensABlankPage", ChromeProvider_OpensABlankPageCapturesActsAndReads_AndJoinsEveryTailOnRetire);
                    PrefixCase(dir, round, "AnswersACompletedNavigate", ChromeProvider_AnswersACompletedNavigateWithoutWaitingForItsContainedObservation);
                    PrefixCase(dir, round, "CountsWhatTheTargetMatched", ChromeProvider_CountsWhatTheTargetMatched_IncludingHiddenAndNone_LeavingStrictRulesAlone);
                }
                runs++;
                if (TracedCourse(dir, arrangement, round, false, traced) != null) failures++;
                if (prefix)
                {
                    PrefixCase(dir, round, "ReportsOneUnknownCountDegradation", ChromeProvider_ReportsOneUnknownCountDegradation_WhenItsReservedSubscribeIsNotConfirmed);
                    PrefixCase(dir, round, "CountDiagnosis", ChromeProvider_CountDiagnosis_ReadsBothAuthoredFormsOnAPlainTable_AndNamesWhatEachLookalikeMatched);
                }
                runs++;
                if (TracedCourse(dir, arrangement, round, true, traced) != null) failures++;
            }
            CastTraceFiles.Append(dir, "end " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " iterations=" + runs.ToString(CultureInfo.InvariantCulture) + " failures=" + failures.ToString(CultureInfo.InvariantCulture));
            _output.WriteLine("cast trace " + arrangement + ": " + failures.ToString(CultureInfo.InvariantCulture) + " of " + runs.ToString(CultureInfo.InvariantCulture) + " iterations failed; raw " + dir);
            Assert.True(failures == 0, failures.ToString(CultureInfo.InvariantCulture) + " of " + runs.ToString(CultureInfo.InvariantCulture) + " iterations failed; raw " + dir);
        }

        private static void PrefixCase(string dir, int round, string name, Action body)
        {
            string started = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            string outcome = "PASS";
            try { body(); }
            catch (Exception failure) { outcome = "FAIL " + failure.Message.Replace('\n', ' ').Replace('\r', ' '); }
            CastTraceFiles.Append(dir, "prefix r" + round.ToString("D3", CultureInfo.InvariantCulture) + " " + name + " " + started + " " + outcome);
        }

        private Exception TracedCourse(string dir, string arrangement, int round, bool changeFirst, bool traced)
        {
            string name = arrangement + "-r" + round.ToString("D3", CultureInfo.InvariantCulture) + (changeFirst ? "-changed" : "-default");
            CastTraceMarks marks = traced ? new CastTraceMarks() : null;
            var header = new List<string>();
            header.Add("name\t" + name);
            header.Add("case\t" + (changeFirst ? "ChromeProvider_CastsTheWholeChangedViewport_WhenTheViewportChangesBeforeTheFirstNavigation" : "ChromeProvider_CastsTheWholeViewport_FromTheFirstPageFrame_AndAfterAViewportChange"));
            header.Add("traced\t" + traced);
            header.Add("pairing-start\t" + CastTraceClock.Pairing());
            Exception failure = null;
            string providerTrace = null;
            ImmutableArray<string> images = default(ImmutableArray<string>);
            FrameEvent[] events = null;
            _marks = marks;
            _chromeTraceEvents = null;
            try
            {
                using (var launcher = new JobLaunchedChrome())
                {
                    var ingress = new RecordingIngress();
                    var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                        ingress, TimeProvider.System);
                    if (traced) provider.TraceCast(true);
                    try
                    {
                        WholeViewport(provider, launcher, ingress, changeFirst);
                    }
                    catch (Exception primary) { failure = primary; }
                    finally
                    {
                        if (marks != null) marks.Mark("retire-begin");
                        try { RetiredWithAccountedCleanup(provider, launcher); }
                        catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("cast view assertion and retirement failed", failure, cleanup); }
                        if (marks != null) marks.Mark("retire-done");
                        if (traced)
                        {
                            providerTrace = provider.ReadCastTrace();
                            images = provider.ReadCastTraceImages();
                        }
                        events = ingress.Events();
                    }
                }
            }
            catch (Exception outer) { failure = failure ?? outer; }
            finally
            {
                _marks = null;
            }
            header.Add("pairing-end\t" + CastTraceClock.Pairing());
            string outcome = failure == null ? "PASS" : "FAIL " + failure.Message.Replace('\n', ' ').Replace('\r', ' ');
            header.Add("outcome\t" + outcome);
            try
            {
                CastTraceFiles.Write(dir, name, header, marks, providerTrace, images, events, !traced);
                if (_chromeTraceEvents != null) System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name + "-chrome-trace.json"), _chromeTraceEvents);
                _chromeTraceEvents = null;
            }
            catch (Exception written) { outcome += " (trace write failed: " + written.Message + ")"; }
            int frames = 0;
            if (events != null) foreach (FrameEvent each in events) if (each.Kind == FrameEventKind.Frame) frames++;
            CastTraceFiles.Append(dir, "course " + name + " " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " frames=" + frames.ToString(CultureInfo.InvariantCulture) + " " + outcome);
            return failure;
        }
    }
}
