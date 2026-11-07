//◆ Tests ChromeProvider with pinned Chrome149 under an owned Job in a native slot.
//◆ Best-known arts: real-provider testing; exact resource ownership.
//◇ Minimal sufficiency: Mechanism evidence does not claim B1 Pair, Box or shipping behavior.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ each case launches its own Chrome into its own Job, verifies the pinned image hash first, and ends
    //◆  with the provider's Retire, the Job's retirement and zero active Job processes; profiles go under this run's
    //◆  TEMP.
    public sealed class ChromeProviderUnitTest
    {
        private readonly ITestOutputHelper _output;

        public ChromeProviderUnitTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◆ Every read case has an independent real browser and Job. Preserve the primary assertion if
        //◆  provider retirement also fails; the Job's disposal still owns all native process cleanup.
        private void WithReadPage(string html, Action<IProviderPage> body)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, "data:text/html;charset=utf-8," + Uri.EscapeDataString(html), null, Cut(Budget), CancellationToken.None).Status);
                    body(page);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithAccountedCleanup(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("read assertion and retirement failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static ProviderObservation Read(IProviderPage page, BrowserReadKind kind, string target)
        {
            return page.Observe(new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty), target, Cut(Budget), CancellationToken.None);
        }

        private static ProviderObservation Row(IProviderPage page, string target, string keyColumn, string key, params string[] columns)
        {
            return page.Observe(new BrowserReadSelection(BrowserReadKind.TableRow, keyColumn, key, ImmutableArray.Create(columns)), target, Cut(Budget), CancellationToken.None);
        }

        private static ProviderObservation Attribute(IProviderPage page, string target, string attributeName)
        {
            return page.Observe(new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, attributeName), target, Cut(Budget), CancellationToken.None);
        }

        private static string Actual(ProviderObservation observation)
        {
            Assert.Equal(ProviderOperationStatus.Completed, observation.Status);
            Assert.Equal(Disposition.Observed, Assert.Single(observation.Details).Observation);
            return Assert.Single(observation.Details[0].Cells).ProtectedObserved;
        }

        private static ProviderObservation Count(IProviderPage page, string target)
        {
            return page.Observe(new BrowserReadSelection(BrowserReadKind.SelectorMatchCount, null, null,
                ImmutableArray<string>.Empty), target, Cut(Budget), CancellationToken.None);
        }

        //◆ A selector-count read answers how many elements the authored target itself matched, from the same one
        //◆ evaluation and before any single-element rule. That is what makes it the only read for which zero and
        //◆ several are both ordinary answers: zero matches observes "0" rather than target-missing, and several
        //◆ matches observes that number where every other kind answers target-duplicate. Hidden matches count,
        //◆ because the count is about the selector and not about visibility.
        //◆ The strict rules it must NOT disturb are checked on the same page: a visibility read of that same
        //◆ duplicate target is still refused, and an acting intent on it is still refused with nothing delivered.
        //◇ The counts are this markup's own, authored here: three .twin elements of which one is display:none,
        //◇ one #only, and a selector matching nothing. A read that filtered by visibility would answer 2, one
        //◇ that kept the duplicate rule would refuse, and one that treated zero as an absence would carry no
        //◇ cell at all -- each a different named failure below rather than one vague one.
        [Fact]
        public void ChromeProvider_CountsWhatTheTargetMatched_IncludingHiddenAndNone_LeavingStrictRulesAlone()
        {
            WithReadPage("<p class=twin>one</p><p class=twin style='display:none'>two</p>"
                + "<p class=twin>three</p><div id=only>solo</div>", page =>
            {
                //◆ Three matches, one of them hidden: the count is three.
                ProviderObservation three = Count(page, ".twin");
                Assert.Equal("3", Actual(three));
                Assert.Equal("selectorMatchCount", three.Details[0].Cells[0].Column);

                //◆ One match is one, and no match is an observed zero with a real cell -- not a missing target.
                Assert.Equal("1", Actual(Count(page, "#only")));
                ProviderObservation none = Count(page, "#nowhere");
                Assert.Equal(ProviderOperationStatus.Completed, none.Status);
                Assert.Equal(Disposition.Observed, Assert.Single(none.Details).Observation);
                Assert.Equal("0", Assert.Single(none.Details[0].Cells).ProtectedObserved);

                //◆ The same duplicate target that counts three is still refused by every single-element read,
                //◆ and an acting intent on it is still refused: nothing about strict work moved.
                ProviderObservation ambiguous = Read(page, BrowserReadKind.Visibility, ".twin");
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("read:target-duplicate", ambiguous.ProviderCode);
                Assert.Equal(ProviderOperationStatus.Failed,
                    Read(page, BrowserReadKind.TextContent, ".twin").Status);
                ProviderOperationOutcome acting = page.Execute(CommandIntent.ActivateTarget, ".twin", null,
                    Cut(NeverActionableBudget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, acting.Status);
                Assert.False(acting.DeliveryObserved);

                //◆ And the immediate-children count is a different question about one element, unchanged.
                Assert.Equal("0", Actual(Read(page, BrowserReadKind.ChildElementCount, "#only")));
            });
        }

        private static ProviderObservation Probe(IProviderPage page, BrowserReadKind kind, string target,
            string probeValue, string probeText)
        {
            return page.Observe(new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null,
                probeValue, probeText), target, Cut(Budget), CancellationToken.None);
        }

        //◆ The text probe asks the browser's own XPath engine one fixed predicate over the target's own
        //◆ descendant-or-self and answers one boolean cell. This case fixes every part of that meaning against a
        //◆ real DOM: the value side is asked of @value and the text side of the node's text, the two are an OR and
        //◆ never a concatenation, XML whitespace is collapsed by normalize-space while a non-breaking space is
        //◆ not, case folding is ASCII A-Z only, an apostrophe is quoted data rather than broken syntax, and
        //◆ Partial asks containment where Full asks equality.
        //◆ A completed false is the only false: a target that is not there carries no cell, an ambiguous target is
        //◆ refused, and a page whose own text cannot be read is unknown.
        //◇ The expected values here are the predicate's own truth on this fixed markup, worked out from the
        //◇ legacy predicate rather than from Mega's implementation, so an implementation that folded non-ASCII
        //◇ letters, trimmed U+00A0, matched across the OR, scoped to self only or concatenated the two sides
        //◇ would each fail a named assertion rather than all of them passing together.
        [Fact]
        public void ChromeProvider_TextProbeAsksValueOrTextOverDescendantOrSelf_FoldingAsciiOnlyAndQuotingSafely()
        {
            WithReadPage("<div id=host>  Hello   Mega \n </div>"
                + "<div id=control><input id=inner value=' Pay  Code '></div>"
                + "<div id=split><input value='alpha'><span>beta</span></div>"
                + "<div id=nbsp>a b</div>"
                + "<div id=turkish>ıstanbul KELVINK Ä</div>"
                + "<div id=quoted>it's \"fine\"</div>"
                + "<p class=twin>dup</p><p class=twin>dup</p>"
                + "<div id=unreadable>x</div>"
                //◆ The page makes the ONE evaluation this case needs to be unreadable fail, and only that one:
                //◆  an own property on the document object itself shadows the real evaluate, throws when the
                //◆  context node is #unreadable, and delegates to the captured real implementation for every
                //◆  other node. #unreadable's own text would otherwise satisfy the probe below, so the arm
                //◆  distinguishes "the query could not be run" from both answers it could have given.
                //◇ Overriding the document INSTANCE rather than Document.prototype is what makes this
                //◇ realm-independent: the own property belongs to the one shared document object, so the
                //◇ provider's in-page function sees it whichever JavaScript realm that function is compiled in,
                //◇ while a prototype patch would only be visible in the realm it was applied to. The earlier
                //◇ shape of this arm overrode a JS textContent getter, which XPath never calls -- it reads the
                //◇ node's string value from the tree -- so the real provider correctly answered Completed and
                //◇ the arm was asserting a premise the production path does not have.
                + "<script>(function(){var real=document.evaluate.bind(document);"
                + "Object.defineProperty(document,'evaluate',{configurable:true,writable:true,"
                + "value:function(expression,node){"
                + "if(node&&node.id==='unreadable'){throw new Error('selected evaluate failure');}"
                + "return real.apply(null,arguments);}});})();</script>", page =>
            {
                //◆ normalize-space collapses interior runs and strips the XML whitespace at both ends, so the
                //◆ probe is the collapsed form and the raw form does not match.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "Hello Mega",
                    "Hello Mega")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host",
                    "  Hello   Mega \n ", "  Hello   Mega \n ")));
                Assert.Equal("selfOrChildValueOrTextFull",
                    Probe(page, BrowserReadKind.TextProbeFull, "#host", "Hello Mega", "Hello Mega")
                        .Details[0].Cells[0].Column);

                //◆ ASCII case folds both ways, on both sides of the comparison.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "HELLO MEGA",
                    "hello mega")));

                //◆ Descendant-or-self, not self alone: the value side is satisfied by a descendant's @value, and
                //◆ the collapsed text of an input is empty, so the host's own text does not supply it.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#control", "Pay Code",
                    "no-such-text")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#control",
                    "no-such-value", "Pay Code")));

                //◆ An OR, and per node: one node's @value and another node's text do not combine, and neither
                //◆ side is ever concatenated with the other.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#split", "alpha",
                    "no-such-text")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#split",
                    "no-such-value", "beta")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#split", "alphabeta",
                    "alphabeta")));

                //◆ U+00A0 is not XML whitespace: it is neither collapsed nor equal to a plain space.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#nbsp", "a b",
                    "a b")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#nbsp", "a b", "a b")));

                //◆ The fold is A-Z only: a dotless i, the Kelvin sign and a diaeresis are not folded to their
                //◆ ASCII or lowercase neighbours.
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#turkish",
                    "istanbul", "istanbul")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#turkish",
                    "ıstanbul", "ıstanbul")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#turkish",
                    "kelvink", "kelvink")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#turkish",
                    "kelvinK", "kelvinK")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#turkish",
                    "ä", "ä")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#turkish",
                    "Ä", "Ä")));

                //◆ An apostrophe and a double quote are quoted data: the predicate is evaluated and answers
                //◆ honestly rather than failing to parse, which is the one legacy behaviour not inherited.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#quoted", "it's",
                    "it's")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#quoted", "\"fine\"",
                    "\"fine\"")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#quoted",
                    "it's \"fine\"", "it's \"fine\"")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#quoted", "it'x",
                    "it'x")));

                //◆ Partial asks containment where Full asks equality, so a strict substring tells them apart.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#host", "llo Me",
                    "llo Me")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "llo Me",
                    "llo Me")));

                //◆ No match is a completed false, and the three unread answers stay their own.
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "absent",
                    "absent")));
                ProviderObservation missing = Probe(page, BrowserReadKind.TextProbeFull, "#nowhere", "a", "b");
                Assert.Equal(ProviderOperationStatus.Completed, missing.Status);
                Assert.Equal("read:target-missing", missing.ProviderCode);
                Assert.Empty(Assert.Single(missing.Details).Cells);
                ProviderObservation ambiguous = Probe(page, BrowserReadKind.TextProbeFull, ".twin", "dup", "dup");
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("read:target-duplicate", ambiguous.ProviderCode);
                //◆ An evaluation that could not be run is unknown, and says so in the same shape every other
                //◆ unreadable query in this provider does: one Unavailable detail carrying no cell at all. The
                //◆ probe asks for this element's own text, which the predicate would have matched, so neither
                //◆ "true" nor a completed "false" could be mistaken for this answer.
                ProviderObservation unreadable = Probe(page, BrowserReadKind.TextProbeFull, "#unreadable", "x",
                    "x");
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                Assert.Empty(unreadable.Details[0].Cells);
                //◆ And the override is confined to that one node: the same predicate over a different element
                //◆ still evaluates, so nothing above was answered by a globally broken engine.
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "Hello Mega",
                    "Hello Mega")));

                //◆ A probe missing either side names no predicate and is refused before any evaluation.
                Assert.Equal(ProviderOperationStatus.Failed,
                    Probe(page, BrowserReadKind.TextProbeFull, "#host", null, "b").Status);
                Assert.Equal("read:unsupported-selection",
                    Probe(page, BrowserReadKind.TextProbePartial, "#host", "a", null).ProviderCode);
            });
        }

        //◆ The attribute read observes the named DOM attribute of exactly one element and keeps three answers
        //◆ apart: a set attribute's exact text, a set attribute whose text is empty, and an attribute this element
        //◆ does not set -- which is one settled observation of a real element, with its own cell and no text. An
        //◆ element that is not there carries no cell at all, and an ambiguous target is refused.
        //◆ The child-element-count read observes that element's own immediate element children as decimal text,
        //◆ counting no text node and no deeper descendant, and observes "0" rather than an absence when it has
        //◆ none. The name is never concatenated into the evaluated source: a name that looks like an expression
        //◆ reads as the attribute of that exact name.
        //◇ The page mixes text nodes, two direct children and a deeper descendant precisely so a count taken from
        //◇ all nodes, or from descendants, would differ from the two this read must answer.
        [Fact]
        public void ChromeProvider_AttributeAndChildCountReadsKeepSetEmptyAndUnsetApart_OverImmediateChildrenOnly()
        {
            WithReadPage("<div id=host data-testid='x y' aria-label='' data-odd=\"a]'b\">lead<span id=first>a</span>"
                + "middle<em><b>deep</b></em>tail</div><p id=empty></p>"
                + "<p class=twin></p><p class=twin></p>", page =>
            {
                Assert.Equal("x y", Actual(Attribute(page, "#host", "data-testid")));
                Assert.Equal("data-testid", Attribute(page, "#host", "data-testid").Details[0].Cells[0].Column);
                //◆ A set attribute whose value is empty is an observation of "", never an absence.
                Assert.Equal("", Actual(Attribute(page, "#host", "aria-label")));
                Assert.Equal("a]'b", Actual(Attribute(page, "#host", "data-odd")));
                //◆ The name is an argument value, not source: a name carrying expression punctuation is read as
                //◆ the attribute of exactly that name, which this element does not set.
                Assert.Equal("read:attribute-absent", Attribute(page, "#host", "data-x']").ProviderCode);

                ProviderObservation unset = Attribute(page, "#host", "role");
                Assert.Equal(ProviderOperationStatus.Completed, unset.Status);
                Assert.Equal("read:attribute-absent", unset.ProviderCode);
                Assert.Equal(Disposition.Absent, Assert.Single(unset.Details).Observation);
                ComparisonCell absent = Assert.Single(unset.Details[0].Cells);
                Assert.Equal(Disposition.Absent, absent.Observation);
                Assert.Null(absent.ProtectedObserved);
                Assert.Equal("role", absent.Column);

                //◆ No element at all is a different fact from an unset attribute: it observes no cell.
                ProviderObservation missing = Attribute(page, "#absent", "data-testid");
                Assert.Equal(ProviderOperationStatus.Completed, missing.Status);
                Assert.Equal("read:target-missing", missing.ProviderCode);
                Assert.Empty(Assert.Single(missing.Details).Cells);

                ProviderObservation ambiguous = Attribute(page, ".twin", "class");
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("read:target-duplicate", ambiguous.ProviderCode);

                Assert.Equal("2", Actual(Read(page, BrowserReadKind.ChildElementCount, "#host")));
                Assert.Equal("childElementCount",
                    Read(page, BrowserReadKind.ChildElementCount, "#host").Details[0].Cells[0].Column);
                Assert.Equal("0", Actual(Read(page, BrowserReadKind.ChildElementCount, "#empty")));
                Assert.Equal("0", Actual(Read(page, BrowserReadKind.ChildElementCount, "#first")));
            });
        }

        [Fact]
        public void ChromeProvider_ReadSelectionKeepsRawTextValueAndFalseVisibility_AndNeverManufacturesEmptyOnGetterFailure()
        {
            const string raw = "  Hello Ω 𝄞 \n ";
            WithReadPage("<input id=field value=' value Ω 𝄞 '><p id=raw>" + raw + "</p><p id=hidden style='display:none'>present</p><p id=transparent style='opacity:0'>visible</p><p id=unreadable></p><p id=actualnull></p><script>Object.defineProperty(document.getElementById('unreadable'),'textContent',{get(){throw new Error('selected getter');}});Object.defineProperty(document.getElementById('actualnull'),'textContent',{get(){return null;}});</script>", page =>
            {
                Assert.Equal("", Actual(Read(page, BrowserReadKind.TextContent, "#field")));
                Assert.Equal(" value Ω 𝄞 ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                Assert.Equal(raw, Actual(Read(page, BrowserReadKind.TextContent, "#raw")));
                ProviderObservation hidden = Read(page, BrowserReadKind.Visibility, "#hidden");
                Assert.Equal("false", Actual(hidden));
                Assert.Equal("visibility", hidden.Details[0].Cells[0].Column);
                Assert.Equal("true", Actual(Read(page, BrowserReadKind.Visibility, "#transparent")));
                ProviderObservation absent = Read(page, BrowserReadKind.Visibility, "#missing");
                Assert.Equal(ProviderOperationStatus.Completed, absent.Status);
                Assert.Equal(Disposition.Absent, Assert.Single(absent.Details).Observation);
                Assert.Empty(absent.Details[0].Cells);
                ProviderObservation wrongElement = Read(page, BrowserReadKind.ControlValue, "#raw");
                Assert.Equal(ProviderOperationStatus.Failed, wrongElement.Status);
                Assert.Equal("read:control-unsupported", wrongElement.ProviderCode);
                //◆ a node this read reached and could not read is one Unavailable observation of that node,
                //◆  with no cell: the getter failed, the target did not.
                foreach (string target in new[] { "#unreadable", "#actualnull" })
                {
                    ProviderObservation unreadable = Read(page, BrowserReadKind.TextContent, target);
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                    Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                    Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                    Assert.Empty(unreadable.Details[0].Cells);
                }
                //◆ an unparseable target is refused by the one locator before any evaluation runs, so this
                //◆  read has the same unknown status and code and NO per-target observation to report: nothing
                //◆  was ever asked of the page, which is not the same fact as a node that would not answer.
                ProviderObservation unparseable = Read(page, BrowserReadKind.TextContent, "[");
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unparseable.Status);
                Assert.Equal("read:query-unreadable", unparseable.ProviderCode);
                Assert.Empty(unparseable.Details);
                Assert.Equal(raw, Actual(Read(page, BrowserReadKind.TextContent, "#raw")));
            });
        }

        [Fact]
        public void ChromeProvider_TableSelectionReadsOnlyRequestedCells_AfterScanningKeysForALateDuplicate()
        {
            const string html = "<p id=counter>0</p><table id=t><tr><th>Name</th><th>Id</th><th>Total</th><th>Other</th></tr><tr><td>Beta</td><td>99</td><td>9</td><td id=notRequested><table><tr><th>Id</th></tr><tr><td>42</td></tr></table></td></tr><tr><td> Alpha Ω </td><td>42</td><td>7</td><td id=selectedFailure>secret</td></tr><tr><td>Empty key</td><td></td><td>0</td><td>other</td></tr></table><button id=duplicate onclick=\"document.getElementById('t').insertAdjacentHTML('beforeend','<tr><td>Later</td><td>42</td><td>8</td><td>other</td></tr>')\">duplicate</button><table id=badHeaders><tr><th>Id</th><th>Id</th></tr></table><table id=noHeaders><tr><td>42</td></tr></table><table id=span><tr><th colspan=2>Id</th></tr></table><p class=twice></p><p class=twice></p><script>for(const id of ['notRequested','selectedFailure'])Object.defineProperty(document.getElementById(id),'textContent',{get(){document.getElementById('counter').textContent=String(Number(document.getElementById('counter').textContent)+1);throw new Error('nonkey cell read');}});</script>";
            WithReadPage(html, page =>
            {
                ProviderObservation selected = Row(page, "#t", "Id", "42", "Total", "Name");
                Assert.Equal(ProviderOperationStatus.Completed, selected.Status);
                CommandDetail detail = Assert.Single(selected.Details);
                Assert.Equal("42", detail.Identity);
                Assert.Equal("#t", detail.ParentIdentity);
                Assert.Equal(new[] { "Total", "Name" }, detail.Cells.Select(cell => cell.Column).ToArray());
                Assert.Equal(new[] { "7", " Alpha Ω " }, detail.Cells.Select(cell => cell.ProtectedObserved).ToArray());
                Assert.All(detail.Cells, cell => Assert.Equal(1, cell.Row));
                Assert.Equal("0", Actual(Read(page, BrowserReadKind.TextContent, "#counter")));
                Assert.Equal("Empty key", Actual(Row(page, "#t", "Id", "", "Name")));
                ProviderObservation unreadable = Row(page, "#t", "Id", "42", "Other");
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                Assert.Empty(unreadable.Details[0].Cells);
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.TextContent, "#counter")));
                Assert.Equal("7", Actual(Row(page, "#t", "Id", "42", "Total")));
                Assert.Equal("read:row-missing", Row(page, "#t", "Id", "absent", "Name").ProviderCode);
                Assert.Equal("read:key-column-missing", Row(page, "#t", "Missing", "42", "Name").ProviderCode);
                Assert.Equal("read:column-missing", Row(page, "#t", "Id", "42", "Missing").ProviderCode);
                Assert.Equal("read:header-duplicate", Row(page, "#badHeaders", "Id", "42", "Id").ProviderCode);
                Assert.Equal("read:header-missing", Row(page, "#noHeaders", "Id", "42", "Id").ProviderCode);
                Assert.Equal("read:table-span-unsupported", Row(page, "#span", "Id", "42", "Id").ProviderCode);
                Assert.Equal("read:target-duplicate", Row(page, ".twice", "Id", "42", "Id").ProviderCode);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#duplicate", null, Cut(Budget), CancellationToken.None).Status);
                ProviderObservation duplicate = Row(page, "#t", "Id", "42", "Total");
                Assert.Equal(ProviderOperationStatus.Failed, duplicate.Status);
                Assert.Equal("read:row-duplicate", duplicate.ProviderCode);
                Assert.Empty(Assert.Single(duplicate.Details).Cells);
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.TextContent, "#counter")));
            });
        }

        //◆ EnterText inserts at the control's current caret/selection and reaches the page as
        //◆  per-character keyboard and input events; it never replaces the control's existing content. The page
        //◆  itself establishes and witnesses the caret before typing, exactly as a real authored page placing a
        //◆  caret for an edit-in-place control would (focus plus setSelectionRange on load is ordinary DOM
        //◆  behaviour, not a harness device): an HTML value attribute alone fixes the text but not the caret, so
        //◆  asserting a specific insertion point without first establishing one is a precondition defect, not a
        //◆  provider fact. This case was first authored assuming an unestablished caret defaults to the end of a
        //◆  prefilled value; a real native run showed that wrong (the typed text landed at the unestablished
        //◆  default position 0, producing "XYseed"), so the caret is now an explicit, witnessed precondition.
        //◆ The case is written to fail if the mapping is ever changed to a value-setting fill: a fill
        //◆  replaces the whole control text regardless of any caret, and raises one input event with no keydown or
        //◆  keyup at all.
        //◇ Three things are needed together. The retained prefix alone would still pass if some other
        //◇  replacing call happened to keep it; the key events alone would still pass if a replacing call also
        //◇  typed; and the end-insertion alone cannot distinguish "insert at the caret" from "always append at the
        //◇  string's end" (a fill-free bug that ignores the caret would also pass an end-only case). The second,
        //◇  middle-of-string leg below forces that distinction: it moves the caret away from the end through the
        //◇  page's own click handler and requires the next insertion to land there, not at the string's end.
        [Fact]
        public void ChromeProvider_EnterTextInsertsAtAnEstablishedCaret_AndReachesItAsPerCharacterKeyEvents()
        {
            const string html = "<input id=field value='seed'><button id=midcaret type=button>mid</button><div id=log></div><script>"
                + "var log=document.getElementById('log'),f=document.getElementById('field'),m=document.getElementById('midcaret');"
                + "['keydown','keyup','input'].forEach(function(n){f.addEventListener(n,function(e){log.textContent+=n+(e.key?':'+e.key:'')+';';});});"
                + "f.focus();f.setSelectionRange(f.value.length,f.value.length);"
                + "m.addEventListener('click',function(){f.focus();f.setSelectionRange(4,4);});"
                + "</script>";
            WithReadPage(html, page =>
            {
                Assert.Equal("seed", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                ProviderOperationOutcome typed = page.Execute(CommandIntent.EnterText, "#field", "XY", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, typed.Status);
                Assert.True(typed.DeliveryObserved);

                //◆ the witnessed end-of-value caret receives the insertion: a replacing fill would read "XY".
                Assert.Equal("seedXY", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ the page saw a keydown, an input and a keyup for each character, in that order: a
                //◆  replacing fill raises a single input and no key events.
                string events = Actual(Read(page, BrowserReadKind.TextContent, "#log"));
                Assert.Equal("keydown:X;input;keyup:X;keydown:Y;input;keyup:Y;", events);
                Assert.Equal(2, events.Split(';').Count(entry => entry == "input"));
                Assert.Equal(2, events.Split(';').Count(entry => entry.StartsWith("keydown:", StringComparison.Ordinal)));

                //◆ typing naturally leaves the caret right after what was just typed, so a further insertion
                //◆  continues at the end without any explicit re-positioning: the page is healthy afterwards.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "Z", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("seedXYZ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ the page's own click handler moves the caret to position 4 (between "seed" and "XYZ"),
                //◆  exactly as a real page's own "jump to position" control would; the next insertion must land
                //◆  there, never at the string's end, discriminating insertion-at-caret from unconditional append.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#midcaret", null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "M", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("seedMXYZ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#field", null, Cut(Budget), CancellationToken.None).Status);
            });
        }

        //◆ A click that reaches the page counts as delivered even when the replacement cannot finish.
        //◇ The click moves the field out of the original selector before the next interaction.
        [Fact]
        public void ChromeProvider_ReportsADeliveredReplacement_WhenItsClickCompletedAndTheNextStepNeverCould()
        {
            const string html = "<input id=field value='seed'><div id=log></div><script>"
                + "var log=document.getElementById('log'),f=document.getElementById('field');"
                + "f.addEventListener('click',function(){f.value='handler';f.id='moved';log.textContent+='clicked;';});"
                + "</script>";
            WithReadPage(html, page =>
            {
                Assert.Equal("seed", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                ProviderOperationOutcome partial = page.Execute(CommandIntent.ReplaceText, "#field", "AB",
                    Cut(NeverActionableBudget), CancellationToken.None);

                Assert.Equal("clicked;", Actual(Read(page, BrowserReadKind.TextContent, "#log")));
                Assert.Equal("handler", Actual(Read(page, BrowserReadKind.ControlValue, "#moved")));
                Assert.NotEqual(ProviderOperationStatus.Completed, partial.Status);
                Assert.True(partial.DeliveryObserved);
            });
        }

        //◆ ReplaceText makes the target's whole contents the authored text, and does it as real key events: the
        //◆ page sees the selection and the deletion and then one keydown/input/keyup per typed character, with no
        //◆ value assignment anywhere. EnterText's own meaning is untouched by it, which the same case checks by
        //◆ typing into the replaced field afterwards and watching the insertion continue rather than replace.
        //◆ The replacement does not depend on where the caret was: the case moves it into the middle first, so a
        //◆ course that merely typed, or that deleted only from the caret backwards, would leave the old text.
        //◇ Written to fail three distinct wrong implementations: a Fill would raise one input and no key events;
        //◇ a plain typing course would leave the seed in place; and a Backspace-without-select-all course would
        //◇ delete one character. The emptying leg then fixes that an empty authored value is an emptied field and
        //◇ not a skipped step, which a course short-circuiting on empty text would fail.
        [Fact]
        public void ChromeProvider_ReplaceTextClearsAndRetypesAsKeyEvents_LeavingEnterTextsOwnMeaningIntact()
        {
            const string html = "<input id=field value='seed'><button id=midcaret type=button>mid</button><div id=log></div><script>"
                + "var log=document.getElementById('log'),f=document.getElementById('field'),m=document.getElementById('midcaret');"
                + "['keydown','keyup','input'].forEach(function(n){f.addEventListener(n,function(e){log.textContent+=n+(e.key?':'+e.key:'')+';';});});"
                + "m.addEventListener('click',function(){f.focus();f.setSelectionRange(2,2);});"
                + "</script>";
            WithReadPage(html, page =>
            {
                Assert.Equal("seed", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                //◆ The caret starts in the middle of the existing value, so nothing below can succeed by
                //◆ appending or by deleting backwards from the end.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#midcaret", null, Cut(Budget), CancellationToken.None).Status);

                ProviderOperationOutcome replaced = page.Execute(CommandIntent.ReplaceText, "#field", "AB", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, replaced.Status);
                Assert.True(replaced.DeliveryObserved);
                Assert.Equal("AB", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ The page saw the deletion and each typed character as key events, and exactly one input per
                //◆ mutating step: a value-setting fill raises one input and no keydown at all.
                string events = Actual(Read(page, BrowserReadKind.TextContent, "#log"));
                Assert.Contains("keydown:Backspace;", events, StringComparison.Ordinal);
                Assert.Contains("keydown:A;input;keyup:A;keydown:B;input;keyup:B;", events, StringComparison.Ordinal);
                Assert.Equal(3, events.Split(';').Count(entry => entry == "input"));
                Assert.Equal(2, events.Split(';').Count(entry => entry == "keydown:A" || entry == "keydown:B"));
                //◆ One Backspace, not one per existing character: the selection is what the deletion removes.
                Assert.Equal(1, events.Split(';').Count(entry => entry == "keydown:Backspace"));

                //◆ EnterText still means insertion, immediately after a replacement on the same field: the
                //◆ replacement left a real caret after what it typed, and the next typing continues there.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "C", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("ABC", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ An empty authored value empties the field: the deletion still happens and the typing step
                //◆ types nothing, which is a replacement by an empty text and not a skipped course.
                ProviderOperationOutcome emptied = page.Execute(CommandIntent.ReplaceText, "#field", "", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, emptied.Status);
                Assert.True(emptied.DeliveryObserved);
                Assert.Equal("", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ An ambiguous target is refused by the one resolution this course makes, with nothing
                //◆ dispatched, and a target that is not there is waited for inside the cut and then Expired --
                //◆ never reported as a delivered replacement.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ReplaceText, "#field", "ok", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("ok", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                ProviderOperationOutcome nowhere = page.Execute(CommandIntent.ReplaceText, "#absent", "x", Cut(TimeSpan.FromMilliseconds(400)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, nowhere.Status);
                Assert.False(nowhere.DeliveryObserved);
                //◆ And the page is healthy afterwards: the field the course did reach still holds its text.
                Assert.Equal("ok", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
            });
        }

        [Fact]
        public void ChromeProvider_RoleTableUsesNamedKeyAndAuthoredColumnOrder_InAnIndependentBrowser()
        {
            WithReadPage("<div role=table id=t><div role=row><span role=columnheader>Total</span><span role=columnheader>Id</span><span role=columnheader>Name</span></div><div role=row><span role=cell>9</span><span role=cell>99</span><span role=cell>Beta</span></div><div role=row><span role=cell>7</span><span role=cell>42</span><span role=cell>Alpha</span></div></div>", page =>
            {
                ProviderObservation selected = Row(page, "#t", "Id", "42", "Name", "Total");
                Assert.Equal(ProviderOperationStatus.Completed, selected.Status);
                CommandDetail row = Assert.Single(selected.Details);
                Assert.Equal("42", row.Identity);
                Assert.Equal("#t", row.ParentIdentity);
                Assert.Equal(new[] { "Name", "Total" }, row.Cells.Select(cell => cell.Column).ToArray());
                Assert.Equal(new[] { "Alpha", "7" }, row.Cells.Select(cell => cell.ProtectedObserved).ToArray());
                Assert.All(row.Cells, cell => Assert.Equal(1, cell.Row));
            });
        }
        //◆ One pinned grammar for every top-level target: the same answer must come back for a CSS target
        //◆  and for a non-CSS one, in reads and in actions alike, because both resolve through the SDK's own
        //◆  Locator over the authored text. The read is one atomic evaluation of that locator, so a non-CSS
        //◆  target is a real target here and not an unreadable query, and the authored text reaches the browser
        //◆  unchanged in each case.
        [Fact]
        public void ChromeProvider_ReadsAndActsThroughOneLocatorGrammar_ForCssAndNonCssTargets()
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, GrammarPage(), null, Cut(Budget), CancellationToken.None).Status);

                    //◆ the same cell, asked for twice through two grammars of the one locator.
                    Assert.Equal("hello", Actual(Read(page, BrowserReadKind.TextContent, "#greeting")));
                    Assert.Equal("hello", Actual(Read(page, BrowserReadKind.TextContent, "text=hello")));
                    Assert.Equal("", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                    Assert.Equal("", Actual(Read(page, BrowserReadKind.ControlValue, "role=textbox")));
                    Assert.Equal("true", Actual(Read(page, BrowserReadKind.Visibility, "#greeting")));
                    Assert.Equal("true", Actual(Read(page, BrowserReadKind.Visibility, "text=hello")));

                    //◆ and one strict effect per act, through either grammar, each recorded once.
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "text=act", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("clicked;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#act", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("clicked;clicked;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    //◆ the text entry takes that grammar too, and the authored value arrives as authored.
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "role=textbox", "typed Ω", Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("typed Ω", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                    Assert.Equal("typed Ω", Actual(Read(page, BrowserReadKind.ControlValue, "role=textbox")));
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithAccountedCleanup(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("the grammar assertion and retirement both failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ The resolution's own duties, in one session on one page: zero matches wait inside this call's
        //◆  own cut and, if that cut lapses first, answer Expired with nothing dispatched; many matches refuse
        //◆  before any effect, which is the one settled negative this resolution can establish; one allows
        //◆  exactly one strict act; a withdrawal with nothing dispatched is unknown completion and never a
        //◆  negative about the page; and the session stays healthy after every one of those. #clicks is the
        //◆  effect witness throughout: every refusal and lapse leaves it unchanged.
        //◆ Limits this case does NOT claim: the interleaving between the count and the dispatch is not
        //◆  forced, because no seam for that exists here and none is added — the no-double-effect fact is taken
        //◆  at the real boundary of one ask and one record. A count establishes nothing about the DOM staying
        //◆  put, and the withdrawal leg never claims which wait observed it.
        [Fact]
        public void ChromeProvider_WaitsDelayedRefusesAmbiguousAndDispatchesOneEffect_UnderItsOwnCut()
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, ResolutionPage(), null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    //◆ zero matches wait: #late exists only after 700 ms, and the act lands on it once that
                    //◆  observation is real rather than answering the page's negative before it could be.
                    ProviderOperationOutcome late = page.Execute(CommandIntent.ActivateTarget, "#late", null, Cut(Budget), CancellationToken.None);
                    Assert.Equal(ProviderOperationStatus.Completed, late.Status);
                    Assert.True(late.DeliveryObserved);
                    Assert.Equal("late;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    //◆ many matches refuse before any effect, and the witness is unchanged by the refusal.
                    ProviderOperationOutcome ambiguous = page.Execute(CommandIntent.ActivateTarget, ".dup", null, Cut(Budget), CancellationToken.None);
                    Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                    Assert.Equal("target-duplicate", ambiguous.ProviderCode);
                    Assert.False(ambiguous.DeliveryObserved);
                    Assert.Equal("late;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                    ProviderObservation duplicate = Read(page, BrowserReadKind.TextContent, ".dup");
                    Assert.Equal(ProviderOperationStatus.Failed, duplicate.Status);
                    Assert.Equal("read:target-duplicate", duplicate.ProviderCode);

                    //◆ one allows one act, once: #once leaves the DOM as its own effect, so a replay or a
                    //◆  second dispatch would be visible as a second record.
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#once", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("late;once;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    //◆ and a target that is not there is waited for, never declared absent: the wait ends
                    //◆  at this call's OWN cut and answers Expired with nothing dispatched, because a lapsed
                    //◆  budget is not the page's settled negative however many times zero was observed inside
                    //◆  it. The selector that left the DOM and the one that never existed answer alike.
                    foreach (string absent in new[] { "#once", "#never" })
                    {
                        ProviderOperationOutcome waited = page.Execute(CommandIntent.ActivateTarget, absent, null, Cut(NeverActionableBudget), CancellationToken.None);
                        Assert.Equal(ProviderOperationStatus.Expired, waited.Status);
                        //◇ The cut can end during a count or between polls; neither phase is forced here.
                        Assert.False(waited.DeliveryObserved);
                        Assert.Equal("late;once;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                    }

                    //◆ a withdrawal while nothing has been dispatched: unknown completion, no effect, and no
                    //◆  claim about which of this call's waits observed it.
                    using (var withdrawn = new CancellationTokenSource())
                    {
                        var acting = new Background<ProviderOperationOutcome>(
                            () => page.Execute(CommandIntent.ActivateTarget, "#never", null, Cut(Budget), withdrawn.Token));
                        Thread.Sleep(200);
                        withdrawn.Cancel();
                        ProviderOperationOutcome stopped = acting.Result();
                        Assert.Equal(ProviderOperationStatus.CompletionUnknown, stopped.Status);
                        Assert.False(stopped.DeliveryObserved);
                    }
                    Assert.Equal("late;once;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    //◆ and the session is healthy after every one of those negatives.
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#late", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("late;once;late;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithAccountedCleanup(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("the resolution assertion and retirement both failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        //◆ a deliberately short cut for the one leg whose whole point is returning at its own cut, chosen
        //◆  to establish that cheaply (seconds, not a whole default budget). That the resolution round trip settles
        //◆  well inside it, leaving the action's own dispatch as what actually lapses it, is observed at the case's
        //◆  own ActivateTarget/Resolved call site, not a timing property this value guarantees by itself.
        private static readonly TimeSpan NeverActionableBudget = TimeSpan.FromSeconds(3);
        private static readonly OwnedScope Scope = new OwnedScope("scope-chrome", OwnedScopeKind.Execution);
        private static readonly SessionRef Session = new SessionRef("exec-1", "session-1", 1);

        private static MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        private static readonly FrameBounds Bounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200), 60);

        private static BrowserLaunchTerms Terms()
        {
            return new BrowserLaunchTerms(PinnedChrome.Image, PinnedChrome.ProfileRoot(), 800, 600);
        }

        private static string GreetingPage()
        {
            const string html = "<title>mega</title><h1 id='greeting'>hello</h1><script>console.log('mega-console-fact')</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static IProviderPage Opened(ChromeProvider provider, JobLaunchedChrome launcher, BrowserLaunchTerms launch = null)
        {
            Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
            IProviderPage page;
            ImmutableArray<ProcessRef> members;
            string code;
            ProviderDiagnostics diagnostics;
            Assert.Equal(ProviderStatus.Done, provider.Open(launch ?? Terms(), Scope, new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
            Assert.NotNull(page);
            Assert.Same(launcher.Root, Assert.Single(members));
            return page;
        }

        //◇ a page that repaints continuously, so the screencast keeps producing frames.
        private static string AnimatedPage()
        {
            const string html = "<div id='tick'>0</div><script>setInterval(function () { document.getElementById('tick').textContent = String(Date.now()); }, 30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ a page that really repaints for about a second and then stops for good: #tick changes every 30 ms
        //◆  for 32 updates and the interval clears itself, so nothing in this document drives a later paint.
        private static string SettlingPage()
        {
            const string html = "<div id='tick'>0</div><script>var n = 0; var h = setInterval(function () { n++; document.getElementById('tick').textContent = String(n); if (n >= 32) clearInterval(h); }, 30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ a page with two known full-viewport colours and its own witness of each actual PAINT: on load the
        //◆  fill is the start colour and #state becomes "start" only after two animation frames. #margin is a
        //◆  small OUTER-MARGIN-ONLY repaint (top-left 8x8, never the sampled middle half) that keeps the cast
        //◆  fed until a real stop action (#stopMargin) clears it; a click on the fill then paints the final
        //◆  colour and witnesses it the same way, clearing the margin too (idempotent), so no animation runs
        //◆  after the final transition.
        private static string TwoStatePage()
        {
            string html = "<style>html,body{margin:0;height:100%;overflow:hidden}"
                + "#fill{position:fixed;left:0;top:0;width:100%;height:100%;background:" + Rgb(StartFill) + "}"
                + "#margin{position:fixed;left:0;top:0;width:8px;height:8px;background:#000}"
                + "#state{position:fixed;left:-9999px;top:0}"
                + "#stopMargin{position:fixed;left:8px;top:24px;width:8px;height:8px}</style>"
                + "<div id='fill'></div><div id='margin'></div><div id='state'></div>"
                + "<div id='stopMargin'></div><script>"
                + "var fill=document.getElementById('fill'),margin=document.getElementById('margin'),"
                + "state=document.getElementById('state'),stop=document.getElementById('stopMargin');"
                + "var mn=0,mh=setInterval(function(){mn++;margin.style.background=(mn%2?'#fff':'#000');},30);"
                + "stop.addEventListener('click',function(){clearInterval(mh);});"
                + "function painted(name){requestAnimationFrame(function(){requestAnimationFrame(function(){"
                + "state.textContent=name;});});}"
                + "fill.addEventListener('click',function(){clearInterval(mh);fill.style.background='"
                + Rgb(FinalFill) + "';painted('final');});painted('start');</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ the picture reader: this page hands exactly the delivered base64 text to the BROWSER'S OWN image
        //◆  decoder, draws the picture at its natural size and publishes that size and the mean colour of its
        //◆  middle half as text. A mean over a region, never one pixel, so lossy JPEG noise cannot decide the
        //◆  answer; the middle half, so no edge reaches it. A decode or canvas failure publishes its own text
        //◆  instead of a colour, so it fails the reading caller rather than passing as a zero.
        //◇ The base64 is appended unescaped between two escaped halves: its alphabet (A-Z a-z 0-9 + / =) needs
        //◇  no percent-encoding inside a data URL, and the framework's own escape refuses an input this long.
        private static string PictureReaderPage(string encoded)
        {
            const string head = "<style>html,body{margin:0;background:#000}</style><img id='picture'>"
                + "<div id='probe'></div><script>var i=document.getElementById('picture'),"
                + "out=document.getElementById('probe');i.onload=function(){try{"
                + "var c=document.createElement('canvas');c.width=i.naturalWidth;c.height=i.naturalHeight;"
                + "var x=c.getContext('2d');x.drawImage(i,0,0);var w=c.width,h=c.height,"
                + "sx=Math.floor(w/4),sy=Math.floor(h/4),sw=Math.max(1,Math.floor(w/2)),"
                + "sh=Math.max(1,Math.floor(h/2));var d=x.getImageData(sx,sy,sw,sh).data,r=0,g=0,b=0,"
                + "n=d.length/4;for(var k=0;k<d.length;k+=4){r+=d[k];g+=d[k+1];b+=d[k+2];}"
                + "out.textContent=w+','+h+','+Math.round(r/n)+','+Math.round(g/n)+','+Math.round(b/n);}"
                + "catch(e){out.textContent='read-failed:'+e.message;}};"
                + "i.onerror=function(){out.textContent='decode-failed';};i.src='data:image/jpeg;base64,";
            const string tail = "';</script>";
            return "data:text/html," + Uri.EscapeDataString(head) + encoded + Uri.EscapeDataString(tail);
        }

        //◆ a page whose load is held by a busy script for about 2.5 s; #act records a click in #result.
        private static string BusyPage()
        {
            const string html = "<button id='act' onclick=\"document.getElementById('result').textContent='clicked'\">act</button><div id='result'>none</div><script>var end = Date.now() + 2500; while (Date.now() < end) {}</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ a never-actionable target and an ordinary one, each recording its own arrival in #clicks, so a
        //◆  case can tell an action that never landed from one that did and can prove no late replay.
        private static string HiddenTargetPage()
        {
            const string html = "<div id='hidden' style='display:none' onclick=\"document.getElementById('clicks').textContent+='hidden;'\">hidden</div>"
                + "<button id='visible' type='button' onclick=\"document.getElementById('clicks').textContent+='visible;'\">visible</button>"
                + "<div id='clicks'></div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ one element for each read kind and one acting target, so a case can ask for the same answer
        //◆  through a CSS target and through a non-CSS one: #greeting carries the only "hello", #field is the
        //◆  only textbox, and #act records each arrival in #clicks under its own word, so no record's text can
        //◆  later match an acting target's own selector.
        private static string GrammarPage()
        {
            const string html = "<p id='greeting'>hello</p><input id='field'>"
                + "<button id='act' type='button' onclick=\"document.getElementById('clicks').textContent+='clicked;'\">act</button>"
                + "<div id='clicks'></div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ the resolution page: #late appears only after 700 ms, two buttons share class dup, #once removes
        //◆  itself as its own effect, and #never is never present. Every acting target records its own arrival
        //◆  in #clicks, so one read of that text tells a dispatched effect from a refusal.
        private static string ResolutionPage()
        {
            const string html = "<div id='clicks'></div>"
                + "<button class='dup' type='button' onclick=\"document.getElementById('clicks').textContent+='dup;'\">one</button>"
                + "<button class='dup' type='button' onclick=\"document.getElementById('clicks').textContent+='dup;'\">two</button>"
                + "<button id='once' type='button'>once</button>"
                + "<script>var clicks=document.getElementById('clicks'),once=document.getElementById('once');"
                + "once.addEventListener('click',function(){clicks.textContent+='once;';once.remove();});"
                + "setTimeout(function(){var late=document.createElement('button');late.id='late';"
                + "late.type='button';late.textContent='late';"
                + "late.addEventListener('click',function(){clicks.textContent+='late;';});"
                + "document.body.appendChild(late);},700)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ waits (bounded by the real-time watchdog, never throwing) until the condition holds.
        private static bool Within(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        private void RetiredWithAccountedCleanup(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            RetiredWithAccountedCleanup(provider, launcher, TimeProvider.System);
        }

        //◆ for a case whose provider received a substitute clock: this course's own first cut is stamped on
        //◆  that same clock, as every later pass's is, so none of them is a coordinate from another domain.
        private void RetiredWithAccountedCleanup(ChromeProvider provider, JobLaunchedChrome launcher, TimeProvider clock)
        {
            RetiredWithAccountedCleanup(provider, launcher, Stamped(clock, Budget), clock);
        }

        //◆ what a failing retirement needs in its receipt: the exact driver-identification branch the
        //◆  provider recorded, its own answer, and where the witness asset was looked for and whether it was
        //◆  there. It reads only the provider's existing internal diagnostic and the test's own filesystem view;
        //◆  it is not a product seam and it establishes nothing by itself.
        //◆ the pass cap for the two courses that drive their own passes on the shipping pass length, and
        //◆  the pause between passes everywhere. The courses that retire through this file's own cleanup helper
        //◆  are bounded by their one aggregate wall instead, which is what fails a driver that never signals.
        private const int RetirePasses = 20;
        private const int RetirePauseMilliseconds = 100;

        private static string DriverDiagnosis(ChromeProvider provider, ProviderCloseOutcome retired, ProviderStatus firstStatus, int passes)
        {
            string identity;
            try { identity = provider.ReadRetirementDiagnosis(); }
            catch (Exception) { identity = "unreadable"; }
            string asset = "unknown";
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, Path.Combine("MegaAssets", "DriverStartupWitness.js"));
                asset = (File.Exists(path) ? "present" : "absent") + " at " + path;
            }
            catch (Exception) { asset = "unresolved"; }
            return "provider retirement " + retired.Status.ToString()
                + ", callbacks still running " + retired.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture)
                + "; first pass answered " + firstStatus.ToString()
                + "; passes spent " + passes.ToString(CultureInfo.InvariantCulture)
                + "; driver identification branch '" + identity + "'"
                + "; witness asset " + asset
                + "; base directory " + AppContext.BaseDirectory;
        }

        //◆ every owned leaf's identifier, settled status and fixed reason code, for a receipt line or a
        //◆  failure message. It reads only the facts the port already returned and establishes nothing itself;
        //◆  an unestablished (default) array is named as such rather than read as empty.
        private static string Described(ImmutableArray<BrowserProfileCleanup> profiles)
        {
            if (profiles.IsDefault) return "unestablished";
            string described = profiles.Length.ToString(CultureInfo.InvariantCulture) + "[";
            foreach (BrowserProfileCleanup profile in profiles)
            {
                if (profile == null) { described += "unestablished;"; continue; }
                described += (profile.LeafId ?? "unestablished") + "=" + profile.Status.ToString();
                if (profile.Reason != null) described += "/" + profile.Reason;
                described += ";";
            }
            return described + "]";
        }

        //◆ one cut of `bound`, stamped on the clock whose domain it is meant for. A cut carries no clock
        //◆  reference, and the provider measures the elapsed time of every cut it receives on ITS OWN clock, so a
        //◆  later pass's cut must be stamped on the same clock that provider was given: one stamped elsewhere is
        //◆  not a coordinate in that domain, and a substitute that has advanced reads it as long lapsed and
        //◆  answers Expired about nothing. This is the pattern the leased-custody cases already use.
        private static MonotonicCut Stamped(TimeProvider clock, TimeSpan bound)
        {
            return new MonotonicCut(clock.GetTimestamp(), bound);
        }

        //◆ clock is the SAME TimeProvider this provider received, because this course stamps every pass
        //◆  after the first from it (see Stamped). The aggregate wall below stays real time deliberately: the
        //◆  containment of this suite's own course is not something a subject's clock may extend or shorten.
        //◆  The launcher's own retirement cut below stays on the system clock, which is the clock that
        //◆  arrangement itself reads when it answers.
        private void RetiredWithAccountedCleanup(ChromeProvider provider, JobLaunchedChrome launcher, MonotonicCut cut, TimeProvider clock)
        {
            var failures = new List<Exception>();
            try
            {
                if (provider != null)
                {
                    //◆ Retire is asked again while it answers unsettled, each pass on its own fresh cut,
                    //◆  which its contract permits ("Each retry uses its own cut and never publishes late setup").
                    //◆  The success bar is unchanged and is still an actual observed exit reaching Done: a pass that
                    //◆  answers Expired or Unknown is never accepted, and the bound below is what fails the case.
                    //◆ Two bounds hold together, and the course ends at whichever is reached first: the
                    //◆  existing maximum pass count, so a course whose passes refuse fast still fails in seconds
                    //◆  rather than issuing hundreds of them; and ONE aggregate wall of this suite's own existing
                    //◆  Budget length over every pass AFTER the first, so a course whose passes each spend their
                    //◆  whole cut is cut off there. The first pass keeps the caller's supplied cut exactly as it
                    //◆  was, and every later pass takes a fresh cut of the shipping pass length capped by whatever
                    //◆  that wall has left, so each call still carries a real own cut of its own.
                    //◆ The wall is a no-new-pass bound and never an interrupt: a call already in flight keeps
                    //◆  its own cut, so the worst case is the first cut, plus the wall, plus one last pass.
                    //◆ It is test containment and never a product deadline: nothing here shortens, lengthens
                    //◆  or reinterprets any cut the product itself owns, and a stuck retirement now discloses what
                    //◆  it was holding rather than spending about twenty minutes on one event.
                    //◇ Neither the SDK's Dispose returning nor its closed flag is a join, so the driver may not
                    //◇  have signalled when the first pass polls once. Convergence across passes is the thing
                    //◇  shipping needs; one pass sufficing is deliberately not claimed here, and a healthy course
                    //◇  still converges in its first passes well inside this wall.
                    int passes = 0;
                    ProviderCloseOutcome retired = null;
                    ProviderStatus firstStatus = ProviderStatus.Unknown;
                    Stopwatch wall = Stopwatch.StartNew();
                    while (passes < RetirePasses)
                    {
                        TimeSpan left = Budget - wall.Elapsed;
                        if (passes > 0 && left <= TimeSpan.Zero) break;
                        //◆ no owned-scope fact is relayed anywhere in this course, so the provider's only
                        //◆  evidence for its driver is the release of its own pin. That is the direct native route
                        //◆  and it is what every case reaching here exercises; the relayed-fact route is covered
                        //◆  separately and never substitutes for this one.
                        retired = provider.Retire(null, null, passes == 0 ? cut : Stamped(clock, left < PassBudget ? left : PassBudget), CancellationToken.None);
                        if (passes == 0) firstStatus = retired.Status;
                        passes++;
                        if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                        if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                        if (Budget - wall.Elapsed > TimeSpan.Zero) Thread.Sleep(RetirePauseMilliseconds);
                    }
                    wall.Stop();
                    //◆ Surfaced unconditionally, success included: a convergence regression that moves this
                    //◆  from pass 1 to the whole wall must be visible in an ordinary passing receipt, not only
                    //◆  discoverable by reading a failure that never happens. This writes to the test's own
                    //◆  ordinary output and asserts nothing.
                    _output.WriteLine("provider retirement first pass answered " + firstStatus.ToString()
                        + "; converged to " + retired.Status.ToString() + " after " + passes.ToString(CultureInfo.InvariantCulture)
                        + " passes in " + wall.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)
                        + " s of this course's own " + Budget.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture) + " s wall"
                        + "; callbacks still running " + retired.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture));
                    //◆ The oracles below are unchanged. This only adds, on a retirement that never reached
                    //◆  Done, the branch the provider actually reached, the asset base it resolved, the first pass's
                    //◆  answer and how many passes were spent, so a receipt names the cause instead of leaving it to
                    //◆  be guessed. It asserts nothing and changes no cleanup.
                    if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                        failures.Add(new InvalidOperationException(DriverDiagnosis(provider, retired, firstStatus, passes)));
                    Assert.Equal(ProviderStatus.Done, retired.Status);
                    Assert.Equal(0, retired.CallbacksStillRunning);
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status);
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
            catch (Exception failure) { failures.Add(failure); }
            //◆ Owned-profile cleanup follows actual provider join, launcher retirement and Job emptiness,
            //◆  before fixture disposal: Mechanism/owned-Job proof only, never B1 containment or shipping-host
            //◆  proof.
            if (failures.Count == 0 && provider != null)
            {
                try { AccountOwnedProfiles(provider); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("provider retirement and owned Job cleanup failed", failures);
        }

        //◆ Attempts this provider's one owned-profile removal and accounts its answer against the leaves
        //◆  it already held: every `before` leaf appears exactly once in the answer, with no duplicate and no
        //◆  leaf left Pending, so an empty or short answer cannot pass vacuously. Removed/AlreadyAbsent are
        //◆  confirmed by the leaf's real absence below the profile root; Retained keeps its own non-empty reason
        //◆  and its leaf identity, with the real path left untouched. REQ-023 promises a bounded attempt and a
        //◆  truthful disclosure, never physical absence, so a typed Retained leaf is accounted residue here, not
        //◆  a failure; this call's return is the synchronous attempt's own answer, never a submitted task. The
        //◆  tally is written unconditionally so an ordinary passing receipt still names every outcome.
        private void AccountOwnedProfiles(ChromeProvider provider)
        {
            ImmutableArray<BrowserProfileCleanup> before = provider.ReadProfiles();
            ImmutableArray<BrowserProfileCleanup> after = provider.RemoveOwnedProfiles();
            _output.WriteLine("owned profiles before the removal attempt " + Described(before) + "; after it " + Described(after));
            Assert.False(before.IsDefault);
            Assert.False(after.IsDefault);
            Assert.Equal(before.Length, after.Length);
            int removed = 0, absent = 0, retained = 0;
            var accounted = new HashSet<string>(StringComparer.Ordinal);
            foreach (BrowserProfileCleanup leaf in after)
            {
                Assert.NotNull(leaf);
                string leafId = leaf.LeafId ?? "unestablished";
                Assert.True(accounted.Add(leafId), "owned profile leaf '" + leafId + "' is accounted more than once: " + Described(after));
                Assert.Contains(before, owned => owned != null && owned.LeafId == leaf.LeafId);
                if (leaf.Status == BrowserProfileCleanupStatus.Removed || leaf.Status == BrowserProfileCleanupStatus.AlreadyAbsent)
                {
                    if (leaf.Status == BrowserProfileCleanupStatus.Removed) removed++; else absent++;
                    Assert.False(Directory.Exists(Path.Combine(PinnedChrome.ProfileRoot(), leafId)),
                        "owned profile leaf '" + leafId + "' answered " + leaf.Status + " but its directory is still present under the profile root");
                }
                else if (leaf.Status == BrowserProfileCleanupStatus.Retained)
                {
                    retained++;
                    Assert.False(string.IsNullOrEmpty(leaf.Reason), "owned profile leaf '" + leafId + "' answered Retained with no reason: " + Described(after));
                }
                else
                {
                    Assert.True(false, "owned profile leaf '" + leafId + "' never settled (answered " + leaf.Status
                        + ") after its one owned attempt returned: " + Described(after));
                }
            }
            foreach (BrowserProfileCleanup owned in before)
                Assert.True(accounted.Contains(owned.LeafId ?? "unestablished"), "owned profile leaf '" + (owned.LeafId ?? "unestablished")
                    + "' was owned before the attempt but is missing from its answer: " + Described(after));
            _output.WriteLine("owned profile tally: " + removed.ToString(CultureInfo.InvariantCulture) + " Removed, "
                + absent.ToString(CultureInfo.InvariantCulture) + " AlreadyAbsent, "
                + retained.ToString(CultureInfo.InvariantCulture) + " Retained (residue, not a failure)");
        }

        private static void Eventually(Func<bool> condition, string what)
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) throw new TimeoutException(what);
                Thread.Sleep(20);
            }
        }

        //◇ B1 observes the contained members after the Open and after the completed navigation, each on its own held
        //◇ task, so the case waits (bounded) for each count.
        [Fact]
        public void ChromeProvider_OpensABlankPageCapturesActsAndReads_AndJoinsEveryTailOnRetire()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                Assert.Equal(BrowserLaunchContainment.None, provider.ReadBrowserLaunchContainment());
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProcessContainment.OwnedJob, launcher.Containment);
                Assert.Equal(BrowserLaunchContainment.Contained, provider.ReadBrowserLaunchContainment());
                Assert.True(Within(() => launcher.Observations == 1));
                ProviderObservation blank = page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "body *", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, blank.Status);
                Assert.Equal(Disposition.Absent, Assert.Single(blank.Details).Observation);
                ScreencastOutcome cast = page.Subscribe(new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200), 60), Session, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, cast.Status);
                Assert.Equal(1, ingress.Begins);
                page.BeginOperationSpan();
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, navigated.Status);
                Assert.True(navigated.DeliveryObserved);
                //◆ the page's console text is NOT in this command's answer: it is an asynchronous observation
                //◆  of the session, read on its own execution-scoped order with its own receipt time. The same
                //◆  entry, the same receipt-time requirement and the same no-fabrication rule are asserted there.
                Assert.DoesNotContain(navigated.Diagnostics, entry => entry.Kind == "console.log");
                SessionDiagnosticsReading logged = provider.ReadSessionDiagnostics(0);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, logged.Status);
                Assert.Contains(logged.Events, each => each.Kind == "console.log" && each.Message == "mega-console-fact"
                    && each.Observed != null && each.Sequence > 0 && each.Session != null);
                Assert.Equal(DiagnosticsCollection.Observed, logged.Collection);
                Assert.Equal(DiagnosticsCollection.Observed, navigated.Collection);
                Assert.True(Within(() => launcher.Observations == 2));
                FrameEvent frame = ingress.AwaitFrame();
                //◆ the callback hands over the message's own base64 JPEG text and decodes nothing: "/9j/" is
                //◆  the encoding of the FF D8 FF a JPEG starts with. Its pixel size is read where the selected
                //◆  sample is decoded, which is this box's delivery activity and not this provider.
                Assert.StartsWith("/9j/", frame.Encoded, StringComparison.Ordinal);
                Assert.True(frame.Encoded.Length % 4 == 0, "a whole base64 quad length: " + frame.Encoded.Length);
                Assert.Same(Session, frame.Session);
                Assert.Equal("exec-1", frame.ExecutionId);
                Assert.Equal(ScriptedHostObservation.Domain, frame.Source.ClockDomain);
                Assert.False(frame.Source.SourceKnown);
                ProviderObservation read = page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#greeting", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, read.Status);
                Assert.Equal("hello", Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved);
                ProviderOperationOutcome clicked = page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, clicked.Status);
                ProviderCloseOutcome unsubscribed = page.Unsubscribe(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, unsubscribed.Status);
                Assert.Equal(1, ingress.Ends);
                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.False(page.ReadPageClosed().Closed);
                RetiredWithAccountedCleanup(provider, launcher);
                //◆ this representative healthy course must retire cleanly, not merely eventually: its own
                //◆  teardown raised no fault at all, so a retirement that only reached Done by retrying after a
                //◆  self-induced one fails here. Read from the disclosure this owner already keeps; courses that
                //◆  legitimately need a later pass are not held to it.
                Assert.Equal("0/none", Field(provider.ReadRetirementDiagnosis(), "cutFaultsEver"));
                //◆ and the Done this course reached is the answer that closed evidence admission: the same
                //◆  disclosure says closed afterwards. It says nothing about a late entry being refused, which no
                //◆  Fact here observes.
                Assert.Equal("closed", Field(provider.ReadRetirementDiagnosis(), "evidenceAdmission"));
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Equal(1, launcher.Launches);
            }
        }

        //◇ The early Retire returns at its own cut while the callback is still held: the hold ends by this case's
        //◇ release, never by its watchdog. Actual animated-page progress precedes arming; the held Frame's own
        //◇ completion, rather than a warmup frame, must precede the reservation's end.
        [Fact]
        public void ChromeProvider_RetireStaysUnfinished_UntilTheScreencastCallbackAndReservationEndJoin()
        {
            var launcher = new JobLaunchedChrome();
            var held = new Hold();
            var ending = new Hold();
            var ingress = new RecordingIngress { HoldSubscriptionEnd = ending };
            Background<ProviderCloseOutcome> retirement = null;
            ChromeProvider provider = null;
            BrowserLaunchTerms launch = null;
            var failures = new List<Exception>();
            try
            {
                provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                launch = Terms();
                IProviderPage page = Opened(provider, launcher, launch);
                ProviderOperationOutcome navigation = page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, navigation.Status);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                AssertFrameForSession(ingress.AwaitFrame());
                ingress.HoldNext(held);
                held.AwaitEntered(() => ingress.Describe() + "; navigation status=" + navigation.Status + "; control lost=" + provider.ReadDisconnect().Disconnected + "; page closed=" + page.ReadPageClosed().Closed + "; root exited=" + launcher.RootExited);
                AssertFrameForSession(ingress.HeldEvent(held));
                int entered = ingress.HeldEnqueueIndex(held);
                Assert.True(entered >= 0, "the held frame has no enqueue order");
                Assert.Equal(-1, ingress.HeldCompletionIndex(held));
                ProviderCloseOutcome early = provider.Retire(null, null, Cut(TimeSpan.FromSeconds(3)), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, early.Status);
                Assert.True(early.CallbacksStillRunning > 0);
                //◆ a retirement that answered unfinished with this callback still inside the owner has NOT
                //◆  closed evidence admission: only an eligible Done closes it, so a course that sealed on entry
                //◆  to Retire, or on a lapsed pass, fails here while every other oracle below still passes.
                Assert.Equal("open", Field(provider.ReadRetirementDiagnosis(), "evidenceAdmission"));
                Assert.Equal(-1, ingress.HeldCompletionIndex(held));
                held.Release();
                retirement = new Background<ProviderCloseOutcome>(
                    () => provider.Retire(null, null, Cut(Budget), CancellationToken.None));
                ending.AwaitEntered();
                ProviderCloseOutcome beforeEnd = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, beforeEnd.Status);
                Assert.True(beforeEnd.CallbacksStillRunning > 0);
                Assert.Equal(0, ingress.Ends);
                ending.Release();
                ProviderCloseOutcome joined = retirement.Result();
                retirement = null;
                Assert.Equal(ProviderStatus.Done, joined.Status);
                Assert.Equal(0, joined.CallbacksStillRunning);
                //◆ and that Done is the act that closed it, with the held callback joined rather than refused.
                Assert.Equal("closed", Field(provider.ReadRetirementDiagnosis(), "evidenceAdmission"));
                string[] order = ingress.Order();
                int completed = ingress.HeldCompletionIndex(held);
                Assert.True(completed > entered && completed < order.Length, "the held frame did not complete after its enqueue");
                Assert.Equal("enqueued", order[completed]);
                Assert.True(completed < Array.IndexOf(order, "end"), "the held frame completed after the reservation ended");
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            }
            catch (Exception failure) { failures.Add(failure); }
            finally
            {
                try { held.Release(); }
                catch (Exception failure) { failures.Add(failure); }
                ending.Release();
                try { if (retirement != null) retirement.Result(); }
                catch (Exception failure) { failures.Add(failure); }
                try { RetiredWithAccountedCleanup(provider, launcher); }
                catch (Exception failure) { failures.Add(failure); }
                try { launcher.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count > 0)
                throw new AggregateException("held screencast cleanup at " + (launch == null ? "profile not created" : launch.ProfileRoot), failures);
        }

        //◆ actual frame identity and an encoded sample this box could admit; this is not a JPEG
        //◆  qualification, and the pixel size is not this provider's answer to give.
        private static void AssertFrameForSession(FrameEvent frame)
        {
            Assert.NotNull(frame);
            Assert.Equal(FrameEventKind.Frame, frame.Kind);
            Assert.False(string.IsNullOrEmpty(frame.Encoded));
            Assert.Equal(0, frame.Encoded.Length % 4);
            Assert.Same(Session, frame.Session);
            Assert.Equal("exec-1", frame.ExecutionId);
        }

        //◆ The combination the shipping order reaches and no other case here does: a live cast with a real
        //◆  delivered frame, a real callback KNOWN held, and then the scope owner stopping the exact registered
        //◆  SDK driver — in BrowserRetirement.Pass's own order, where the zero-cut stop fan-out precedes the
        //◆  owned-process retirement and the provider's own retirement follows it with that exact relayed answer.
        //◆  The duty is that the reservation still ends once and the provider's retirement still reaches Done.
        //◆ The held callback is load-bearing, not decoration: it blocks the SDK's own receive loop, so the
        //◆  disconnection this fan-out schedules cannot get past its blocking browser close to the SDK disposal,
        //◆  which is what leaves that driver genuinely alive for the scope owner to stop. That is why the hold
        //◆  exists here; this case makes no claim about how an unheld ordering would land.
        //◆ The hold must also be released by this case and never by its own watchdog: that watchdog THROWS
        //◆  inside the callback and the throw is carried into ingress as a provider degradation, which would
        //◆  silently shorten the staged window while every other oracle still passed. So after the join this
        //◆  case requires that no degradation reached ingress at all.
        //◆ Premises are established, never assumed: one adopted identity with its pin held, that process
        //◆  positively alive (an unsignalled pin answers Owed), the held frame observed as this session's own, and
        //◆  the stop revalidated against the registered creation time with its exit observed through the retained
        //◆  pin. Absence of a process is never read as the stop having worked.
        //◆ What a pass establishes is THIS combination only, and no absence of any other race; the stop is
        //◆  this arrangement's own mechanical one and is evidence about nothing in the shipping process owner.
        //◇ A failure here is the intended discriminator rather than noise: the message carries the ledger,
        //◇  cut-attempt and per-page standing, which is where an owner fix would have to come from.
        [Fact]
        public void ChromeProvider_JoinsItsReservationAndRetires_WhenTheScopeOwnerStoppedTheDriverUnderAHeldCastCallback()
        {
            StoppedDriverUnderHeldCallback(false);
        }

        //◆ The same combination, with ONE premise added and nothing taken away: the teardown is observed
        //◆  standing in its wait on the browser close before the driver is stopped. It is a positive control for
        //◆  that ordering and never a replacement for the case above, which keeps the unsynchronised shipping
        //◆  schedule it was staged for; both run the same course on their own fresh participants.
        [Fact]
        public void ChromeProvider_JoinsItsReservationAndRetires_WhenThatStopFindsItsTeardownAlreadyAwaitingTheClose()
        {
            StoppedDriverUnderHeldCallback(true);
        }

        //◆ awaitClosePhase adds the ordered control's own wait and changes nothing else. Every participant -
        //◆  launcher, provider, ingress, hold - is created here, so each invocation owns its own mutable state
        //◆  and neither case can see the other's; no production code knows which one is running.
        private void StoppedDriverUnderHeldCallback(bool awaitClosePhase)
        {
            var launcher = new JobLaunchedChrome();
            var held = new Hold();
            var ingress = new RecordingIngress();
            ChromeProvider provider = null;
            var failures = new List<Exception>();
            try
            {
                provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                AssertFrameForSession(ingress.AwaitFrame());
                Assert.Equal(1, ingress.Begins);
                Assert.Equal(0, ingress.Ends);

                //◆ the driver premise: one adopted identity, its pin held, and that exact process alive.
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this course proves nothing about it: " + provider.ReadRetirementDiagnosis());
                Assert.Equal(1, launcher.Registrations);
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                Assert.Equal(ExitPinRelease.Owed, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ a real cast callback, held and observed as held, carrying this session's own frame.
                ingress.HoldNext(held);
                held.AwaitEntered(() => ingress.Describe() + "; control lost=" + provider.ReadDisconnect().Disconnected
                    + "; page closed=" + page.ReadPageClosed().Closed);
                AssertFrameForSession(ingress.HeldEvent(held));

                //◆ the stop fan-out on its own zero cut, as the shipping retirement asks for it first. Its
                //◆  answer is RECORDED and never asserted: it is a request, not this case's subject.
                ProviderCloseOutcome fanOut = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                _output.WriteLine("the zero-cut stop fan-out answered " + fanOut.Status.ToString()
                    + " with callbacks still running " + fanOut.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture)
                    + "; phase " + Field(provider.ReadRetirementDiagnosis(), "cutPhase")
                    + "; " + ingress.Describe());

                //◆ read at once, with no wait of any kind: by the time that fan-out RETURNED, the close
                //◆  request had already been made. The phase is one label set in program order, so a label at
                //◆  or past the browser close's own submitted mark says that API returned its task - and any
                //◆  late connection's close, which is asked before it, had been made too.
                Assert.Contains(Field(provider.ReadRetirementDiagnosis(), "cutPhase"), new[]
                {
                    "browser-close-submitted", "driver-dispose-queued", "late-close-awaiting",
                    "browser-close-awaiting", "driver-dispose-awaiting", "ended", "ended-throwing"
                });

                //◆ the ordered control's own extra premise, and only its: the teardown is observed standing
                //◆  in its wait on the browser close before the driver is stopped. The unordered course above
                //◆  deliberately does NOT wait, so it keeps the shipping schedule it was staged for.
                if (awaitClosePhase)
                    Assert.True(Within(() => Field(provider.ReadRetirementDiagnosis(), "cutPhase") == "browser-close-awaiting"),
                        "the teardown never reached its own wait on the browser close: " + provider.ReadRetirementDiagnosis());

                //◆ re-established immediately before the stop, not only before the hold: that exact process
                //◆  must still be ALIVE here, because a teardown that cooperatively ended the driver first would
                //◆  leave this case stopping nothing, and a loss nobody forced must never read as a forced one.
                Assert.Equal(ExitPinRelease.Owed, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ the scope owner's own stop of that exact driver, revalidated, exit observed on the pin.
                Assert.True(launcher.KillDriver(),
                    "the registered driver was not stopped and observed exited through its own retained pin: " + provider.ReadRetirementDiagnosis());

                //◆ then the owned-process retirement, before the provider's, exactly as Pass orders them.
                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                _output.WriteLine("the owned scope's own retirement answered " + settled.Status.ToString()
                    + " with still owned [" + StillOwned(settled) + "]; releases " + launcher.Releases.ToString(CultureInfo.InvariantCulture));
                Assert.True(settled.Status == RetireOwnedStatus.Retired && !settled.StillOwned.IsDefault && settled.StillOwned.Length == 0,
                    "the scope owner could not establish every member's exit, so no owned-scope fact exists to relay: it answered "
                    + settled.Status + " still owning [" + StillOwned(settled) + "]: " + provider.ReadRetirementDiagnosis());
                Assert.Equal(1, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                held.Release();

                //◆ and the provider's own bounded course with that relayed answer, under the same two bounds
                //◆  this file's own cleanup course uses: the pass cap and one aggregate wall.
                int passes = 0;
                ProviderCloseOutcome retired = null;
                ProviderStatus firstStatus = ProviderStatus.Unknown;
                Stopwatch wall = Stopwatch.StartNew();
                while (passes < RetirePasses)
                {
                    TimeSpan left = Budget - wall.Elapsed;
                    if (passes > 0 && left <= TimeSpan.Zero) break;
                    retired = provider.Retire(Scope, settled, Cut(left < PassBudget ? left : PassBudget), CancellationToken.None);
                    if (passes == 0) firstStatus = retired.Status;
                    passes++;
                    if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                    if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                    if (Budget - wall.Elapsed > TimeSpan.Zero) Thread.Sleep(RetirePauseMilliseconds);
                }
                wall.Stop();
                _output.WriteLine("post-stop retirement first pass answered " + firstStatus.ToString()
                    + "; converged to " + retired.Status.ToString() + " after " + passes.ToString(CultureInfo.InvariantCulture)
                    + " passes in " + wall.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)
                    + " s of this course's own " + Budget.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture) + " s wall"
                    + "; " + ingress.Describe());
                if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                    throw new InvalidOperationException(DriverDiagnosis(provider, retired, firstStatus, passes) + "; " + ingress.Describe());
                Assert.Equal(ProviderStatus.Done, retired.Status);
                Assert.Equal(0, retired.CallbacksStillRunning);

                //◆ the reservation ended exactly once with nothing enqueued after it, and the count is
                //◆  frozen only now: a callback admitted before the join may legitimately drain inside it.
                Assert.Equal(1, ingress.Begins);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                //◆ read after the join, so it covers the whole staged window: a hold released by its own
                //◆  watchdog instead of by this case would have reported a degradation here, and the window
                //◆  this case claims to have staged would have been shorter than it says.
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                int handedOver = ingress.Events().Length;
                Assert.True(handedOver >= 1, "no frame was ever handed over, so no reservation was ever live: " + ingress.Describe());
                ProviderCloseOutcome again = provider.Retire(Scope, settled, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, again.Status);
                Assert.Equal(0, again.CallbacksStillRunning);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Equal(handedOver, ingress.Events().Length);
            }
            catch (Exception primary) { failures.Add(primary); }
            finally
            {
                //◆ the held call is always let go, the profile accounting is asked only on a course that
                //◆  completed, and the Job's own disposal owns the native cleanup whatever the assertion did.
                try { held.Release(); }
                catch (Exception failure) { failures.Add(failure); }
                if (failures.Count == 0)
                {
                    try { AccountedCleanupAfterCustody(provider, launcher); }
                    catch (Exception failure) { failures.Add(failure); }
                }
                try { launcher.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("the scope-owned driver stop course and its own cleanup failed", failures);
        }

        //◆ The owner's own retirement ending a live frame reservation after its browser root has exited: a
        //◆  real delivered frame on an active reservation, this case's own kill of that root observed as a
        //◆  recorded control loss, and only then Retire — with no EndSession and no Unsubscribe before it, so the
        //◆  whole cast end is retirement's to drive. The duty is resource progress: the reservation this provider
        //◆  took ends exactly once, nothing is enqueued after it, and the bounded course reaches Done with every
        //◆  owned join settled.
        //◆ What the kill establishes is exactly that and no more: the root exited, and this provider recorded
        //◆  the control loss, before any retirement step ran. The exited peer cannot itself acknowledge the
        //◆  context closure retirement then requests. Whether the SDK still publishes a context closure of its
        //◆  own while tearing that connection down is NOT established by this arrangement or by any source this
        //◆  suite owns, so nothing here claims that no closure witness can arrive.
        //◆ The first pass is asked on a zero cut deliberately, so the course reaches its own disconnection
        //◆  without having awaited the close it just requested. That pass's answer is RECORDED, never asserted: a
        //◆  cut lapsed on arrival can still truthfully answer Done when every fact it needs already settled, so
        //◆  the subject is the bounded course that follows and not a mandatory expiry.
        //◆ The handed-over count is frozen only AFTER that retirement is observed, because frames already
        //◆  admitted when it began may legitimately drain while it joins. What is required across the join is the
        //◆  single reservation end and no enqueue after it; the idempotent third ask then adds nothing at all.
        //◆ The driver's exit is contributed by the owner that can observe it, at the point this provider's
        //◆  contract names: the stop fan-out above schedules the SDK disposal, the scope's own retirement then
        //◆  waits that exit out and returns its pin, and every pass below relays that exact answer. Nothing here
        //◆  invents an exit, reads a disposal's return as one, or assumes that disposal joined this provider's
        //◆  own callbacks — the quiet join stays separately required, and is what a remaining Expired names.
        //◇ Relaying is not a convenience here, it is the only route a spent cut cannot refuse: one cut is
        //◇  shared by a pass's whole course, AwaitQuiet uses it up whenever quiet is not reached, and the pin
        //◇  release reads that cut before it polls the handle — so an unquiet pass answers Expired for the pin
        //◇  without ever looking at it. The relayed fact is read first and reads no cut at all.
        //◇ Proof limit: a zero cut alone would stage a race, not a condition — the held-callback case above
        //◇  already drives a retirement-only cast end to Done while that close does complete. The exited root is
        //◇  this case's own positive arrangement for the same course. A green here is therefore not a proof of
        //◇  the retirement branch: it is also what a published closure of the SDK's own would produce.
        [Fact]
        public void ChromeProvider_EndsItsFrameReservationOnceAndRetiresDone_WhenItsBrowserRootExitedBeforeRetirement()
        {
            RootExitedBeforeRetirement(null);
        }

        //◆ The same course with ONE premise added and nothing taken away: a real cast callback held at
        //◆  ingress with the acknowledgement it SUBMITTED still pending in this provider's own ledger — submitted
        //◆  to the SDK, never a claim that its bytes left a queue — and the kill performed while it is held.
        //◇ Discriminating, not deterministic: a reply already buffered may arrive once the hold is let go, and
        //◇  a transport failure can settle such a call on its own, so a red names the surviving entry's submitter.
        [Fact]
        public void ChromeProvider_EndsItsFrameReservationOnceAndRetiresDone_WhenItsBrowserRootExitedUnderAHeldCastCallback()
        {
            RootExitedBeforeRetirement(new Hold());
        }

        //◆ held is the only variation: null is the original course unchanged, and a hold adds the held
        //◆  callback, the kill under it and its release. Every other participant is created per invocation.
        private void RootExitedBeforeRetirement(Hold held)
        {
            Exception failure = null;
            bool scopeRetired = false;
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                    AssertFrameForSession(ingress.AwaitFrame());
                    Assert.Equal(1, ingress.Begins);
                    Assert.Equal(0, ingress.Ends);

                    //◆ the premise the driver leg needs before anything is required of it: this provider
                    //◆  adopted one exact driver identity and the arrangement still holds that pin, so a real exit
                    //◆  exists for an owner to observe later.
                    Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this course proves nothing about it: " + provider.ReadRetirementDiagnosis());
                    Assert.Equal(1, launcher.Registrations);
                    ProcessRef driver = launcher.Driver;
                    Assert.NotNull(driver);

                    //◆ the held variation's premise, established and not assumed: the callback is observed
                    //◆  inside ingress with this session's frame, and the ledger still holds the acknowledgement it
                    //◆  submitted. A submission that already faulted leaves nothing pending, which is an unmet
                    //◆  premise and not a disproof; the existing diagnostic is read as staging, not as an outcome.
                    int entered = -1;
                    if (held != null)
                    {
                        ingress.HoldNext(held);
                        held.AwaitEntered(() => ingress.Describe() + "; control lost=" + provider.ReadDisconnect().Disconnected);
                        AssertFrameForSession(ingress.HeldEvent(held));
                        entered = ingress.HeldEnqueueIndex(held);
                        Assert.True(entered >= 0, "the held frame has no enqueue order: " + ingress.Describe());
                        string staged = provider.ReadRetirementDiagnosis();
                        Assert.True(Field(staged, "pending").Contains("OnCastFrame:WaitingForActivation"),
                            "no acknowledgement this callback submitted is pending, so the staged premise is unmet rather than disproved: " + staged);
                    }

                    //◆ this case's own arrangement, established before any retirement step runs: that root
                    //◆  has exited and this provider has recorded the control loss itself. Read for what it is —
                    //◆  an exited peer — and never for a witness nothing here observed.
                    launcher.KillRoot();
                    Assert.True(launcher.RootExited);
                    //◆ let go by this case and never by its own watchdog, which throws inside the callback:
                    //◆  the held hand-over must complete after its own enqueue, which a thrown wait cannot do.
                    if (held != null)
                    {
                        held.Release();
                        Assert.True(Within(() => ingress.HeldCompletionIndex(held) > entered),
                            "the held hand-over never completed after its own enqueue: " + ingress.Describe());
                    }
                    Eventually(() => provider.ReadDisconnect().Disconnected,
                        "the control loss was never recorded, so this case's own arrangement is not established");

                    //◆ the stop fan-out on its own zero cut: it schedules the SDK disposal that is the only
                    //◆  thing able to end this driver, and its own answer is read as nothing more than that.
                    ProviderCloseOutcome unawaited = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                    _output.WriteLine("the zero-cut first retirement answered " + unawaited.Status.ToString()
                        + " with callbacks still running " + unawaited.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture)
                        + "; " + ingress.Describe());

                    //◆ then the scope's own retirement, in the order the real composition uses: it waits out
                    //◆  the exit that disposal causes and returns its pin only after observing that exact handle
                    //◆  signal, so Retired with nothing still owned is the same observation this provider's own
                    //◆  release would have made. A scope that cannot establish it answers Owed and names what it
                    //◆  still holds, which is an unfinished disconnection and never a refused evidence route.
                    RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                    scopeRetired = true;
                    _output.WriteLine("the owned scope's own retirement answered " + settled.Status.ToString()
                        + " with still owned [" + StillOwned(settled) + "]; releases " + launcher.Releases.ToString(CultureInfo.InvariantCulture)
                        + "; pin held " + launcher.DriverPinHeld.ToString() + "; driver " + provider.ReadRetirementDiagnosis());
                    Assert.True(settled.Status == RetireOwnedStatus.Retired && !settled.StillOwned.IsDefault && settled.StillOwned.Length == 0,
                        "the scope owner could not establish every member's exit, so no owned-scope fact exists to relay: it answered "
                        + settled.Status + " still owning [" + StillOwned(settled) + "]. The SDK disposal this provider scheduled is the only thing that ends that driver, so this names an unfinished disconnection: "
                        + provider.ReadRetirementDiagnosis() + "; " + ingress.Describe());

                    //◆ and this provider's own route is genuinely gone by now, so relaying is required
                    //◆  rather than preferred: the owner that observed the exit has returned the pin, and asking
                    //◆  for that exact identity again can only answer NoPin, which establishes nothing.
                    Assert.Equal(1, launcher.Releases);
                    Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                    //◆ the ordinary bounded course, each pass on its own fresh cut of the shipping pass
                    //◆  length, with the relayed answer supplied as the composition relays it. Convergence is the
                    //◆  subject; one pass sufficing is not claimed.
                    int passes = 0;
                    ProviderCloseOutcome retired = null;
                    while (passes < RetirePasses)
                    {
                        retired = provider.Retire(Scope, settled, Cut(PassBudget), CancellationToken.None);
                        passes++;
                        if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                        if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                        if (passes < RetirePasses) Thread.Sleep(RetirePauseMilliseconds);
                    }
                    _output.WriteLine("post-exit retirement converged to " + retired.Status.ToString()
                        + " after " + passes.ToString(CultureInfo.InvariantCulture) + " of " + RetirePasses.ToString(CultureInfo.InvariantCulture)
                        + " passes; " + ingress.Describe() + "; driver " + provider.ReadRetirementDiagnosis());
                    if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                        throw new InvalidOperationException(DriverDiagnosis(provider, retired, unawaited.Status, passes) + "; " + ingress.Describe());
                    Assert.Equal(ProviderStatus.Done, retired.Status);
                    Assert.Equal(0, retired.CallbacksStillRunning);

                    Assert.Equal(1, ingress.Begins);
                    Assert.Equal(1, ingress.Ends);
                    Assert.Equal(0, ingress.LateEnqueues);
                    int handedOver = ingress.Events().Length;
                    Assert.True(handedOver >= 1, "no frame was ever handed over, so no reservation was ever live: " + ingress.Describe());

                    //◆ and the exit that was accounted is the relayed one, by that scope, not a pin read
                    //◆  this provider no longer holds: the branch is named so a later change of route is visible.
                    string identity = provider.ReadRetirementDiagnosis();
                    Assert.Contains("release scope-retired:Execution/scope-chrome", identity);
                    Assert.Contains("exitObserved true", identity);

                    //◆ and the third ask changes nothing: Done again, the same one end, and not a single
                    //◆  further event, so the release above is terminal rather than merely first.
                    ProviderCloseOutcome again = provider.Retire(Scope, settled, Cut(Budget), CancellationToken.None);
                    Assert.Equal(ProviderStatus.Done, again.Status);
                    Assert.Equal(0, again.CallbacksStillRunning);
                    Assert.Equal(1, ingress.Ends);
                    Assert.Equal(0, ingress.LateEnqueues);
                    Assert.Equal(handedOver, ingress.Events().Length);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    //◆ this case's owned resources are retired and accounted whatever the assertion did; the
                    //◆  Job's own disposal still owns the native cleanup, and the profile accounting is asked only
                    //◆  on a course that actually completed, as the shared retirement helper also does. The scope's
                    //◆  retirement is asked here only if the course above never reached it, and nothing is required
                    //◆  of that fallback answer: it is cleanup, not this case's evidence.
                    try
                    {
                        //◆ a held callback is let go first and whatever the assertions did: nothing below can
                        //◆  make progress while the SDK's own delivery is still blocked inside it.
                        if (held != null) held.Release();
                        if (!scopeRetired) launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                        if (failure == null) AccountedCleanupAfterCustody(provider, launcher);
                    }
                    catch (Exception cleanup)
                    {
                        failure = failure == null ? cleanup : new AggregateException("the retirement assertion and this case's own cleanup both failed", failure, cleanup);
                    }
                }
            }
            //◆ the same owner independently afterwards: a fresh launcher, provider and session whose cast is
            //◆  ended the shipping way still captures a real frame and retires Done, so nothing above is a
            //◆  precondition for the ordinary course. Asked only when the subject held, so a red names one cause.
            if (failure == null)
            {
                using (var fresh = new JobLaunchedChrome())
                {
                    var freshIngress = new RecordingIngress();
                    var freshProvider = new ChromeProvider(fresh, new ScriptedHostObservation(TimeProvider.System), freshIngress, TimeProvider.System);
                    IProviderPage page = Opened(freshProvider, fresh);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                    AssertFrameForSession(freshIngress.AwaitFrame());
                    Assert.Equal(ProviderStatus.Done, page.Unsubscribe(Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal(1, freshIngress.Begins);
                    Assert.Equal(1, freshIngress.Ends);
                    RetiredWithAccountedCleanup(freshProvider, fresh);
                    Assert.Equal(1, freshIngress.Ends);
                    Assert.Equal(0, freshIngress.LateEnqueues);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ the exact identities a scope's own retirement still holds, for a receipt line or a failing
        //◆  message. A default list is named as unestablished rather than read as empty.
        private static string StillOwned(RetireOwnedResult retired)
        {
            if (retired == null) return "no answer";
            if (retired.StillOwned.IsDefault) return "unestablished";
            return string.Join(",", retired.StillOwned.Select(each => each == null
                ? "null" : each.Pid.ToString(CultureInfo.InvariantCulture)));
        }

        //◆ The provider half of the quiet-page promise, which only a real browser can show: a page that stops
        //◆  repainting hands a real sample over to ingress, and the cast is then observed silent across its
        //◆  own settle window instead of producing further samples. Whether a still page's last sample is kept
        //◆  is the queue's own rule, proved on a controlled clock; whether a sample arrives and the cast then
        //◆  falls silent is this fact.
        //◆ What this does NOT establish, so the name cannot be read for more than it is: that the handed-over
        //◆  sample is the page's FINAL paint. Nothing here decodes the bytes or compares them with an earlier
        //◆  sample, and this suite has no visual oracle, so a cast that stopped one paint early would pass
        //◆  identically. The sample is established as real, of this session and of this cast, nothing more.
        //◆ Bounds are this case's own observation windows, never a product promise: the settle poll ends
        //◆  when the handed-over count has not moved for SettleQuietMs inside the shared watchdog, and the
        //◆  quiet window that follows is a fixed observation of a page already established as still. A page
        //◆  that never settles exhausts the watchdog and fails here rather than being waited out.
        //◇ The quiet-window count is recorded, not thresholded: a compositor that keeps painting a still
        //◇  page is exactly the fact a later delayed-acknowledgement experiment would need, and this case
        //◇  must report it rather than fail on a number nobody has accepted.
        [Fact]
        public void ChromeProvider_HandsOverASample_AndTheCastIsThenSilentAcrossItsOwnSettleWindow()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done,
                    page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    SettlingPage(), null, Cut(Budget), CancellationToken.None).Status);

                //◆ the moving phase really produced samples through this provider's own callback.
                AssertFrameForSession(ingress.AwaitFrame());

                int settled = 0;
                Assert.True(Within(() =>
                {
                    int seen = FramesHandedOver(ingress);
                    if (seen == settled && seen > 0) return true;
                    settled = seen;
                    Thread.Sleep(SettleQuietMs);
                    return false;
                }), "the page never stopped handing over samples within the watchdog: "
                    + ingress.Describe());

                FrameEvent last = LastFrameHandedOver(ingress);
                //◆ the last sample handed over is a real sample of this session, with its own encoded bytes
                //◆  and its own receipt in the host's own clock domain: nothing invented and nothing re-timed.
                AssertFrameForSession(last);
                Assert.Equal(ScriptedHostObservation.Domain, last.Source.ClockDomain);
                Assert.False(last.Source.SourceKnown);

                Thread.Sleep(QuietObservationMs);
                int afterQuiet = FramesHandedOver(ingress);
                _output.WriteLine("settling page handed over " + settled.ToString(CultureInfo.InvariantCulture)
                    + " samples before it settled and "
                    + (afterQuiet - settled).ToString(CultureInfo.InvariantCulture) + " more in the following "
                    + QuietObservationMs.ToString(CultureInfo.InvariantCulture)
                    + " ms of a page already still; the cadence this provider was asked for is "
                    + Bounds.Cadence.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                Assert.Equal(0, ingress.LateEnqueues);

                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        //◆ this case's own observation windows: how long the handed-over count must stand still before the
        //◆  page counts as settled, and how long a settled page is then watched. Neither is a product bound.
        private const int SettleQuietMs = 1500;
        private const int QuietObservationMs = 3000;

        private static int FramesHandedOver(RecordingIngress ingress)
        {
            int frames = 0;
            foreach (FrameEvent each in ingress.Events())
                if (each.Kind == FrameEventKind.Frame) frames++;
            return frames;
        }

        private static FrameEvent LastFrameHandedOver(RecordingIngress ingress)
        {
            FrameEvent last = null;
            foreach (FrameEvent each in ingress.Events())
                if (each.Kind == FrameEventKind.Frame) last = each;
            Assert.NotNull(last);
            return last;
        }

        //◆ The provider's own final-paint scope: AFTER source flow is established (AwaitFrame, below) and the
        //◆  page reaches a witnessed visual end state, the cast's LAST sample must be a picture of that state.
        //◆  Not proved here: static-page initial delivery/held-frame production (the capture layer's own duty),
        //◆  and that a silent cast means Chrome sent nothing (OnCastFrame's unreadable-message branch stays
        //◆  unexcluded) - AwaitFrame failing is a prerequisite miss, never a missed-final-paint claim.
        //◆ The oracle for the final state is the picture, not the bytes: byte inequality would show only that
        //◆  something changed, while here each delivered sample is decoded and classified against the two
        //◆  colours the document itself declares. A cast that stopped one paint early therefore fails - its last
        //◆  picture would still classify as the start state while the page had already painted and witnessed
        //◆  the final one.
        //◆ Classification is relative and carries no invented bar: the mean colour of the picture's middle half
        //◆  is nearer to one of the document's own two colours than to the other. A lossy JPEG moves that mean
        //◆  a little; it cannot move red to blue. Geometry is asserted only as the document's own frame bound
        //◆  allows and as identical across the two samples: the exact scale is the browser's choice, not a
        //◆  product promise.
        //◇ The decoder is the browser's own, reached through the ordinary Navigate and read affordances, with no
        //◇  new dependency, capability, managed imaging route or product seam. Its one limit is stated rather
        //◇  than hidden: an encoder and a decoder of a single engine that agreed on the same wrong colour would
        //◇  satisfy this, which is a different defect from the one this case exists for.
        //◇ Every custody and quiet claim is made BEFORE the two reader navigations, because those re-point this
        //◇  page while the cast is still live: nothing asserted after them depends on the cast staying silent.
        [Fact]
        public void ChromeProvider_HandsOverAPictureOfThePagesOwnFinalState_WhenItStopsAtAWitnessedEndState()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done,
                    page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    TwoStatePage(), null, Cut(Budget), CancellationToken.None).Status);

                //◆ established flow, positively witnessed before either state is measured; fails here, on
                //◆  AwaitFrame's own watchdog message, if the cast never hands over one.
                AssertFrameForSession(ingress.AwaitFrame());

                //◆ a real stop action, not a timing guess: clears the margin marker now that flow is
                //◆  established, so the settle-based reads below see an unchanging page as they did before
                //◆  the margin existed.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget,
                    "#stopMargin", null, Cut(Budget), CancellationToken.None).Status);

                //◆ the page's own witness that the start colour was really painted, and then the cast's last
                //◆  word on that unchanging page. Both samples are taken at a settled cast rather than by
                //◆  waiting for a further one: this document paints only when it changes, so demanding a new
                //◆  sample after a witness would wait on a frame the browser has no reason to produce.
                Assert.True(Within(() =>
                    Actual(Read(page, BrowserReadKind.TextContent, "#state")) == "start"), ingress.Describe());
                int atStart = SettledCount(ingress);
                FrameEvent startSample = LastFrameHandedOver(ingress);

                //◆ a real click on the fill, handled by the page, which then witnesses its own final paint.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget,
                    "#fill", null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() =>
                    Actual(Read(page, BrowserReadKind.TextContent, "#state")) == "final"), ingress.Describe());
                //◆ the cast settles again, so the sample below is its last word on the witnessed end state. A
                //◆  cast that produced nothing at all after that paint leaves the start picture as its last
                //◆  word, and the classification below then fails on the picture rather than on a timeout -
                //◆  which is exactly the defect this case exists to show, not a flake to retry.
                int atFinal = SettledCount(ingress);
                FrameEvent finalSample = LastFrameHandedOver(ingress);

                AssertFrameForSession(startSample);
                AssertFrameForSession(finalSample);
                //◆ both samples carry their own observed receipt in the host's own clock domain and no claimed
                //◆  source tick: a raw receipt, never a generation time this provider cannot know.
                Assert.Equal(ScriptedHostObservation.Domain, startSample.Source.ClockDomain);
                Assert.Equal(ScriptedHostObservation.Domain, finalSample.Source.ClockDomain);
                Assert.False(startSample.Source.SourceKnown);
                Assert.False(finalSample.Source.SourceKnown);
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                Assert.Equal(0, ingress.LateEnqueues);
                _output.WriteLine("samples handed over: " + atStart.ToString(CultureInfo.InvariantCulture)
                    + " by the settled start state and "
                    + (atFinal - atStart).ToString(CultureInfo.InvariantCulture)
                    + " more after the page witnessed its final paint");

                DeliveredPicture start = ReadPicture(page, startSample.Encoded);
                DeliveredPicture final = ReadPicture(page, finalSample.Encoded);
                Assert.InRange(final.Width, 1, Bounds.MaxWidth);
                Assert.InRange(final.Height, 1, Bounds.MaxHeight);
                Assert.Equal(start.Width, final.Width);
                Assert.Equal(start.Height, final.Height);
                //◆ the decisive pair: the earlier sample is a picture of the start state and the cast's last
                //◆  word is a picture of the final state. The second assertion is the one a missed final paint
                //◆  fails; the first establishes that this classification really does discriminate here.
                Assert.True(Nearer(start.Mean, StartFill, FinalFill),
                    "the sample handed over at the start state is not a picture of it: " + PictureText(start));
                Assert.True(Nearer(final.Mean, FinalFill, StartFill),
                    "the cast's last sample is not a picture of the page's witnessed final state: "
                    + PictureText(final));

                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        //◆ waits until the handed-over count has stood still for one settle window and answers it: the cast's
        //◆  last word on a page that is no longer changing. A page that never stops exhausts the watchdog and
        //◆  fails rather than being waited out. The neighbouring quiet case keeps its own inline observation,
        //◆  which is accepted as it stands and is deliberately not disturbed here.
        private static int SettledCount(RecordingIngress ingress)
        {
            int settled = 0;
            Assert.True(Within(() =>
            {
                int seen = FramesHandedOver(ingress);
                if (seen == settled && seen > 0) return true;
                settled = seen;
                Thread.Sleep(SettleQuietMs);
                return false;
            }), "the page never stopped handing over samples within the watchdog: " + ingress.Describe());
            return settled;
        }

        //◆ the two full-viewport colours this case's own document declares, written once and used both to build
        //◆  that page and to classify what came back, so the oracle cannot drift from the document.
        private static readonly int[] StartFill = { 255, 0, 0 };
        private static readonly int[] FinalFill = { 0, 0, 255 };

        private static string Rgb(int[] colour)
        {
            return "rgb(" + colour[0].ToString(CultureInfo.InvariantCulture) + ","
                + colour[1].ToString(CultureInfo.InvariantCulture) + ","
                + colour[2].ToString(CultureInfo.InvariantCulture) + ")";
        }

        //◆ what the browser's own decoder made of one delivered sample.
        private sealed class DeliveredPicture
        {
            internal DeliveredPicture(int width, int height, int[] mean)
            {
                Width = width;
                Height = height;
                Mean = mean;
            }
            internal int Width { get; }
            internal int Height { get; }
            internal int[] Mean { get; }
        }

        //◆ re-points this page at the reader above and answers what the browser decoded, waiting for the
        //◆  page's own publication instead of a pause. The reader's own failure texts reach the parse below and
        //◆  fail the case with their message, so a decode that never happened cannot read as a colour.
        private DeliveredPicture ReadPicture(IProviderPage page, string encoded)
        {
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                PictureReaderPage(encoded), null, Cut(Budget), CancellationToken.None).Status);
            string published = null;
            Assert.True(Within(() =>
            {
                published = Actual(Read(page, BrowserReadKind.TextContent, "#probe"));
                return published.Length > 0;
            }), "the picture reader published nothing for a sample of "
                + encoded.Length.ToString(CultureInfo.InvariantCulture) + " base64 characters");
            string[] parts = published.Split(',');
            Assert.True(parts.Length == 5, "the picture reader answered " + published);
            var read = new int[5];
            for (int at = 0; at < 5; at++)
                Assert.True(int.TryParse(parts[at], NumberStyles.None, CultureInfo.InvariantCulture,
                    out read[at]), "the picture reader answered " + published);
            _output.WriteLine("delivered picture " + published + " from "
                + encoded.Length.ToString(CultureInfo.InvariantCulture) + " base64 characters");
            return new DeliveredPicture(read[0], read[1], new[] { read[2], read[3], read[4] });
        }

        //◆ nearer to one declared colour than to the other, by squared channel distance: enough to decide
        //◆  which state a picture shows, with no tolerance for anyone to choose.
        private static bool Nearer(int[] mean, int[] colour, int[] other)
        {
            return Distance(mean, colour) < Distance(mean, other);
        }

        private static int Distance(int[] left, int[] right)
        {
            int total = 0;
            for (int at = 0; at < 3; at++) total += (left[at] - right[at]) * (left[at] - right[at]);
            return total;
        }

        private static string PictureText(DeliveredPicture picture)
        {
            return picture.Width.ToString(CultureInfo.InvariantCulture) + "x"
                + picture.Height.ToString(CultureInfo.InvariantCulture) + " mean " + Rgb(picture.Mean)
                + ", start " + Rgb(StartFill) + ", final " + Rgb(FinalFill);
        }

        //◆ An ask this provider did not confirm leaves the session's capture unestablished, and the attempted
        //◆  ingress report is its only trace: one Provider/Ordinary degradation of unknown count with no
        //◆  established extent or receipt, named by its own stage. A failed start proves no lost frame and no
        //◆  missing interval, so nothing here counts one; the answer is still returned to the caller, which
        //◆  carries no capture payload of its own. This case exercises one unconfirmed site - a reserved
        //◆  subscribe whose cast never started - and the deliberate silence of a retired provider; the other
        //◆  unconfirmed sites and the admission the ingress itself decides stay unexercised here.
        //◇ The subscribe's own next native await lapses on one HookedSystemClock hook, so the reservation is
        //◇  really taken and the cast really never starts, without racing the SDK's own timing.
        [Fact]
        public void ChromeProvider_ReportsOneUnknownCountDegradation_WhenItsReservedSubscribeIsNotConfirmed()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None).Status);

                bool jumped = false;
                clock.AtNextTimer(() =>
                {
                    jumped = true;
                    clock.Jump(TimeSpan.FromHours(1));
                });
                ScreencastOutcome cast = page.Subscribe(Bounds, Session, clock.Cut(NeverActionableBudget), CancellationToken.None);
                Assert.True(jumped, "the clock-jump hook never ran, so this subscribe did not lapse at its own cut");
                Assert.NotEqual(ProviderStatus.Done, cast.Status);
                Assert.Equal(1, ingress.Begins);

                //◆ exactly one report, of this session, establishing nothing it did not observe: no sample, no
                //◆  notification time, no counted loss and no source extent.
                FrameEvent report = Assert.Single(ingress.Events());
                Assert.Equal(FrameEventKind.Degradation, report.Kind);
                Assert.Equal("subscribe-unconfirmed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Equal("exec-1", report.ExecutionId);
                Assert.Null(report.Encoded);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(FrameLossGroup.Ordinary, report.Loss.Group);
                //◆ the distinction is carried by the TYPED reason, beside the provider bit, because the queue
                //◆  keeps reasons and omits provider stage text: a reader of the summary must still be able to
                //◆  tell an unconfirmed start from a counted provider loss. Asserted as the reason a consumer
                //◆  actually reads, which is also what the public gap text is built from.
                Assert.Equal("Provider, StartUnconfirmed", report.Loss.Reasons.ToString());
                Assert.Equal(0, report.Loss.KnownCount);
                Assert.False(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(1, report.Loss.UnknownCountReports);
                Assert.Equal(0, report.Loss.KnownSourceCount);
                Assert.False(report.Loss.SourceComplete);
                Assert.Null(report.Loss.FirstSource);
                Assert.Null(report.Loss.LastSource);
                Assert.Null(report.Loss.FirstReceipt);
                Assert.Null(report.Loss.LastReceipt);

                //◆ the session stays useful after that unconfirmed start: this page still navigates and reads,
                //◆  on fresh cuts from the same clock.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                //◆ and the owned retirement still ends the reservation it took, once, with no second report.
                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Single(ingress.Events());

                //◆ the deliberate silence, on the same observed retirement: a later ask of this retired
                //◆  provider is still refused and attempts nothing at all. Its stream is sealed, so a report
                //◆  then would be the late enqueue the reservation protocol forbids, and the retirement answer
                //◆  above is the terminal evidence instead. No new reservation, no event, no late enqueue.
                ScreencastOutcome afterRetirement = page.Subscribe(Bounds, Session, clock.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Failed, afterRetirement.Status);
                Assert.Equal(1, ingress.Begins);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Single(ingress.Events());
            }
        }

        //◇ The clock is made to throw only while the case waits on the animated page's frames, when nothing else
        //◇ reads it, and no report exists before that.
        [Fact]
        public void ChromeProvider_ReportsAFrameItCouldNotProcess_AsAProviderLoss_WhenTheClockThrowsInTheCallback()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var observation = new ScriptedHostObservation(TimeProvider.System);
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, observation, ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                ingress.AwaitFrame();
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                observation.ThrowOnRead = true;
                FrameEvent report;
                try
                {
                    report = ingress.AwaitDegradation();
                }
                finally
                {
                    observation.ThrowOnRead = false;
                }
                Assert.Equal(FrameEventKind.Degradation, report.Kind);
                Assert.Equal("frame-unprocessed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(1, report.Loss.KnownCount);
                Assert.True(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(0, report.Loss.UnknownCountReports);
                Assert.Equal(0, ingress.LateEnqueues);
                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        [Fact]
        public void ChromeProvider_ReportsAFrameWhoseEnqueueFailed_AsAProviderLossWithNoCount()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress { ThrowOnFrames = true };
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                FrameEvent report = ingress.AwaitDegradation();
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Frame);
                ingress.ThrowOnFrames = false;
                Assert.Equal("enqueue-failed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(0, report.Loss.KnownCount);
                Assert.False(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(1, report.Loss.UnknownCountReports);
                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        [Fact]
        public void ChromeProvider_KeepsTheControlLossAndAnswersConnectionLost_WhenTheRootIsKilled()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                launcher.KillRoot();
                Assert.True(launcher.RootExited);
                Eventually(() => provider.ReadDisconnect().Disconnected, "the control loss was never recorded");
                Assert.NotNull(provider.ReadDisconnect().Received);
                ProviderOperationOutcome after = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.ConnectionLost, after.Status);
                Assert.False(after.DeliveryObserved);
                RetiredWithAccountedCleanup(provider, launcher);
            }
        }

        [Fact]
        public void ChromeProvider_KeepsThePageClosureWithoutControlLoss_WhenThePageCrashes()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Eventually(() => page.ReadPageClosed().Closed, "the page crash was never recorded");
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.False(launcher.RootExited);
                Assert.Equal(ProviderOperationStatus.PageClosed, page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None).Status);
                page.Close(Cut(Budget), CancellationToken.None);
                RetiredWithAccountedCleanup(provider, launcher);
            }
        }

        //◆ Close still answers Done with zero running callbacks when the page already crashed and closed
        //◆  before this call: the crash stays the recorded closure, never rewritten as Mega's own close, the
        //◆  control connection is never lost, and a later Execute still answers PageClosed.
        //◇ This proves Close drains to Done after a pre-existing crash closure. It does not, and cannot
        //◇  from these assertions alone, discriminate whether that Done came from the browser context's own
        //◇  observed closure or from the page's already-closed state: an implementation that answered Done purely
        //◇  from the page's closed flag would satisfy every assertion here too, because no observation exposed by
        //◇  this provider (ReadPageClosed, ReadDisconnect, ReadBinding, ReadBoundary,
        //◇  ReadBrowserLaunchContainment, ReadProfiles, ReadConsole, ReadRetirementDiagnosis) reports the context's own
        //◇  closure, and adding one would be a new production observability seam. The nearest indirect catch is the
        //◇  shared cleanup's drain to ActiveProcesses() == 0, which would only red if a leaked-open context kept
        //◇  the browser process alive; that is plausible but is neither claimed nor asserted here as the mechanism.
        [Fact]
        public void ChromeProvider_CloseStillDrainsToDone_WhenThePageAlreadyCrashedBeforeClose()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Eventually(() => page.ReadPageClosed().Closed, "the page crash was never recorded");
                Assert.False(provider.ReadDisconnect().Disconnected);

                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.Equal(0, closed.CallbacksStillRunning);

                //◆ the crash stays the recorded closure: it is never rewritten as Mega's own close.
                Assert.True(page.ReadPageClosed().Closed);
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(ProviderOperationStatus.PageClosed, page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None).Status);
                RetiredWithAccountedCleanup(provider, launcher);
            }
        }

        //◆ A pin that is gone is not an exit. When the owner of the driver's pin has already retired the
        //◆  scope, this provider's own release answers NoPin, which by its port's own words "says nothing about
        //◆  physical exit" — so Retire must refuse Done on that evidence even though the adoption succeeded.
        //◆ The premise is established, not asserted: the pin is dropped without terminating anything and
        //◆  the arrangement reports, under the same lock, that the handle was not signalled at that instant, so
        //◆  the driver was provably still running when its pin went away. The provider is then required to answer
        //◆  Unknown, and its own disclosure must name the NoPin release as the reason.
        //◇ This is the control the private adapter never had, and its absence is why the first real stock-B1
        //◇  course went red on a freeze whose Unit cases were green: the adapter held its own pin independently of
        //◇  any scope retirement, so no case ever presented the provider with a pin another owner had taken away.
        //◇ It also guards the fix: any future change that lets NoPin alone, an empty member list, a returned
        //◇  Dispose or a disconnect stand in for an observed exit turns this case green and must not.
        //◇ The driver's own end after the provider disposes it is deliberately not asserted here: both
        //◇  Exited and NotPresent are possible by then and neither is this control's subject.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenAnotherOwnerTookItsDriverPinWhileTheDriverStillRan()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadRetirementDiagnosis());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                Assert.Equal(1, launcher.Registrations);

                //◆ another owner retires the scope: the entry goes, nothing is terminated, and the handle
                //◆  was not signalled at that instant, so the driver was still running.
                bool wasSignalled;
                Assert.True(launcher.DropDriverPinWithoutTerminating(out wasSignalled));
                Assert.False(wasSignalled, "the driver had already exited, so this control cannot establish NoPin over a live driver");
                Assert.False(launcher.DriverPinHeld);
                Assert.Equal(0, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ the provider refuses Done on a pin it no longer holds, and says why.
                ProviderCloseOutcome refused = provider.Retire(null, null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Unknown, refused.Status);
                Assert.Contains("release NoPin", provider.ReadRetirementDiagnosis());
                Assert.Contains("exitObserved false", provider.ReadRetirementDiagnosis());
                //◆ and this provider has no pin of its own to fall back on: the adoption succeeded, so its
                //◆  own start's pin was released then. NoPin is the whole of the evidence and it establishes
                //◆  nothing, which is why Done is refused here.
                Assert.Contains("custody released", provider.ReadRetirementDiagnosis());

                //◆ owned cleanup still drains the launched tree, whatever the provider answered.
                Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status);
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◆ A relayed owned-scope retirement that is not this driver's own settled scope establishes nothing,
        //◆  and each refusal is required separately. The premise is set up the way production actually reaches this
        //◆  point and not by assertion: the provider is asked to stop on a zero cut, which schedules its SDK
        //◆  disposal without joining it, then the scope's own owner really retires the scope, observes the driver's
        //◆  exit through its retained handle and returns that pin. From then on the provider's own release can only
        //◆  answer NoPin, so a relayed fact is its only remaining route and every leg below is a live question.
        //◆ The last leg is what stops the refusals from passing vacuously: the same provider, at the same
        //◆  moment, with nothing changed but the fact itself, must reach Done on the real answer. A provider wedged
        //◆  at Unknown would satisfy every refusal and fail here.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenTheRelayedScopeFactIsAnotherScopeOrUnsettledOrUnestablished()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadRetirementDiagnosis());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                Assert.Equal(1, launcher.Registrations);

                //◆ the stop fan-out on a zero cut, exactly as the composition issues it before any scope
                //◆  retirement: it relays no fact, cannot join its own disposal inside that cut, and releases
                //◆  nothing, so the driver's exit is still unestablished here.
                Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None).Status);
                Assert.Equal(0, launcher.Releases);
                Assert.True(launcher.DriverPinHeld);

                //◆ the scope's own owner now retires it for real and returns the driver pin only after
                //◆  observing that exact handle signal. This is the fact, produced rather than fabricated.
                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                Assert.False(settled.StillOwned.IsDefault);
                Assert.Empty(settled.StillOwned);
                Assert.Equal(1, launcher.Releases);
                Assert.False(launcher.DriverPinHeld);

                //◆ and the provider's own pin route is now genuinely dead, not merely assumed to be.
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ none of these is that fact. A neighbouring scope id and the same id under another kind
                //◆  are both a different scope. Owed never settles a scope, least of all with an empty list. A
                //◆  default StillOwned is an unestablished list rather than an empty one, and Retired is that
                //◆  enumeration's zero value, so an unset result would otherwise read as the strongest fact there
                //◆  is. A non-empty list names something still owned. A missing scope or a missing result is no
                //◆  relay at all.
                var refused = new[]
                {
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(new OwnedScope(Scope.ScopeId + "-other", Scope.Kind), settled),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(new OwnedScope(Scope.ScopeId, OwnedScopeKind.SharedWorker), settled),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray<ProcessRef>.Empty)),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Retired, default(ImmutableArray<ProcessRef>))),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray.Create(driver))),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, null),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(null, settled)
                };
                foreach (KeyValuePair<OwnedScope, RetireOwnedResult> offered in refused)
                {
                    ProviderCloseOutcome answer = provider.Retire(offered.Key, offered.Value, Cut(Budget), CancellationToken.None);
                    string disclosed = provider.ReadRetirementDiagnosis();
                    Assert.Equal(ProviderStatus.Unknown, answer.Status);
                    Assert.Contains("release NoPin", disclosed);
                    Assert.Contains("exitObserved false", disclosed);
                }

                //◆ the real answer for the real scope, and only now, establishes it.
                ProviderCloseOutcome accepted = provider.Retire(Scope, settled, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, accepted.Status);
                Assert.Equal(0, accepted.CallbacksStillRunning);
                Assert.Contains("release scope-retired:Execution/scope-chrome", provider.ReadRetirementDiagnosis());
                Assert.Contains("exitObserved true", provider.ReadRetirementDiagnosis());

                //◆ and the fact released no pin of its own: the one release was the scope owner's.
                Assert.Equal(1, launcher.Releases);
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◆ The whole healthy course in the order the composition actually runs it: stop fan-out, the scope's
        //◆  own retirement, then the provider's retirement carrying that answer. The driver's exit is established
        //◆  by the scope owner that still held its handle, every one of this provider's own SDK joins still
        //◆  completes, and only then is it Done with its owned profile leaves settled and its Job empty.
        //◆ This is the route the real composition takes, so it is the one that has to work. The provider
        //◆  never released a pin here and never could have: by the time it was asked, its scope's owner had already
        //◆  returned that pin after observing the exit.
        [Fact]
        public void ChromeProvider_ProgressesToDone_WhenItsOwnScopeRetirementEstablishedTheDriverExit_AndEverySdkJoinCompleted()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this course proves nothing about it: " + provider.ReadRetirementDiagnosis());
                Assert.Equal(1, launcher.Registrations);
                Assert.NotEmpty(provider.ReadProfiles());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);

                provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                Assert.False(settled.StillOwned.IsDefault);
                Assert.Empty(settled.StillOwned);
                //◆ the scope owner observed the exit and returned the pin; the provider never did, and
                //◆  asking for that exact adopted identity now proves its own route is gone.
                Assert.Equal(1, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ the same bounded course the direct native route uses, on fresh cuts of the shipping pass
                //◆  length under the same two bounds — the existing maximum pass count and one aggregate wall —
                //◆  with the relayed answer supplied each pass. Convergence is the subject; one pass sufficing is
                //◆  not claimed. This provider's clock is the system one, so these cuts are stamped on it.
                int passes = 0;
                ProviderCloseOutcome retired = null;
                ProviderStatus firstStatus = ProviderStatus.Unknown;
                Stopwatch wall = Stopwatch.StartNew();
                while (passes < RetirePasses)
                {
                    TimeSpan left = Budget - wall.Elapsed;
                    if (passes > 0 && left <= TimeSpan.Zero) break;
                    retired = provider.Retire(Scope, settled, Cut(left < PassBudget ? left : PassBudget), CancellationToken.None);
                    if (passes == 0) firstStatus = retired.Status;
                    passes++;
                    if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                    if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                    if (Budget - wall.Elapsed > TimeSpan.Zero) Thread.Sleep(RetirePauseMilliseconds);
                }
                wall.Stop();
                _output.WriteLine("relayed-fact retirement first pass answered " + firstStatus.ToString()
                    + "; converged to " + retired.Status.ToString()
                    + " after " + passes.ToString(CultureInfo.InvariantCulture) + " passes in "
                    + wall.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s of this course's own "
                    + Budget.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture) + " s wall"
                    + "; driver " + provider.ReadRetirementDiagnosis());
                if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                    throw new InvalidOperationException(DriverDiagnosis(provider, retired, firstStatus, passes));
                Assert.Equal(ProviderStatus.Done, retired.Status);
                Assert.Equal(0, retired.CallbacksStillRunning);
                Assert.Contains("release scope-retired:Execution/scope-chrome", provider.ReadRetirementDiagnosis());
                Assert.Contains("exitObserved true", provider.ReadRetirementDiagnosis());
                Assert.Equal(1, launcher.Releases);

                //◆ the provider's own filesystem work still had to happen, and did.
                Assert.NotEmpty(provider.ReadProfiles());
                AccountedCleanupAfterCustody(provider, launcher);
            }
        }

        //◆ The strongest possible relayed fact cannot stand in for this provider's own SDK join. It is
        //◆  offered on the very first retirement, on a zero cut, so the disposal that retirement has just scheduled
        //◆  is still acting when the answer is composed: Done is refused even though the driver's exit is now
        //◆  established and latched. The same provider then converges to Done once that work actually joins.
        //◆ The fact is built here rather than produced by a real scope retirement, deliberately: this
        //◆  control's subject is the SDK join, and handing the provider the most favourable driver evidence that
        //◆  exists makes the refusal stronger rather than weaker.
        //◇ This is the assertion that fails if a future change ever lets a relayed owned-scope answer short
        //◇  circuit the quiet join, the callback count or the profile work.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenAValidScopeFactArrivesWhileItsOwnSdkWorkStillActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadRetirementDiagnosis());
                var settled = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);

                //◆ first retirement, zero cut: the browser is still alive, so the disposal this call
                //◆  schedules cannot have joined inside a cut that is already spent.
                ProviderCloseOutcome unjoined = provider.Retire(Scope, settled, Cut(TimeSpan.Zero), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, unjoined.Status);
                //◆ the driver's exit was nonetheless established and latched by that fact, so what refused
                //◆  Done was this provider's own unfinished work and nothing else.
                Assert.Contains("exitObserved true", provider.ReadRetirementDiagnosis());

                //◆ and once that work really joins, the same provider answers Done.
                RetiredWithAccountedCleanup(provider, launcher);
                //◆ the registered course keeps nothing of its own: B1 holds that identity's handle, so this
                //◆  provider released its start's channel and its provisional pin when the adoption succeeded.
                Assert.Contains("custody released", provider.ReadRetirementDiagnosis());
            }
        }

        //◆ A driver this provider started, authenticated and no owner adopted is still its own to answer
        //◆  for, and the only answer it can give is that exact process's own observed exit. The premise is
        //◆  produced rather than asserted: the scope's owner refuses the adoption the way a retired scope really
        //◆  does, so the handshake completes and is then refused, which is the state a start whose cut ended at
        //◆  that gate leaves behind.
        //◇ Before this, that state answered Unknown on every later pass forever: both routes that latch an
        //◇  observed exit need the adopted reference this course never obtains, so no waiting or retrying could
        //◇  settle it, and a release budget could only run out. That is the shape the 187 receipt had.
        //◆ The case holds its own handle on that exact identity from before the retirement, so its own
        //◆  readings are of this process and a later identifier reuse could not be read as its exit. It never
        //◆  terminates it: the SDK's own disposal ends that process and the provider only observes it.
        [Fact]
        public void ChromeProvider_ObservesItsOwnUnadoptedDriverExit_WhenTheHandshakeAuthenticatedItAndTheAdoptionWasRefused()
        {
            using (var launcher = new JobLaunchedChrome { RefusesDriverRegistration = true })
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);

                //◆ the phase, read from the provider's own disclosure: the challenge was answered and the
                //◆  single announcer confirmed, so only the adoption failed. Without that the retained pin would
                //◆  name an announcer rather than this driver, and its exit could speak for nothing.
                string authenticated = provider.ReadRetirementDiagnosis();
                Assert.Contains("register:Refused", authenticated);
                Assert.Contains("adopted none", authenticated);
                Assert.Contains("custody authenticated", authenticated);
                Assert.Equal(0, launcher.Registrations);
                Assert.False(launcher.DriverPinHeld);
                Assert.Null(launcher.Driver);
                Assert.True(launcher.RegistrationAsked > 0, "no adoption was ever asked for: " + authenticated);

                using (Process node = Process.GetProcessById(launcher.RegistrationAsked))
                {
                    //◆ the case's own handle on that identity, taken while it is still alive, and the
                    //◆  premise of everything below: this driver was running when its adoption was refused.
                    Assert.NotEqual(IntPtr.Zero, node.Handle);
                    Assert.False(node.HasExited);

                    //◆ the stop fan-out's own zero cut, exactly as the composition issues it: it schedules
                    //◆  the disposal and joins nothing, and a spent cut buys no observation at all. Done is refused,
                    //◆  the provider's disclosure says it never even polled, and the phase is kept rather than
                    //◆  degraded by the lapse.
                    ProviderCloseOutcome unestablished = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                    Assert.NotEqual(ProviderStatus.Done, unestablished.Status);
                    string refused = provider.ReadRetirementDiagnosis();
                    Assert.Contains("release pin-not-polled:Expired", refused);
                    Assert.Contains("exitObserved false", refused);
                    Assert.Contains("custody authenticated", refused);

                    //◆ and once the SDK's own disposal has really ended that process, the same provider
                    //◆  reaches Done on its own observation of it, and only then.
                    RetiredWithAccountedCleanup(provider, launcher);
                    string observed = provider.ReadRetirementDiagnosis();
                    Assert.Contains("release pin-exit-observed", observed);
                    Assert.Contains("exitObserved true", observed);
                    Assert.Contains("custody released", observed);

                    //◆ the case's own independent reading of the same identity, through the handle it has
                    //◆  held since before the retirement: that process really exited.
                    Assert.True(node.HasExited);

                    //◆ and no pin of the scope's was released, because none was ever held. The evidence was
                    //◆  this provider's own retained pin and nothing else.
                    Assert.Equal(0, launcher.Releases);
                    Assert.Equal(0, launcher.Registrations);
                }
            }
        }

        //◇ The root is killed inside Retire's wait for the page close it requested, before the provider cuts the
        //◇ connection.
        [Fact]
        public void ChromeProvider_KeepsTheControlLoss_WhenTheRootIsKilledWhileRetireActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                bool killedInside = false;
                clock.AtNextTimer(() =>
                {
                    launcher.KillRoot();
                    killedInside = true;
                    Within(() => provider.ReadDisconnect().Disconnected);
                });
                ProviderCloseOutcome retired = provider.Retire(null, null, Cut(Budget), CancellationToken.None);
                Assert.True(killedInside);
                Assert.True(launcher.RootExited);
                Assert.True(provider.ReadDisconnect().Disconnected);
                Assert.NotNull(provider.ReadDisconnect().Received);
                Assert.Equal(ProviderStatus.Done, retired.Status);
                RetiredWithAccountedCleanup(provider, launcher, clock);
            }
        }

        //◇ Message handling is held behind a screencast callback while the crash is caused; the hold is released
        //◇ inside Close's own wait, so the crash is handled while that Close acts.
        [Fact]
        public void ChromeProvider_KeepsACrashAsTheClosure_WhenItArrivesWhileItsOwnCloseActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var held = new Hold();
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                ingress.HoldNext(held);
                held.AwaitEntered();
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Assert.False(page.ReadPageClosed().Closed);
                clock.AtNextTimer(held.Release);
                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.True(held.Entered);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.True(page.ReadPageClosed().Closed);
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                RetiredWithAccountedCleanup(provider, launcher, clock);
            }
        }

        //◇ The cut is lapsed (by the clock's offset) inside that wait, and the earlier navigation completes before
        //◇ any timer fires; the click it would have sent never reaches the page.
        [Fact]
        public void ChromeProvider_DispatchesNothing_WhenItsCutLapsedWhileAnEarlierCallWasAwaited()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                using (var withdraw = new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
                {
                    ProviderOperationOutcome loading = page.Execute(CommandIntent.Navigate, BusyPage(), null, clock.Cut(TimeSpan.FromSeconds(30)), withdraw.Token);
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, loading.Status);
                }
                clock.AtNextTimer(() => clock.Jump(TimeSpan.FromHours(1)));
                ProviderOperationOutcome click = page.Execute(CommandIntent.ActivateTarget, "#act", null, clock.Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, click.Status);
                Assert.False(click.DeliveryObserved);
                ProviderObservation after = page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#result", clock.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, after.Status);
                Assert.Equal("none", Assert.Single(Assert.Single(after.Details).Cells).ProtectedObserved);
                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
            }
        }

        //◆ Three branches, each positively reached: Failed is the settled negative this resolution can
        //◆  establish itself, which is an ambiguity refused before any dispatch (an absent target is NOT this
        //◆  branch — it is waited for and answers this call's own cut, as the third branch does);
        //◆  CompletionUnknown is an unresolved target (selector unparseable, establishing neither presence nor
        //◆  absence); Expired is this call's own cut lapsing while its SDK wait is still
        //◆  open. The SDK's own timeout can race this call's cut either way, so the hidden leg runs on a
        //◆  HookedSystemClock: the test jumps that clock, inside the provider's own await, past the hidden
        //◆  target's cut, deterministically producing Expired instead of depending on which side wins.
        [Fact]
        public void ChromeProvider_AnswersFailedOnlyForASettledNegative_UnknownForAnUnresolvedTarget_AndExpiredAtItsOwnCut()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, Cut(Budget), CancellationToken.None).Status);

                //◆ settled negative: "div" resolves to two nodes on this page, so the ambiguity is refused
                //◆  inside an open cut with nothing dispatched, and that refusal is this provider's own answer.
                ProviderOperationOutcome ambiguous = page.Execute(CommandIntent.ActivateTarget, "div", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("target-duplicate", ambiguous.ProviderCode);
                Assert.False(ambiguous.DeliveryObserved);

                //◆ unresolved while the cut is still open: neither presence nor absence was established.
                ProviderOperationOutcome unresolved = page.Execute(CommandIntent.ActivateTarget, "[", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unresolved.Status);
                Assert.Equal("target-unresolved", unresolved.ProviderCode);
                Assert.False(unresolved.DeliveryObserved);

                //◆ this one operation's own next native await - resolution or dispatch, whichever arms
                //◆  first - is a valid in-flight boundary for its own cut; jumped is the positive witness.
                bool jumped = false;
                clock.AtNextTimer(() =>
                {
                    jumped = true;
                    clock.Jump(TimeSpan.FromHours(1));
                });

                //◆ one cut, stamped once on this clock and reused: read for "alive" before the call and
                //◆  reread for "lapsed" after it, in the same TimeProvider domain the provider itself reads.
                MonotonicCut hiddenCut = clock.Cut(NeverActionableBudget);
                Assert.False(hiddenCut.Lapsed(clock.GetElapsedTime(hiddenCut.EntryTimestamp)),
                    "the never-actionable target's cut was already lapsed before its call was even made");
                ProviderOperationOutcome hidden = page.Execute(CommandIntent.ActivateTarget, "#hidden", null, hiddenCut, CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, hidden.Status);
                Assert.False(hidden.DeliveryObserved);
                Assert.True(jumped, "the clock-jump hook never ran, so this leg's Expired answer came from a real race, not the controlled cut");
                Assert.True(hiddenCut.Lapsed(clock.GetElapsedTime(hiddenCut.EntryTimestamp)),
                    "the call answered Expired but its own original cut has not lapsed, so that answer did not come from this cut");

                //◆ nothing was ever dispatched to either target, and no late replay arrives. Every read and
                //◆  action from here on takes a fresh cut from this same jumped clock, never the static
                //◆  system cut, so none of it is read as already lapsed by the provider's own clock.
                Assert.Equal("", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                //◆ healthy progress afterwards, and only the one real action is recorded.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#visible", null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("visible;", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
            }
        }

        //◇ The navigation's observation is held 10 s by the launcher; the Navigate still answers Completed well
        //◇ inside that, the observation does happen, and Retire joins it.
        [Fact]
        public void ChromeProvider_AnswersACompletedNavigateWithoutWaitingForItsContainedObservation()
        {
            using (var launcher = new JobLaunchedChrome { SlowFrom = 2, SlowObservation = TimeSpan.FromSeconds(10) })
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.True(Within(() => launcher.Observations == 1));
                Stopwatch navigation = Stopwatch.StartNew();
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                navigation.Stop();
                Assert.Equal(ProviderOperationStatus.Completed, navigated.Status);
                Assert.True(navigation.Elapsed < launcher.SlowObservation, "the Navigate waited " + navigation.Elapsed + " for its observation");
                Assert.True(Within(() => launcher.Observations == 2));
                RetiredWithAccountedCleanup(provider, launcher);
            }
        }

        //◆ The whole asynchronous-observation claim against a real page, in the one place the callbacks are
        //◆  actually taken. Console text emitted while NO command acts is retained and readable: the old route
        //◆  discarded exactly this at the next operation's BeginOperationSpan, so an idle log was silently lost.
        //◆  Text emitted between two commands is read once, after both, on its own order and never inside either
        //◆  command's answer. Two emissions of identical text stay two events with distinct sequences, because
        //◆  they are distinct occurrences and nothing de-duplicates by message. Reading alone releases nothing:
        //◆  the same events are handed out again until a cursor acknowledges them, and only then are they gone.
        //◆  Retirement clears none of it, so the tail stays readable after the browser is retired.
        //◇ Each leg waits for its own callback rather than assuming a receipt: a console callback is
        //◇  asynchronous, so the case bounds the wait and never reads an empty list as proof of nothing.
        [Fact]
        public void ChromeProvider_RetainsIdleAndCrossingConsoleAsSessionObservations_ReadableOnceAndAfterRetirement()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    "data:text/html;charset=utf-8," + Uri.EscapeDataString("<button id='go' onclick=\"console.log('same-text')\">go</button>"),
                    null, Cut(Budget), CancellationToken.None).Status);

                //◆ idle: no command acts, and the old route cleared exactly this at the next span.
                page.BeginOperationSpan();
                ProviderDiagnostics ended = page.EndOperationSpan();
                Assert.DoesNotContain(ended.Entries, each => each.Kind == "console.log");
                ProviderOperationOutcome idleEmit = page.Execute(CommandIntent.ActivateTarget, "#go", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, idleEmit.Status);
                Assert.True(Within(() => provider.ReadSessionDiagnostics(0).Events.Length >= 1));

                //◆ a second emission of the SAME text from a distinct occurrence.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#go", null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() => provider.ReadSessionDiagnostics(0).Events.Length >= 2));

                SessionDiagnosticsReading read = provider.ReadSessionDiagnostics(0);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, read.Status);
                SessionDiagnosticEvent[] same = read.Events.Where(each => each.Message == "same-text").ToArray();
                Assert.True(same.Length >= 2, "identical console text from two occurrences collapsed into " + same.Length + " event(s)");
                Assert.NotEqual(same[0].Sequence, same[1].Sequence);
                Assert.True(same[1].Sequence > same[0].Sequence, "session diagnostics are not in first-observed order");
                foreach (SessionDiagnosticEvent each in same)
                {
                    Assert.Equal("console.log", each.Kind);
                    Assert.NotNull(each.Observed);
                    Assert.NotNull(each.Session);
                    Assert.Equal(Session.SessionId, each.Session.SessionId);
                }
                Assert.Equal(DiagnosticsCollection.Observed, read.Collection);
                Assert.False(read.Retired);

                //◆ reading alone acknowledges nothing: the same events come back.
                Assert.Equal(read.Events.Length, provider.ReadSessionDiagnostics(0).Events.Length);
                //◆ and a cursor does release them, exactly up to it.
                SessionDiagnosticsReading afterFirst = provider.ReadSessionDiagnostics(same[0].Sequence);
                Assert.DoesNotContain(afterFirst.Events, each => each.Sequence <= same[0].Sequence);
                Assert.Contains(afterFirst.Events, each => each.Sequence == same[1].Sequence);

                //◆ the tail survives retirement, which clears nothing.
                RetiredWithAccountedCleanup(provider, launcher);
                SessionDiagnosticsReading retired = provider.ReadSessionDiagnostics(same[0].Sequence);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, retired.Status);
                Assert.True(retired.Retired);
                Assert.Contains(retired.Events, each => each.Sequence == same[1].Sequence && each.Message == "same-text");
            }
        }

        [Fact]
        public void ChromeProvider_LaunchesNothing_WhenRetireClosedOpenAdmissionFirst()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Assert.Equal(ProviderStatus.Done, provider.Retire(null, null, Cut(Budget), CancellationToken.None).Status);
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
            ProviderDiagnostics diagnostics;
                Assert.Equal(ProviderStatus.Failed, provider.Open(Terms(), Scope, new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
                Assert.Null(page);
                Assert.Empty(members);
                Assert.Equal(0, launcher.Launches);
                Assert.Equal(BrowserLaunchContainment.None, provider.ReadBrowserLaunchContainment());
            }
        }

        [Fact]
        public void ChromeProvider_RefusesStartupAndRetires_WhenTheDriverWitnessIsAbsent()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    new RecordingIngress(), TimeProvider.System, () => null);
                try
                {
                    IProviderPage page;
                    ImmutableArray<ProcessRef> members;
                    string code;
                    ProviderDiagnostics diagnostics;
                    Assert.Equal(ProviderStatus.Failed, provider.Open(Terms(), Scope,
                        new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None,
                        out page, out members, out code, out diagnostics));
                    Assert.Equal("witness-asset-absent", code);
                    Assert.Null(page);
                    Assert.Empty(members);
                    Assert.Equal(0, launcher.Launches);
                }
                finally
                {
                    Assert.Equal(ProviderStatus.Done,
                        provider.Retire(null, null, Cut(Budget), CancellationToken.None).Status);
                }
            }
        }

        //◆ one fresh pass cut of the length the composition's retirement activity actually uses, so a case
        //◆  that drives passes itself drives them with the budget shipping has, and the one cleanup lease a pass
        //◆  opens is that same length.
        private static readonly TimeSpan PassBudget = TimeSpan.FromSeconds(5);

        //◆ one labelled field of the provider's own disclosure, so a case can require an exact phase rather
        //◆  than a substring a neighbouring field could also satisfy.
        private static string Field(string identity, string name)
        {
            int at = identity.IndexOf("; " + name + " ", StringComparison.Ordinal);
            Assert.True(at >= 0, "the disclosure has no " + name + " field: " + identity);
            int from = at + name.Length + 3;
            int to = identity.IndexOf(';', from);
            return (to < 0 ? identity.Substring(from) : identity.Substring(from, to - from)).Trim();
        }

        //◆ the identifier the subject announced into this case's own channel, read from that channel. It is
        //◆  this unit's own knowledge of its own arrangement and no product seam, and it establishes nothing by
        //◆  itself: every reading of that process below is made through a handle this case opens on it.
        private static int AnnouncedPid(string channel)
        {
            string text = File.ReadAllText(Path.Combine(channel, "announce.json"));
            const string key = "\"pid\":";
            int at = text.IndexOf(key, StringComparison.Ordinal);
            Assert.True(at >= 0, "the announcement carries no identifier: " + text);
            int from = at + key.Length;
            int to = from;
            while (to < text.Length && (char.IsDigit(text[to]) || text[to] == ' ')) to++;
            return int.Parse(text.Substring(from, to - from).Trim(), CultureInfo.InvariantCulture);
        }

        //◆ The shipping order over a driver this provider started and could not identify inside its own
        //◆  work cut: the cut lapses while the subject's first announcement is still unread, the stop fan-out
        //◆  runs on its zero cut, the scope is retired before the provider, and the provider's owner then re-asks
        //◆  on ordinary fresh pass cuts until the handshake completes and that exact process's exit is observed.
        //◆ Nothing new drives it: no watcher, no sub-budget, no retry counter and no further product command.
        //◇ This is the sub-case the previous course defeated: the acquired driver was disposed on the zero
        //◇ cut, so the only subprocess that could answer the retained channel was dead before any admitted pass.
        //◆ The lapse is produced, not asserted: the case's clock is the system clock plus one offset added
        //◆  the first time this case's own channel carries an announce, so the window is the real one and every
        //◆  later reading advances in real time. The subject's own watch stays relative and real.
        [Fact]
        public void ChromeProvider_IdentifiesAndObservesItsStartedDriver_WhenItsWorkCutLapsedBeforeTheFirstAnnounceWasRead()
        {
            var clock = new AnnouncedWitnessClock(TimeSpan.FromMinutes(10));
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
                ProviderDiagnostics diagnostics;
                ProviderStatus opened = provider.Open(Terms(), Scope, Session, clock.Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics);

                //◆ the original work answer, on the same clock that lapsed: the start was still unidentified
                //◆  and unsettled when its own cut ended, which is the state this case is about.
                Assert.Equal(ProviderStatus.Expired, opened);
                Assert.Equal("driver:Expired", code);
                Assert.Null(page);

                string channel = clock.Channel;
                Assert.NotNull(channel);
                //◆ the retained channel: the start kept its own owned witness directory past its cut, and
                //◆  that directory is the only thing a later pass can identify this driver from.
                Assert.True(Directory.Exists(channel), "the started driver's own channel was not retained: " + channel);

                //◆ positively unauthenticated, and positively not the already-authenticated phase: no
                //◆  identity was adopted and none was proved, so Done must be unreachable until a cleanup pass
                //◆  actually completes the handshake.
                string unidentified = provider.ReadRetirementDiagnosis();
                Assert.Equal("none", Field(unidentified, "adopted"));
                Assert.Contains(Field(unidentified, "custody"), new[] { "channel", "pinned" });
                Assert.Contains("exitObserved false", unidentified);
                Assert.Equal(0, launcher.Registrations);
                Assert.False(launcher.DriverPinHeld);

                using (Process node = Process.GetProcessById(AnnouncedPid(channel)))
                {
                    //◆ the case's own handle on that exact identity, taken while it is alive, so every
                    //◆  reading below is of this process and a later identifier reuse cannot be read as its exit.
                    Assert.NotEqual(IntPtr.Zero, node.Handle);
                    Assert.False(node.HasExited);

                    //◆ the stop fan-out exactly as the composition issues it, on a zero cut, repeated as
                    //◆  every pass issues it, until this provider's own ledger is quiet. A quiet ledger here
                    //◆  establishes that the SDK start had settled, so its object was acquired: that is the state
                    //◆  in which disposing on this pass would have killed the only subject that can answer.
                    ProviderCloseOutcome stop = null;
                    Assert.True(Within(() =>
                    {
                        stop = provider.Retire(null, null, clock.Cut(TimeSpan.Zero), CancellationToken.None);
                        return stop.CallbacksStillRunning == 0;
                    }), "the driver start never settled: " + provider.ReadRetirementDiagnosis());
                    Assert.NotEqual(ProviderStatus.Done, stop.Status);
                    Assert.False(node.HasExited, "the stop fan-out disposed the acquired driver before its one admitted cleanup pass");
                    //◆ and those passes spent nothing: a zero cut never looked, so the one lease is still
                    //◆  unopened and the admitted passes below are the first to ask.
                    Assert.Equal("not-admitted", Field(provider.ReadRetirementDiagnosis(), "resume"));

                    //◆ then the scope's own retirement, before the provider's, in the order Pass() uses.
                    RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, clock.Cut(Budget)), CancellationToken.None);
                    Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                    Assert.False(settled.StillOwned.IsDefault);
                    Assert.Empty(settled.StillOwned);

                    //◆ and the owner's own bounded re-asks, each on its own fresh pass cut of the shipping
                    //◆  length, with the relayed answer supplied as the composition relays it. Convergence is the
                    //◆  subject; one pass sufficing is deliberately not claimed.
                    int passes = 0;
                    ProviderCloseOutcome retired = null;
                    while (passes < RetirePasses)
                    {
                        retired = provider.Retire(Scope, settled, clock.Cut(PassBudget), CancellationToken.None);
                        passes++;
                        if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                        if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                        if (passes < RetirePasses) Thread.Sleep(RetirePauseMilliseconds);
                    }
                    string observed = provider.ReadRetirementDiagnosis();
                    _output.WriteLine("unidentified start converged to " + retired.Status.ToString()
                        + " after " + passes.ToString(CultureInfo.InvariantCulture) + " of " + RetirePasses.ToString(CultureInfo.InvariantCulture)
                        + " passes; driver " + observed);
                    if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                        throw new InvalidOperationException(DriverDiagnosis(provider, retired, stop.Status, passes));
                    Assert.Equal(ProviderStatus.Done, retired.Status);
                    Assert.Equal(0, retired.CallbacksStillRunning);

                    //◆ the identity was established by the cleanup passes themselves, under the one lease,
                    //◆  and the exit by this provider's own pin on that exact process. No adoption happened.
                    Assert.Equal("Established", Field(observed, "resume"));
                    Assert.Equal("pin-exit-observed", Field(observed, "release"));
                    Assert.Contains("exitObserved true", observed);
                    Assert.Equal("released", Field(observed, "custody"));
                    Assert.Equal("none", Field(observed, "adopted"));
                    Assert.Equal(0, launcher.Registrations);
                    Assert.Equal(0, launcher.Releases);

                    //◆ the case's own independent reading, through the handle it has held since before the
                    //◆  stop fan-out: that process really exited.
                    Assert.True(node.HasExited);
                }

                //◆ and the custody left nothing behind: its channel is gone with it.
                Assert.False(Directory.Exists(channel), "the released custody left its channel behind: " + channel);
                AccountedCleanupAfterCustody(provider, launcher);
            }
        }

        //◆ A started driver whose channel can never carry the announcement it needs: the one cleanup lease
        //◆  ends, the custody is released whole, the deferred disposal proceeds unconditionally, and the answer
        //◆  stays honestly owed because no exit of that identity was ever observed.
        //◆ The subject's own announcement is removed from this case's own channel, which is the state a
        //◆  driver that never announced leaves: the channel is readable and carries nothing to identify.
        //◇ The deferral must not become a leak. This is the control for that: it fails if a custody that
        //◇ cannot be identified holds its directory, its pin or that disposal open.
        [Fact]
        public void ChromeProvider_ReleasesAnUnidentifiableCustodyAndDisposesItsDriver_WhenTheOneCleanupLeaseEnded()
        {
            var clock = new AnnouncedWitnessClock(TimeSpan.FromMinutes(10));
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
                ProviderDiagnostics diagnostics;
                Assert.Equal(ProviderStatus.Expired, provider.Open(Terms(), Scope, Session, clock.Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
                Assert.Equal("driver:Expired", code);
                string channel = clock.Channel;
                Assert.NotNull(channel);
                Assert.True(Directory.Exists(channel));
                int announced = AnnouncedPid(channel);

                using (Process node = Process.GetProcessById(announced))
                {
                    Assert.NotEqual(IntPtr.Zero, node.Handle);
                    File.Delete(Path.Combine(channel, "announce.json"));
                    Assert.False(node.HasExited);

                    ProviderCloseOutcome stop = null;
                    Assert.True(Within(() =>
                    {
                        stop = provider.Retire(null, null, clock.Cut(TimeSpan.Zero), CancellationToken.None);
                        return stop.CallbacksStillRunning == 0;
                    }), "the driver start never settled: " + provider.ReadRetirementDiagnosis());
                    Assert.NotEqual(ProviderStatus.Done, stop.Status);
                    Assert.False(node.HasExited);

                    RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, clock.Cut(Budget)), CancellationToken.None);
                    Assert.Equal(RetireOwnedStatus.Retired, settled.Status);

                    //◆ the owner's own re-asks: each looks once, finds nothing to identify and answers at
                    //◆  once, and not one of them may answer Done. When the one original lease ends, the custody
                    //◆  is released and the disposal this provider was holding for it proceeds.
                    Assert.True(Within(() =>
                    {
                        ProviderCloseOutcome pass = provider.Retire(Scope, settled, clock.Cut(PassBudget), CancellationToken.None);
                        Assert.NotEqual(ProviderStatus.Done, pass.Status);
                        return node.HasExited;
                    }), "the deferred driver disposal never proceeded: " + provider.ReadRetirementDiagnosis());

                    string owed = provider.ReadRetirementDiagnosis();
                    _output.WriteLine("unidentifiable custody settled as " + owed);
                    Assert.Contains(Field(owed, "resume"), new[] { "lease-ended", "Refused" });
                    Assert.Equal("released", Field(owed, "custody"));
                    Assert.Contains("exitObserved false", owed);
                    Assert.Equal("none", Field(owed, "adopted"));
                    Assert.True(node.HasExited);
                }

                //◆ nothing unusable is retained: neither the directory nor the pin outlives the lease.
                Assert.False(Directory.Exists(channel), "an unidentifiable custody kept its channel: " + channel);

                //◆ and the answer stays honestly owed however often it is asked: this driver's exit was
                //◆  never observed, so no later pass may turn its absence into Done.
                for (int pass = 0; pass < 3; pass++)
                    Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, clock.Cut(PassBudget), CancellationToken.None).Status);
                AccountedCleanupAfterCustody(provider, launcher);
            }
        }

        //◆ this case's own short pass budget, so the one lease its first admitted retirement opens is short
        //◆  enough to end inside the case while the subject's setup is deliberately still acting. It is a caller's
        //◆  own cut like every other this file stamps; no product budget, watch margin or setting is involved.
        private static readonly TimeSpan LeasedPassBudget = TimeSpan.FromMilliseconds(300);

        //◆ An admitted retirement opens this custody's bound even when it cannot look at it. With the
        //◆  provider's own setup still acting the look is postponed and named, but the lease that pass stamped
        //◆  still ends on its own original cut, and the SDK disposal this provider was holding for that channel
        //◆  then proceeds. A setup that never quiesces must not defer it for ever.
        //◇ The counterexample this is the control for: while a setup acted, no admitted pass stamped the
        //◇ lease, so an unauthenticated custody deferred its driver's disposal with nothing bounding it at all —
        //◇ and that node subprocess sits outside B1's Job by this provider's own contract, so no owned-root or
        //◇ Job backstop would have ended it.
        //◆ The acting setup is produced, not asserted: this case's clock parks the one reading that latches
        //◆  it, after publishing the channel and lapsing the work cut, so the provider's Open really is inside its
        //◆  own identification, holding that custody, while the case retires the provider from its own thread.
        [Fact]
        public void ChromeProvider_OpensTheCustodyBoundAndStillDisposesItsDriver_WhenAnAdmittedRetirementFindsTheSetupActing()
        {
            var clock = new AnnouncedWitnessClock(TimeSpan.FromMinutes(10), true);
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                string openedCode = null;
                var opening = new Background<ProviderStatus>(() =>
                {
                    IProviderPage page;
                    ImmutableArray<ProcessRef> members;
                    string code;
                    ProviderDiagnostics diagnostics;
                    ProviderStatus answer = provider.Open(Terms(), Scope, Session, clock.Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics);
                    openedCode = code;
                    return answer;
                });
                Exception failure = null;
                try
                {
                    clock.Starter.AwaitEntered(() => "driver " + provider.ReadRetirementDiagnosis());

                    //◆ the premise, positively: that start is inside its own identification, holding a
                    //◆  retained channel it has not authenticated, and the subject it is identifying is alive.
                    Assert.False(opening.Finished);
                    string acting = provider.ReadRetirementDiagnosis();
                    Assert.Contains(Field(acting, "custody"), new[] { "channel", "pinned" });
                    Assert.Equal("none", Field(acting, "adopted"));
                    string channel = clock.Channel;
                    Assert.NotNull(channel);
                    Assert.True(Directory.Exists(channel));
                    using (Process node = Process.GetProcessById(AnnouncedPid(channel)))
                    {
                        Assert.NotEqual(IntPtr.Zero, node.Handle);
                        Assert.False(node.HasExited);

                        //◆ the first admitted retirement: its look is postponed by that acting setup and
                        //◆  says so, and it may not answer Done — but the bound it stamped is this custody's
                        //◆  whole window all the same.
                        ProviderCloseOutcome postponed = provider.Retire(null, null, clock.Cut(LeasedPassBudget), CancellationToken.None);
                        Assert.NotEqual(ProviderStatus.Done, postponed.Status);
                        Assert.Equal("setup-acting", Field(provider.ReadRetirementDiagnosis(), "resume"));
                        Assert.False(opening.Finished);

                        //◆ and that bound is enough on its own: the owner's ordinary re-asks end the
                        //◆  deferral once that original lease ends, with the setup still acting and without any
                        //◆  further command, so the SDK object this provider obtained is disposed and its exact
                        //◆  subject exits. Before the bound moved above the look's preconditions, nothing here
                        //◆  could ever have ended it.
                        Assert.True(Within(() =>
                        {
                            provider.Retire(null, null, clock.Cut(LeasedPassBudget), CancellationToken.None);
                            return node.HasExited;
                        }), "the deferred driver disposal never proceeded while the setup acted: " + provider.ReadRetirementDiagnosis());
                        Assert.False(opening.Finished, "the setup finished, so this case no longer establishes an acting setup");
                        Assert.True(node.HasExited);
                    }
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    clock.Starter.Release();
                    try
                    {
                        //◆ the held start then answers for itself, and publishes no late setup: it was
                        //◆  retired while it acted, so it answers Failed for that reason and not with a browser.
                        Assert.Equal(ProviderStatus.Failed, opening.Result());
                        Assert.Equal("provider-retired", openedCode);

                        //◆ nothing about that driver is Done: no exit of that identity was ever observed,
                        //◆  so the custody is released as unidentifiable and stays honestly owed.
                        for (int pass = 0; pass < 3; pass++)
                            Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, clock.Cut(PassBudget), CancellationToken.None).Status);
                        string owed = provider.ReadRetirementDiagnosis();
                        _output.WriteLine("setup-acting custody settled as " + owed);
                        Assert.Contains("exitObserved false", owed);
                        Assert.Equal("released", Field(owed, "custody"));
                        Assert.False(Directory.Exists(clock.Channel), "the released custody kept its channel: " + clock.Channel);

                        //◆ and the launched tree is still the scope owner's to end, in that order.
                        Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, clock.Cut(Budget)), CancellationToken.None).Status);
                        AccountedCleanupAfterCustody(provider, launcher);
                    }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("acting-setup assertion and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        //◆ the owned cleanup every course still owes whatever the provider answered: its owned profiles
        //◆  accounted and the launched tree gone from its Job. It asks for no new command.
        private void AccountedCleanupAfterCustody(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            AccountOwnedProfiles(provider);
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
            while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
            Assert.Equal(0, launcher.ActiveProcesses());
        }

        //◆ the system clock, plus one offset added the first time this case's own witness channel carries an
        //◆  announcement: the subject has announced and no answer has been read yet, so an original work cut
        //◆  lapses exactly inside that window and every reading after it advances in real time again.
        //◆ The channel is found by difference from this case's own baseline, so no other channel is ever
        //◆  read, and the offset is added once by whichever reader first sees that announcement, never on an
        //◆  n-th reading of the clock. Timers are the system's own with their requested due time, so nothing
        //◆  fires early and the subject's own watch, which is relative and real, is untouched.
        private sealed class AnnouncedWitnessClock : TimeProvider
        {
            private readonly string[] _baseline;
            private readonly long _offsetTicks;
            private readonly bool _holdStarter;
            private long _offset;
            private int _latched;
            private string _channel;

            internal AnnouncedWitnessClock(TimeSpan lapse) : this(lapse, false)
            {
            }

            //◆ holdStarter parks the one reading that latches, after the channel is published and the offset
            //◆  added, so the case can require things of a provider whose own setup call is still inside it. The
            //◆  reading it parks is a start's own, taken outside the provider's gate, and it is parked once.
            internal AnnouncedWitnessClock(TimeSpan lapse, bool holdStarter)
            {
                _baseline = Channels();
                _offsetTicks = (long)(lapse.TotalSeconds * TimeProvider.System.TimestampFrequency);
                _holdStarter = holdStarter;
            }

            //◆ the held latching reading, bounded by the shared real-time watchdog like every other hold.
            internal Hold Starter { get; } = new Hold();

            //◆ this case's own channel, known once its announcement appeared; null until then.
            internal string Channel { get { return Volatile.Read(ref _channel); } }

            public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }

            public override long GetTimestamp()
            {
                Announced();
                return TimeProvider.System.GetTimestamp() + Interlocked.Read(ref _offset);
            }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                return TimeProvider.System.CreateTimer(callback, state, dueTime, period);
            }

            internal MonotonicCut Cut(TimeSpan bound)
            {
                return new MonotonicCut(GetTimestamp(), bound);
            }

            private void Announced()
            {
                if (Volatile.Read(ref _latched) != 0) return;
                string announced = null;
                foreach (string channel in Channels())
                {
                    if (Array.IndexOf(_baseline, channel) >= 0) continue;
                    if (File.Exists(Path.Combine(channel, "announce.json"))) announced = channel;
                }
                if (announced == null) return;
                if (Interlocked.Exchange(ref _latched, 1) != 0) return;
                Volatile.Write(ref _channel, announced);
                Interlocked.Add(ref _offset, _offsetTicks);
                if (_holdStarter) Starter.Enter(CancellationToken.None, false);
            }

            private static string[] Channels()
            {
                try { return Directory.GetDirectories(Path.GetTempPath(), "mega-driver-witness-*"); }
                catch (IOException) { return new string[0]; }
                catch (UnauthorizedAccessException) { return new string[0]; }
            }
        }
    }
}
