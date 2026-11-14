//◆ Scope: Check ChromeProvider with pinned Chrome149 under an owned native test Job.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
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
    //◆ Scope:
    //◆   Covers:     Fresh pinned real Chrome and the arrangement’s own Job and profiles per case. Verify image hash;
    //◆               require provider and Job retirement and zero active members.
    //◆   Excludes:   Shipping B1 implementation proof.
    [Collection(RealChromeProviderCases.Name)]
    public sealed class ChromeProviderUnitTest
    {
        private readonly ITestOutputHelper _output;

        public ChromeProviderUnitTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◆ Invariant:    Retain the original assertion if owned cleanup also fails.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Include a hidden match, duplicate and missing target.
        //◇   Because:    Count observes cardinality before strict single-element rules.
        [Fact]
        public void ChromeProvider_CountsWhatTheTargetMatched_IncludingHiddenAndNone_LeavingStrictRulesAlone()
        {
            WithReadPage("<p class=twin>one</p><p class=twin style='display:none'>two</p>"
                + "<p class=twin>three</p><div id=only>solo</div>", page =>
            {
                ProviderObservation three = Count(page, ".twin");
                Assert.Equal("3", Actual(three));
                Assert.Equal("selectorMatchCount", three.Details[0].Cells[0].Column);

                Assert.Equal("1", Actual(Count(page, "#only")));
                ProviderObservation none = Count(page, "#nowhere");
                Assert.Equal(ProviderOperationStatus.Completed, none.Status);
                Assert.Equal(Disposition.Observed, Assert.Single(none.Details).Observation);
                Assert.Equal("0", Assert.Single(none.Details[0].Cells).ProtectedObserved);

                ProviderObservation ambiguous = Read(page, BrowserReadKind.Visibility, ".twin");
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("read:target-duplicate", ambiguous.ProviderCode);
                Assert.Equal(ProviderOperationStatus.Failed,
                    Read(page, BrowserReadKind.TextContent, ".twin").Status);
                ProviderOperationOutcome acting = page.Execute(CommandIntent.ActivateTarget, ".twin", null,
                    Cut(NeverActionableBudget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, acting.Status);
                Assert.False(acting.DeliveryObserved);

                Assert.Equal("0", Actual(Read(page, BrowserReadKind.ChildElementCount, "#only")));
            });
        }

        private static ProviderObservation Probe(IProviderPage page, BrowserReadKind kind, string target,
            string probeValue, string probeText)
        {
            return page.Observe(new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null,
                probeValue, probeText), target, Cut(Budget), CancellationToken.None);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use authored fixed markup for the probe oracle.
        //◇   Because:    Expected value-or-text outcomes do not come from the predicate under test.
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
                //◆ Invariant:    Override only the selected node’s XPath evaluation. Other selectors and the real
                //◆               healthy evaluation stay available.
                + "<script>(function(){var real=document.evaluate.bind(document);"
                + "Object.defineProperty(document,'evaluate',{configurable:true,writable:true,"
                + "value:function(expression,node){"
                + "if(node&&node.id==='unreadable'){throw new Error('selected evaluate failure');}"
                + "return real.apply(null,arguments);}});})();</script>", page =>
            {
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "Hello Mega",
                    "Hello Mega")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host",
                    "  Hello   Mega \n ", "  Hello   Mega \n ")));
                Assert.Equal("selfOrChildValueOrTextFull",
                    Probe(page, BrowserReadKind.TextProbeFull, "#host", "Hello Mega", "Hello Mega")
                        .Details[0].Cells[0].Column);

                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "HELLO MEGA",
                    "hello mega")));

                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#control", "Pay Code",
                    "no-such-text")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#control",
                    "no-such-value", "Pay Code")));

                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#split", "alpha",
                    "no-such-text")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#split",
                    "no-such-value", "beta")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#split", "alphabeta",
                    "alphabeta")));

                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#nbsp", "a b",
                    "a b")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#nbsp", "a b", "a b")));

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

                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#quoted", "it's",
                    "it's")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#quoted", "\"fine\"",
                    "\"fine\"")));
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#quoted",
                    "it's \"fine\"", "it's \"fine\"")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#quoted", "it'x",
                    "it'x")));

                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbePartial, "#host", "llo Me",
                    "llo Me")));
                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "llo Me",
                    "llo Me")));

                Assert.Equal("false", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "absent",
                    "absent")));
                ProviderObservation missing = Probe(page, BrowserReadKind.TextProbeFull, "#nowhere", "a", "b");
                Assert.Equal(ProviderOperationStatus.Completed, missing.Status);
                Assert.Equal("read:target-missing", missing.ProviderCode);
                Assert.Empty(Assert.Single(missing.Details).Cells);
                ProviderObservation ambiguous = Probe(page, BrowserReadKind.TextProbeFull, ".twin", "dup", "dup");
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("read:target-duplicate", ambiguous.ProviderCode);
                ProviderObservation unreadable = Probe(page, BrowserReadKind.TextProbeFull, "#unreadable", "x",
                    "x");
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                Assert.Empty(unreadable.Details[0].Cells);
                Assert.Equal("true", Actual(Probe(page, BrowserReadKind.TextProbeFull, "#host", "Hello Mega",
                    "Hello Mega")));

                Assert.Equal(ProviderOperationStatus.Failed,
                    Probe(page, BrowserReadKind.TextProbeFull, "#host", null, "b").Status);
                Assert.Equal("read:unsupported-selection",
                    Probe(page, BrowserReadKind.TextProbePartial, "#host", "a", null).ProviderCode);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Mix text nodes, direct elements and a deeper descendant.
        //◇   Because:    The wrong child-count scope yields a different number.
        [Fact]
        public void ChromeProvider_AttributeAndChildCountReadsKeepSetEmptyAndUnsetApart_OverImmediateChildrenOnly()
        {
            WithReadPage("<div id=host data-testid='x y' aria-label='' data-odd=\"a]'b\">lead<span id=first>a</span>"
                + "middle<em><b>deep</b></em>tail</div><p id=empty></p>"
                + "<p class=twin></p><p class=twin></p>", page =>
            {
                Assert.Equal("x y", Actual(Attribute(page, "#host", "data-testid")));
                Assert.Equal("data-testid", Attribute(page, "#host", "data-testid").Details[0].Cells[0].Column);
                Assert.Equal("", Actual(Attribute(page, "#host", "aria-label")));
                Assert.Equal("a]'b", Actual(Attribute(page, "#host", "data-odd")));
                Assert.Equal("read:attribute-absent", Attribute(page, "#host", "data-x']").ProviderCode);

                ProviderObservation unset = Attribute(page, "#host", "role");
                Assert.Equal(ProviderOperationStatus.Completed, unset.Status);
                Assert.Equal("read:attribute-absent", unset.ProviderCode);
                Assert.Equal(Disposition.Absent, Assert.Single(unset.Details).Observation);
                ComparisonCell absent = Assert.Single(unset.Details[0].Cells);
                Assert.Equal(Disposition.Absent, absent.Observation);
                Assert.Null(absent.ProtectedObserved);
                Assert.Equal("role", absent.Column);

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Mix native, fieldset, legend, ARIA-chain and shadow-host markup, an unrelated aria-disabled
        //◇               value and a spaced token, then enable the native control.
        //◇   Because:    Native :disabled decides first. Otherwise the nearest true or false decides with only A–Z
        //◇               folded, any other value lets the walk continue, and no role gate applies.
        [Fact]
        public void ChromeProvider_DisabledStateReadsNativeThenTheNearestAriaDisabled_LiveAndWithoutARoleGate()
        {
            WithReadPage("<button id=native disabled aria-disabled=false>n</button>"
                + "<button id=enable onclick=\"document.getElementById('native').disabled=false\">e</button>"
                + "<fieldset disabled><legend><button id=inLegend>l</button></legend><button id=inSet>s</button>"
                + "</fieldset><div aria-disabled=TRUE><span id=plainChild>p</span>"
                + "<button id=reEnabled aria-disabled=false>r</button>"
                + "<div aria-disabled=maybe><button id=throughOther>o</button></div></div>"
                + "<button id=enabled>e</button><button id=spaced aria-disabled=' true'>s</button>"
                + "<div id=host aria-disabled=true></div><p class=twin></p><p class=twin></p>"
                + "<script>document.getElementById('host').attachShadow({mode:'open'}).innerHTML="
                + "'<button id=shadowed>x</button>';</script>", page =>
            {
                ProviderObservation native = Read(page, BrowserReadKind.DisabledState, "#native");
                Assert.Equal("true", Actual(native));
                Assert.Equal("disabledState", native.Details[0].Cells[0].Column);
                Assert.Equal("read:observed", native.ProviderCode);
                Assert.Equal("true", Actual(Read(page, BrowserReadKind.DisabledState, "#inSet")));
                Assert.Equal("false", Actual(Read(page, BrowserReadKind.DisabledState, "#inLegend")));
                Assert.Equal("true", Actual(Read(page, BrowserReadKind.DisabledState, "#plainChild")));
                Assert.Equal("false", Actual(Read(page, BrowserReadKind.DisabledState, "#reEnabled")));
                Assert.Equal("true", Actual(Read(page, BrowserReadKind.DisabledState, "#throughOther")));
                Assert.Equal("false", Actual(Read(page, BrowserReadKind.DisabledState, "#enabled")));
                Assert.Equal("false", Actual(Read(page, BrowserReadKind.DisabledState, "#spaced")));
                Assert.Equal("true", Actual(Read(page, BrowserReadKind.DisabledState, "#shadowed")));

                ProviderObservation missing = Read(page, BrowserReadKind.DisabledState, "#absent");
                Assert.Equal(ProviderOperationStatus.Completed, missing.Status);
                Assert.Equal("read:target-missing", missing.ProviderCode);
                Assert.Equal(Disposition.Absent, Assert.Single(missing.Details).Observation);
                Assert.Empty(missing.Details[0].Cells);
                ProviderObservation ambiguous = Read(page, BrowserReadKind.DisabledState, ".twin");
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("read:target-duplicate", ambiguous.ProviderCode);

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#enable",
                    null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("false", Actual(Read(page, BrowserReadKind.DisabledState, "#native")));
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
                foreach (string target in new[] { "#unreadable", "#actualnull" })
                {
                    ProviderObservation unreadable = Read(page, BrowserReadKind.TextContent, target);
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                    Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                    Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                    Assert.Empty(unreadable.Details[0].Cells);
                }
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

        private static ProviderObservation Keyed(IProviderPage page, string target, string keyColumn, string keyElement,
            params string[] columns)
        {
            return page.Observe(new BrowserReadSelection(BrowserReadKind.TableRow, keyColumn, null,
                ImmutableArray.Create(columns), keyElement: keyElement), target, Cut(Budget), CancellationToken.None);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give each lookalike key its own row with its own result, and rerender one table continuously.
        //◇   Because:    A first-match, substring, wrong-column, nested, hidden or page-wide key would read that row's
        //◇               result. A read across a rerender must answer unknown or the current row, never another.
        [Fact]
        public void ChromeProvider_KeysARowByOneVisibleKeyElementInItsOwnKeyCell_AndNeverByALookalike()
        {
            const string html = "<table id=t><tr><th>Result</th><th>Name</th><th>Note</th></tr>"
                + "<tr><td>Rejected</td><td><span>Ada Lovelace Jr</span> <span>EMP-2</span></td><td>a</td></tr>"
                + "<tr><td>Approved</td><td><span>Ada Lovelace</span> <span>EMP-1</span></td><td>b</td></tr>"
                + "<tr><td>Column</td><td>Other</td><td><span>Wrong Column</span></td></tr>"
                + "<tr><td>Nested</td><td><table><tr><th>Name</th></tr><tr><td><span>Nested Name</span></td></tr>"
                + "</table></td><td>c</td></tr>"
                + "<tr><td>Hidden</td><td><span style=display:none>Hidden Name</span></td><td>d</td></tr>"
                + "<tr><td>Shown</td><td><span style=display:none>Pair</span><span>Pair</span></td><td>e</td></tr>"
                + "<tr><td>Twice</td><td><span>Twin</span><span>Twin</span></td><td>f</td></tr>"
                + "<tr><td>First</td><td><span>Grace</span></td><td>g</td></tr>"
                + "<tr><td>Second</td><td><span>Grace</span></td><td>h</td></tr>"
                + "<tr><td>Shadowed</td><td><span id=host></span></td><td>i</td></tr>"
                + "<tr><td>Captioned</td><td><table><caption><span>Caption Name</span></caption><tr><td>j</td></tr>"
                + "</table></td><td>k</td></tr>"
                + "<tr><td>Aria</td><td><div role=table><span>Aria Name</span></div></td><td>l</td></tr></table>"
                + "<table id=other><tr><th>Name</th><th>Result</th></tr><tr><td><span>Elsewhere</span></td>"
                + "<td>Other</td></tr></table>"
                + "<table class=pair><tr><th>Name</th></tr></table><table class=pair><tr><th>Name</th></tr></table>"
                + "<table id=live><tr><th>Name</th><th>Result</th></tr><tr><td><span>Bob</span></td><td>Other</td></tr>"
                + "<tr><td><span>Ada</span></td><td>Current</td></tr></table>"
                + "<script>document.getElementById('host').attachShadow({ mode: 'open' }).innerHTML ="
                + " '<span>Shadow Name</span>';</script>"
                + "<script>setInterval(() => { const live = document.getElementById('live');"
                + " live.replaceWith(live.cloneNode(true)); }, 0);</script>";
            WithReadPage(html, page =>
            {
                ProviderObservation named = Keyed(page, "#t", "Name", "text=\"Ada Lovelace\"", "Result", "Note");
                Assert.Equal(ProviderOperationStatus.Completed, named.Status);
                Assert.Equal("read:observed", named.ProviderCode);
                CommandDetail detail = Assert.Single(named.Details);
                Assert.Equal("text=\"Ada Lovelace\"", detail.Identity);
                Assert.Equal("#t", detail.ParentIdentity);
                Assert.Equal(new[] { "Result", "Note" }, detail.Cells.Select(cell => cell.Column).ToArray());
                Assert.Equal(new[] { "Approved", "b" }, detail.Cells.Select(cell => cell.ProtectedObserved).ToArray());
                Assert.All(detail.Cells, cell => Assert.Equal(1, cell.Row));
                Assert.Equal("Shown", Actual(Keyed(page, "#t", "Name", "text=\"Pair\"", "Result")));
                Assert.Equal("Approved", Actual(Row(page, "#t", "Name", "Ada Lovelace EMP-1", "Result")));

                foreach (string lookalike in new[] { "text=\"Wrong Column\"", "text=\"Nested Name\"",
                    "text=\"Hidden Name\"", "text=\"Elsewhere\"", "text=\"Ada\"", "text=\"Nobody\"" })
                {
                    ProviderObservation none = Keyed(page, "#t", "Name", lookalike, "Result");
                    Assert.Equal(ProviderOperationStatus.Completed, none.Status);
                    Assert.Equal("read:row-missing", none.ProviderCode);
                    Assert.Equal(Disposition.Absent, Assert.Single(none.Details).Observation);
                    Assert.Empty(none.Details[0].Cells);
                }
                ProviderObservation captioned = Keyed(page, "#t", "Name", "text=\"Caption Name\"", "Result");
                ProviderObservation aria = Keyed(page, "#t", "Name", "text=\"Aria Name\"", "Result");
                Assert.Equal(new[] { "read:row-missing", "read:row-missing" }, new[] { captioned.ProviderCode, aria.ProviderCode });
                Assert.All(new[] { captioned, aria }, nested => Assert.Equal(ProviderOperationStatus.Completed, nested.Status));
                foreach (KeyValuePair<string, string> refused in new[]
                {
                    new KeyValuePair<string, string>("text=\"Twin\"", "read:key-duplicate"),
                    new KeyValuePair<string, string>("text=\"Grace\"", "read:row-duplicate")
                })
                {
                    ProviderObservation ambiguous = Keyed(page, "#t", "Name", refused.Key, "Result");
                    Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                    Assert.Equal(refused.Value, ambiguous.ProviderCode);
                    Assert.Empty(Assert.Single(ambiguous.Details).Cells);
                }
                ProviderObservation absent = Keyed(page, "#absent", "Name", "text=\"Ada\"", "Result");
                Assert.Equal(ProviderOperationStatus.Completed, absent.Status);
                Assert.Equal("read:target-missing", absent.ProviderCode);
                Assert.Equal(Disposition.Absent, Assert.Single(absent.Details).Observation);
                ProviderObservation twoTables = Keyed(page, ".pair", "Name", "text=\"Ada\"", "Name");
                Assert.Equal(ProviderOperationStatus.Failed, twoTables.Status);
                Assert.Equal("read:target-duplicate", twoTables.ProviderCode);
                ProviderObservation shadowed = Keyed(page, "#t", "Name", "text=\"Shadow Name\"", "Result");
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, shadowed.Status);
                Assert.Equal("read:snapshot-unstable", shadowed.ProviderCode);
                Assert.Empty(Assert.Single(shadowed.Details).Cells);

                int unstable = 0;
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    ProviderObservation live = Keyed(page, "#live", "Name", "text=\"Ada\"", "Result");
                    if (live.Status == ProviderOperationStatus.CompletionUnknown)
                    {
                        Assert.Equal("read:snapshot-unstable", live.ProviderCode);
                        unstable++;
                    }
                    else Assert.Equal("Current", Actual(live));
                }
                _output.WriteLine("snapshot-unstable answers across a continuous rerender: " + unstable + " of 20");
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retarget from the page's own getter on the held table's key header, which the provider's
        //◇               read script calls while it evaluates the keys.
        //◇   Because:    The held table then stops being the authored target between the first and third operations,
        //◇               deterministically and with no seam in the provider.
        [Fact]
        public void ChromeProvider_KeyedRowAnswersUnknown_WhenTheHeldTableStopsBeingTheAuthoredTargetDuringTheRead()
        {
            const string html = "<table id=t><tr><th id=keyHeader>Name</th><th>Result</th></tr>"
                + "<tr><td><span>Ada</span></td><td>Held</td></tr></table>"
                + "<script>let moved = false;"
                + " const own = Object.getOwnPropertyDescriptor(Node.prototype, 'textContent').get;"
                + " Object.defineProperty(document.getElementById('keyHeader'), 'textContent', { get() {"
                + " if (!moved) { moved = true; const held = document.getElementById('t'); held.id = 'held';"
                + " const wrapper = document.createElement('table'); wrapper.id = 't'; held.replaceWith(wrapper);"
                + " wrapper.insertRow().insertCell().appendChild(held); }"
                + " return own.call(this); } });</script>";
            WithReadPage(html, page =>
            {
                ProviderObservation retargeted = Keyed(page, "#t", "Name", "text=\"Ada\"", "Result");
                Assert.Equal("read:snapshot-unstable", retargeted.ProviderCode);
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, retargeted.Status);
                Assert.Empty(Assert.Single(retargeted.Details).Cells);
                Assert.Equal("Held", Actual(Keyed(page, "#held", "Name", "text=\"Ada\"", "Result")));
                Assert.Equal("read:header-missing", Keyed(page, "#t", "Name", "text=\"Ada\"", "Result").ProviderCode);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Spend the cut on the substitute clock inside the second operation's await, and let the
        //◇               page's own getter hold its main thread just after that operation answers.
        //◇   Because:    Await reports the completed second operation before it reads the clock, so only admission
        //◇               keeps a third from being submitted. A third submitted anyway would wait on the held page, and
        //◇               the next call would answer previous-call-acting rather than its own unresolved target.
        [Fact]
        public void ChromeProvider_SubmitsNoThirdKeyedOperation_WhenTheCutLapsedWhileTheSecondWasAwaited()
        {
            const string html = "<table id=t><tr><th id=keyHeader>Name</th><th>Result</th></tr>"
                + "<tr><td><span>Ada</span></td><td>Held</td></tr></table>"
                + "<script>let held = false;"
                + " const own = Object.getOwnPropertyDescriptor(Node.prototype, 'textContent').get;"
                + " Object.defineProperty(document.getElementById('keyHeader'), 'textContent', { get() {"
                + " if (!held) { held = true; setTimeout(() => { const end = Date.now() + 4000;"
                + " while (Date.now() < end) {} }, 0); }"
                + " return own.call(this); } });</script>";
            var selection = new BrowserReadSelection(BrowserReadKind.TableRow, "Name", null, ImmutableArray.Create("Result"),
                keyElement: "text=\"Ada\"");
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, "data:text/html;charset=utf-8," + Uri.EscapeDataString(html), null, clock.Cut(Budget), CancellationToken.None).Status);
                int timers = 0;
                bool jumped = false;
                clock.AtNextTimer(() =>
                {
                    timers++;
                    clock.AtNextTimer(() =>
                    {
                        timers++;
                        jumped = true;
                        clock.Jump(TimeSpan.FromHours(1));
                    });
                });
                ProviderObservation lapsed = page.Observe(selection, "#t", clock.Cut(Budget), CancellationToken.None);
                Assert.True(jumped, "the clock jumped at none of the " + timers + " timers armed inside the read");
                Assert.Equal(ProviderOperationStatus.Expired, lapsed.Status);
                Assert.Empty(lapsed.Details);
                ProviderOperationOutcome next = page.Execute(CommandIntent.ActivateTarget, "#nothing", null, clock.Cut(TimeSpan.FromSeconds(1)), CancellationToken.None);
                Assert.Equal("target-unresolved", next.ProviderCode);
                Assert.Equal(ProviderOperationStatus.Expired, next.Status);
                Assert.False(next.DeliveryObserved);
                ProviderObservation after = page.Observe(selection, "#t", clock.Cut(Budget), CancellationToken.None);
                Assert.Equal("Held", Actual(after));
                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
            }
        }

        private const string ControlFault = "control fault no caller reads";

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void DropControlFault()
        {
            new TaskCompletionSource<bool>().SetException(new InvalidOperationException(ControlFault));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Watch the process's unobserved task faults for the faulted read's selector, beside a
        //◇               control fault dropped after the page retired.
        //◇   Because:    No caller holds the release's joined task, so only its finalizer can show its fault was never
        //◇               read; the control shows the finalizer ran. Handle disposal itself is not visible from here.
        [Fact]
        public void ChromeProvider_KeyedReadReleasesWithNoUnobservedFault_WhenItsReadFaultsOrItsFirstAnswerIsLate()
        {
            const string html = "<table id=t><tr><th>Name</th><th>Result</th></tr>"
                + "<tr><td><span>Ada</span></td><td>Held</td></tr></table>"
                + "<button id=busy onclick=\"setTimeout(() => { const end = Date.now() + 4000;"
                + " while (Date.now() < end) {} }, 0)\">busy</button>";
            var unobserved = new List<string>();
            EventHandler<UnobservedTaskExceptionEventArgs> seen = (sender, fault) =>
            {
                lock (unobserved) unobserved.Add(fault.Exception.ToString());
            };
            TaskScheduler.UnobservedTaskException += seen;
            try
            {
                WithReadPage(html, page =>
                {
                    Stopwatch wall = Stopwatch.StartNew();
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#busy", null, Cut(Budget), CancellationToken.None).Status);
                    _output.WriteLine("busy click returned after " + wall.ElapsedMilliseconds + " ms");
                    ProviderObservation late = page.Observe(new BrowserReadSelection(BrowserReadKind.TableRow, "Name", null,
                        ImmutableArray.Create("Result"), keyElement: "text=\"Ada\""), "#t", Cut(TimeSpan.FromSeconds(1)), CancellationToken.None);
                    _output.WriteLine("late read answered " + late.Status + " after " + wall.ElapsedMilliseconds + " ms");
                    Assert.Equal(ProviderOperationStatus.Expired, late.Status);
                    Assert.Equal("Held", Actual(Keyed(page, "#t", "Name", "text=\"Ada\"", "Result")));
                    _output.WriteLine("next read answered after " + wall.ElapsedMilliseconds + " ms");
                    ProviderObservation faulted = Keyed(page, "#t", "Name", "[data-release-fault", "Result");
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, faulted.Status);
                    Assert.Equal("read:query-unreadable", faulted.ProviderCode);
                    Assert.Equal("Held", Actual(Keyed(page, "#t", "Name", "text=\"Ada\"", "Result")));
                });
                DropControlFault();
                string[] faults = new string[0];
                for (int pass = 0; pass < 50 && !faults.Any(fault => fault.Contains(ControlFault)); pass++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    lock (unobserved) faults = unobserved.ToArray();
                    if (!faults.Any(fault => fault.Contains(ControlFault))) Thread.Sleep(100);
                }
                foreach (string fault in faults) _output.WriteLine("unobserved: " + fault);
                Assert.Contains(faults, fault => fault.Contains(ControlFault));
                Assert.DoesNotContain(faults, fault => fault.Contains("data-release-fault"));
            }
            finally
            {
                TaskScheduler.UnobservedTaskException -= seen;
            }
        }

        private static string Named(string name, string tail)
        {
            return "role=table[name=\"" + name + "\" s] >> " + tail;
        }

        private static void Missing(ProviderObservation observation)
        {
            Assert.Equal(ProviderOperationStatus.Completed, observation.Status);
            Assert.Equal("read:target-missing", observation.ProviderCode);
            Assert.Empty(Assert.Single(observation.Details).Cells);
        }

        //◆ Scope:        The count diagnosis: both authored forms over a plain named table with one body row, then
        //◆               each lookalike shape in its own named table, with what each form matched.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count the matches of each form beside its child count.
        //◇   Because:    The diagnosis must name what a selector resolved to, not only whether the read passed.
        [Fact]
        public void ChromeProvider_CountDiagnosis_ReadsBothAuthoredFormsOnAPlainTable_AndNamesWhatEachLookalikeMatched()
        {
            const string head = "<thead><tr><th>Pay run</th></tr></thead>";
            const string row = "<tr><td>Run 1</td></tr>";
            const string html = "<table aria-label='Overview Grid'>" + head + "<tbody>" + row + "</tbody></table>"
                + "<table aria-label='Two Bodies'>" + head + "<tbody>" + row + "</tbody><tbody>" + row + "</tbody></table>"
                + "<table aria-label='Header Body'><tbody><tr><th>Pay run</th></tr></tbody><tbody>" + row
                + "</tbody></table>"
                + "<table aria-label='Shared Body'><tbody><tr><th>Pay run</th></tr>" + row + "</tbody></table>"
                + "<table aria-label='Nested'>" + head + "<tbody><tr><td><table><tbody>" + row
                + "</tbody></table></td></tr></tbody></table>"
                + "<table aria-label='Spacer'>" + head + "<tbody>" + row + "<tr style='display:none'><td></td></tr>"
                + "</tbody></table>"
                + "<table aria-label='Late'>" + head + "<tbody id=late></tbody></table>"
                + "<button id=fill onclick=\"document.getElementById('late').insertAdjacentHTML('beforeend','" + row
                + "')\">fill</button>"
                + "<table role=grid aria-label='Role Grid'>" + head + "<tbody>" + row + "</tbody></table>";
            const string body = "tbody", second = "role=rowgroup >> nth=1";
            WithReadPage(html, page =>
            {
                Assert.Equal("1", Actual(Count(page, Named("Overview Grid", body))));
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.ChildElementCount, Named("Overview Grid", body))));
                Assert.Equal("2", Actual(Count(page, Named("Overview Grid", "role=rowgroup"))));
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.ChildElementCount, Named("Overview Grid", second))));

                foreach (string ambiguous in new[] { "Two Bodies", "Header Body", "Nested" })
                {
                    Assert.Equal("2", Actual(Count(page, Named(ambiguous, body))));
                    ProviderObservation twice = Read(page, BrowserReadKind.ChildElementCount, Named(ambiguous, body));
                    Assert.Equal(ProviderOperationStatus.Failed, twice.Status);
                    Assert.Equal("read:target-duplicate", twice.ProviderCode);
                    Assert.Equal("1", Actual(Read(page, BrowserReadKind.ChildElementCount, Named(ambiguous, second))));
                }
                Assert.Equal("2", Actual(Read(page, BrowserReadKind.ChildElementCount, Named("Shared Body", body))));
                Missing(Read(page, BrowserReadKind.ChildElementCount, Named("Shared Body", second)));
                Assert.Equal("2", Actual(Read(page, BrowserReadKind.ChildElementCount, Named("Spacer", body))));
                Assert.Equal("1", Actual(Count(page, Named("Spacer", "tbody >> tr >> visible=true"))));

                Assert.Equal("0", Actual(Read(page, BrowserReadKind.ChildElementCount, Named("Late", body))));
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#fill", null,
                    Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.ChildElementCount, Named("Late", body))));

                Missing(Read(page, BrowserReadKind.ChildElementCount, Named("Role Grid", body)));
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.ChildElementCount,
                    "role=grid[name=\"Role Grid\" s] >> tbody")));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Witness the caret in the page and record per-character key events.
        //◇   Because:    A replacement fill cannot pass the insertion test; a middle caret controls against append-only
        //◇               behavior.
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

                Assert.Equal("seedXY", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                string events = Actual(Read(page, BrowserReadKind.TextContent, "#log"));
                Assert.Equal("keydown:X;input;keyup:X;keydown:Y;input;keyup:Y;", events);
                Assert.Equal(2, events.Split(';').Count(entry => entry == "input"));
                Assert.Equal(2, events.Split(';').Count(entry => entry.StartsWith("keydown:", StringComparison.Ordinal)));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "Z", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("seedXYZ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#midcaret", null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "M", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("seedMXYZ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#field", null, Cut(Budget), CancellationToken.None).Status);
            });
        }

        //◆ Invariant:    The first click removes the target from its original selector before the next step.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe key events from middle caret through replacement and later insertion.
        //◇   Because:    A single fill, append or repeated deletion gives a different sequence.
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
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#midcaret", null, Cut(Budget), CancellationToken.None).Status);

                ProviderOperationOutcome replaced = page.Execute(CommandIntent.ReplaceText, "#field", "AB", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, replaced.Status);
                Assert.True(replaced.DeliveryObserved);
                Assert.Equal("AB", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                string events = Actual(Read(page, BrowserReadKind.TextContent, "#log"));
                Assert.Contains("keydown:Backspace;", events, StringComparison.Ordinal);
                Assert.Contains("keydown:A;input;keyup:A;keydown:B;input;keyup:B;", events, StringComparison.Ordinal);
                Assert.Equal(3, events.Split(';').Count(entry => entry == "input"));
                Assert.Equal(2, events.Split(';').Count(entry => entry == "keydown:A" || entry == "keydown:B"));
                Assert.Equal(1, events.Split(';').Count(entry => entry == "keydown:Backspace"));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "C", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("ABC", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                ProviderOperationOutcome emptied = page.Execute(CommandIntent.ReplaceText, "#field", "", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, emptied.Status);
                Assert.True(emptied.DeliveryObserved);
                Assert.Equal("", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ReplaceText, "#field", "ok", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("ok", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                ProviderOperationOutcome nowhere = page.Execute(CommandIntent.ReplaceText, "#absent", "x", Cut(TimeSpan.FromMilliseconds(400)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, nowhere.Status);
                Assert.False(nowhere.DeliveryObserved);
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

                    Assert.Equal("hello", Actual(Read(page, BrowserReadKind.TextContent, "#greeting")));
                    Assert.Equal("hello", Actual(Read(page, BrowserReadKind.TextContent, "text=hello")));
                    Assert.Equal("", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                    Assert.Equal("", Actual(Read(page, BrowserReadKind.ControlValue, "role=textbox")));
                    Assert.Equal("true", Actual(Read(page, BrowserReadKind.Visibility, "#greeting")));
                    Assert.Equal("true", Actual(Read(page, BrowserReadKind.Visibility, "text=hello")));

                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "text=act", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("clicked;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#act", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("clicked;clicked;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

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

        //◆ Scope:
        //◆   Covers:     Delayed zero, strict duplicate and one observed action under the cut.
        //◆   Excludes:   A forced interleaving between count and dispatch, or proof that the count pins DOM.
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

                    ProviderOperationOutcome late = page.Execute(CommandIntent.ActivateTarget, "#late", null, Cut(Budget), CancellationToken.None);
                    Assert.Equal(ProviderOperationStatus.Completed, late.Status);
                    Assert.True(late.DeliveryObserved);
                    Assert.Equal("late;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    ProviderOperationOutcome ambiguous = page.Execute(CommandIntent.ActivateTarget, ".dup", null, Cut(Budget), CancellationToken.None);
                    Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                    Assert.Equal("target-duplicate", ambiguous.ProviderCode);
                    Assert.False(ambiguous.DeliveryObserved);
                    Assert.Equal("late;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                    ProviderObservation duplicate = Read(page, BrowserReadKind.TextContent, ".dup");
                    Assert.Equal(ProviderOperationStatus.Failed, duplicate.Status);
                    Assert.Equal("read:target-duplicate", duplicate.ProviderCode);

                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#once", null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("late;once;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                    foreach (string absent in new[] { "#once", "#never" })
                    {
                        ProviderOperationOutcome waited = page.Execute(CommandIntent.ActivateTarget, absent, null, Cut(NeverActionableBudget), CancellationToken.None);
                        Assert.Equal(ProviderOperationStatus.Expired, waited.Status);
                        Assert.False(waited.DeliveryObserved);
                        Assert.Equal("late;once;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));
                    }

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
        //◆ Invariant:    This fixture cut limits one never-actionable leg; it is not a product timing claim.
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

        private static string AnimatedPage()
        {
            const string html = "<div id='tick'>0</div><script>setInterval(function () { document.getElementById('tick').textContent = String(Date.now()); }, 30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static string SettlingPage()
        {
            const string html = "<div id='tick'>0</div><script>var n = 0; var h = setInterval(function () { n++; document.getElementById('tick').textContent = String(n); if (n >= 32) clearInterval(h); }, 30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Invariant:    Witness actual start and final paints of two document-owned colors.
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

        //◆ Invariant:    Decode the delivered base64 in the browser and compare the middle of the image to the two
        //◆               authored colors.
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

        private static string BusyPage()
        {
            const string html = "<button id='act' onclick=\"document.getElementById('result').textContent='clicked'\">act</button><div id='result'>none</div><script>var end = Date.now() + 2500; while (Date.now() < end) {}</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static string HiddenTargetPage()
        {
            const string html = "<div id='hidden' style='display:none' onclick=\"document.getElementById('clicks').textContent+='hidden;'\">hidden</div>"
                + "<button id='visible' type='button' onclick=\"document.getElementById('clicks').textContent+='visible;'\">visible</button>"
                + "<div id='clicks'></div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static string GrammarPage()
        {
            const string html = "<p id='greeting'>hello</p><input id='field'>"
                + "<button id='act' type='button' onclick=\"document.getElementById('clicks').textContent+='clicked;'\">act</button>"
                + "<div id='clicks'></div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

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

        private void RetiredWithAccountedCleanup(ChromeProvider provider, JobLaunchedChrome launcher, TimeProvider clock)
        {
            RetiredWithAccountedCleanup(provider, launcher, Stamped(clock, Budget), clock);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the phase and process observations on a failed retirement.
        //◇   Because:    A bound alone cannot identify the unjoined participant.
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

        //◆ Invariant:    Stamp each cut on the exact clock that consumes it.
        private static MonotonicCut Stamped(TimeProvider clock, TimeSpan bound)
        {
            return new MonotonicCut(clock.GetTimestamp(), bound);
        }

        private void RetiredWithAccountedCleanup(ChromeProvider provider, JobLaunchedChrome launcher, MonotonicCut cut, TimeProvider clock)
        {
            var failures = new List<Exception>();
            try
            {
                if (provider != null)
                {
                    //◆ Invariant:    Re-ask unfinished retirement under fresh bounded pass cuts. Only the actual
                    //◆               provider join followed by Job retirement and emptiness permits profile cleanup.
                    int passes = 0;
                    ProviderCloseOutcome retired = null;
                    ProviderStatus firstStatus = ProviderStatus.Unknown;
                    Stopwatch wall = Stopwatch.StartNew();
                    while (passes < RetirePasses)
                    {
                        TimeSpan left = Budget - wall.Elapsed;
                        if (passes > 0 && left <= TimeSpan.Zero) break;
                        //◆ Invariant:    This route supplies no scope relay. Registered exit must come from the
                        //◆               provider’s pin-release path.
                        retired = provider.Retire(null, null, passes == 0 ? cut : Stamped(clock, left < PassBudget ? left : PassBudget), CancellationToken.None);
                        if (passes == 0) firstStatus = retired.Status;
                        passes++;
                        if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                        if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                        if (Budget - wall.Elapsed > TimeSpan.Zero) Thread.Sleep(RetirePauseMilliseconds);
                    }
                    wall.Stop();
                    _output.WriteLine("provider retirement first pass answered " + firstStatus.ToString()
                        + "; converged to " + retired.Status.ToString() + " after " + passes.ToString(CultureInfo.InvariantCulture)
                        + " passes in " + wall.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)
                        + " s of this course's own " + Budget.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture) + " s wall"
                        + "; callbacks still running " + retired.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture));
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
            if (failures.Count == 0 && provider != null)
            {
                try { AccountOwnedProfiles(provider); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("provider retirement and owned Job cleanup failed", failures);
        }

        //◆ Invariant:    Compare profile cleanup against its original owned leaves; pending removal is never a
        //◆               successful join.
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
            if (!Within(condition)) throw new TimeoutException(what);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Await each observed member count separately.
        //◇   Because:    Open and Navigate own held observation tasks outside their answers.
        [Fact]
        public void ChromeProvider_OpensABlankPageCapturesActsAndReads_AndJoinsEveryTailOnRetire()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                Assert.Equal(BrowserLaunchContainment.None, provider.ReadBrowserLaunchContainment());
                SessionDiagnosticsReading bootstrap = provider.ReadSessionDiagnostics(0);
                IProviderPage page = Opened(provider, launcher);
                SessionDiagnosticsReading quiet = provider.ReadSessionDiagnostics(0);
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
                Assert.DoesNotContain(navigated.Diagnostics, entry => entry.Kind == "console.log");
                SessionDiagnosticsReading logged = provider.ReadSessionDiagnostics(0);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, logged.Status);
                Assert.Contains(logged.Events, each => each.Kind == "console.log" && each.Message == "mega-console-fact"
                    && each.Observed != null && each.Sequence > 0 && each.Session != null);
                Assert.Equal(DiagnosticsCollection.Observed, logged.Collection);
                Assert.Equal(DiagnosticsCollection.Observed, navigated.Collection);
                Assert.True(Within(() => launcher.Observations == 2));
                FrameEvent frame = ingress.AwaitFrame();
                //◆ Scope:
                //◆   Covers:     Real callback transfers base64 and session/receipt facts.
                //◆   Excludes:   Decoded dimensions or payload verification.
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
                SessionDiagnosticsReading explicitlyClosed = provider.ReadSessionDiagnostics(0);
                ProviderStatus reopened = provider.Open(Terms(), Scope, new SessionRef("exec-provider", "session-2", 2),
                    Cut(Budget), CancellationToken.None, out IProviderPage implicitlyClosed,
                    out ImmutableArray<ProcessRef> newMembers, out _, out _);
                Assert.Equal(ProviderStatus.Done, reopened);
                Assert.NotNull(implicitlyClosed);
                Assert.Empty(newMembers);
                RetiredWithAccountedCleanup(provider, launcher);
                Assert.False(implicitlyClosed.ReadPageClosed().Closed);
                Assert.Equal("0/none", Field(provider.ReadRetirementDiagnosis(), "cutFaultsEver"));
                Assert.Equal("closed", Field(provider.ReadRetirementDiagnosis(), "evidenceAdmission"));
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Equal(1, launcher.Launches);

                SessionDiagnosticsReading retired = provider.ReadSessionDiagnostics(0);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, bootstrap.Status);
                Assert.Equal(DiagnosticsCollection.NotApplicable, bootstrap.Collection);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, quiet.Status);
                Assert.Empty(quiet.Events);
                Assert.Equal(0, quiet.Received);
                Assert.Equal(0, quiet.Dropped);
                Assert.Equal(0, quiet.DroppedBytes);
                Assert.Equal(0, quiet.CallbacksActing);
                Assert.True(quiet.CountsExact);
                Assert.False(quiet.Retired);
                Assert.True(retired.Retired);
                Assert.Equal(new[] { DiagnosticsCollection.Observed, DiagnosticsCollection.Observed, DiagnosticsCollection.Observed },
                    new[] { quiet.Collection, explicitlyClosed.Collection, retired.Collection });
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold a callback across the caller’s short Retire wait.
        //◇   Because:    The request can return before the actual callback and reservation join.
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

        private static void AssertFrameForSession(FrameEvent frame)
        {
            Assert.NotNull(frame);
            Assert.Equal(FrameEventKind.Frame, frame.Kind);
            Assert.False(string.IsNullOrEmpty(frame.Encoded));
            Assert.Equal(0, frame.Encoded.Length % 4);
            Assert.Same(Session, frame.Session);
            Assert.Equal("exec-1", frame.ExecutionId);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the real cast callback, request zero-cut stop, then stop the exact registered driver.
        //◇   Because:    The hold blocks the receive loop so driver disposal cannot win before the mechanical stop. The
        //◇               case must release it itself; watchdog release would throw and leak degradation. Require actual
        //◇               exit, one reservation end and Done.
        //◆ Scope:
        //◆   Covers:     The arranged held combination with exact handles.
        //◆   Excludes:   An unheld ordering, all races, or the shipping process owner.
        [Fact]
        public void ChromeProvider_JoinsItsReservationAndRetires_WhenTheScopeOwnerStoppedTheDriverUnderAHeldCastCallback()
        {
            StoppedDriverUnderHeldCallback(false);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Also wait for the browser-close phase before stopping the driver.
        //◇   Because:    This is an ordered positive control alongside the unsynchronised shipping order, not its
        //◇               replacement.
        [Fact]
        public void ChromeProvider_JoinsItsReservationAndRetires_WhenThatStopFindsItsTeardownAlreadyAwaitingTheClose()
        {
            StoppedDriverUnderHeldCallback(true);
        }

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

                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this course proves nothing about it: " + provider.ReadRetirementDiagnosis());
                Assert.Equal(1, launcher.Registrations);
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                Assert.Equal(ExitPinRelease.Owed, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                ingress.HoldNext(held);
                held.AwaitEntered(() => ingress.Describe() + "; control lost=" + provider.ReadDisconnect().Disconnected
                    + "; page closed=" + page.ReadPageClosed().Closed);
                AssertFrameForSession(ingress.HeldEvent(held));

                ProviderCloseOutcome fanOut = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                _output.WriteLine("the zero-cut stop fan-out answered " + fanOut.Status.ToString()
                    + " with callbacks still running " + fanOut.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture)
                    + "; phase " + Field(provider.ReadRetirementDiagnosis(), "cutPhase")
                    + "; " + ingress.Describe());

                //◆ Invariant:    Read the close phase immediately after stop fan-out. The ordering witness is
                //◆               established before stopping the peer.
                Assert.Contains(Field(provider.ReadRetirementDiagnosis(), "cutPhase"), new[]
                {
                    "browser-close-submitted", "driver-dispose-queued", "late-close-awaiting",
                    "browser-close-awaiting", "driver-dispose-awaiting", "ended", "ended-throwing"
                });

                if (awaitClosePhase)
                    Assert.True(Within(() => Field(provider.ReadRetirementDiagnosis(), "cutPhase") == "browser-close-awaiting"),
                        "the teardown never reached its own wait on the browser close: " + provider.ReadRetirementDiagnosis());

                Assert.Equal(ExitPinRelease.Owed, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                Assert.True(launcher.KillDriver(),
                    "the registered driver was not stopped and observed exited through its own retained pin: " + provider.ReadRetirementDiagnosis());

                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                _output.WriteLine("the owned scope's own retirement answered " + settled.Status.ToString()
                    + " with still owned [" + StillOwned(settled) + "]; releases " + launcher.Releases.ToString(CultureInfo.InvariantCulture));
                Assert.True(settled.Status == RetireOwnedStatus.Retired && !settled.StillOwned.IsDefault && settled.StillOwned.Length == 0,
                    "the scope owner could not establish every member's exit, so no owned-scope fact exists to relay: it answered "
                    + settled.Status + " still owning [" + StillOwned(settled) + "]: " + provider.ReadRetirementDiagnosis());
                Assert.Equal(1, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                held.Release();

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

                Assert.Equal(1, ingress.Begins);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                //◆ Invariant:    Read degradation after join; a watchdog throw would silently shorten the held window
                //◆               and must fail.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe root exit and the recorded control loss before Retire without a prior EndSession or
        //◇               Unsubscribe.
        //◇   Because:    Retirement must end its live reservation once and admit nothing after it. Scope retirement
        //◇               supplies exact driver exit independently of quiet. The zero-cut answer is recorded, not a
        //◇               required expiry.
        //◆ Scope:
        //◆   Covers:     Native lost-root and retirement progress, with counts read after actual join.
        //◆   Excludes:   Proof of which closure arm succeeded; SDK may still publish context closure while
        //◆               disconnecting.
        [Fact]
        public void ChromeProvider_EndsItsFrameReservationOnceAndRetiresDone_WhenItsBrowserRootExitedBeforeRetirement()
        {
            RootExitedBeforeRetirement(null);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Add a held callback and a submitted ack to the lost-root course.
        //◇   Because:    The ledger proves submission, not wire delivery. Buffered reply or transport loss can still
        //◇               settle it after release.
        [Fact]
        public void ChromeProvider_EndsItsFrameReservationOnceAndRetiresDone_WhenItsBrowserRootExitedUnderAHeldCastCallback()
        {
            RootExitedBeforeRetirement(new Hold());
        }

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

                    Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this course proves nothing about it: " + provider.ReadRetirementDiagnosis());
                    Assert.Equal(1, launcher.Registrations);
                    ProcessRef driver = launcher.Driver;
                    Assert.NotNull(driver);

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

                    launcher.KillRoot();
                    Assert.True(launcher.RootExited);
                    if (held != null)
                    {
                        held.Release();
                        Assert.True(Within(() => ingress.HeldCompletionIndex(held) > entered),
                            "the held hand-over never completed after its own enqueue: " + ingress.Describe());
                    }
                    Eventually(() => provider.ReadDisconnect().Disconnected,
                        "the control loss was never recorded, so this case's own arrangement is not established");

                    ProviderCloseOutcome unawaited = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                    _output.WriteLine("the zero-cut first retirement answered " + unawaited.Status.ToString()
                        + " with callbacks still running " + unawaited.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture)
                        + "; " + ingress.Describe());

                    //◆ Invariant:    Scope retirement returns its own pin only after exit. Relay that exact answer to
                    //◆               the provider’s subsequent passes.
                    RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                    scopeRetired = true;
                    _output.WriteLine("the owned scope's own retirement answered " + settled.Status.ToString()
                        + " with still owned [" + StillOwned(settled) + "]; releases " + launcher.Releases.ToString(CultureInfo.InvariantCulture)
                        + "; pin held " + launcher.DriverPinHeld.ToString() + "; driver " + provider.ReadRetirementDiagnosis());
                    Assert.True(settled.Status == RetireOwnedStatus.Retired && !settled.StillOwned.IsDefault && settled.StillOwned.Length == 0,
                        "the scope owner could not establish every member's exit, so no owned-scope fact exists to relay: it answered "
                        + settled.Status + " still owning [" + StillOwned(settled) + "]. The SDK disposal this provider scheduled is the only thing that ends that driver, so this names an unfinished disconnection: "
                        + provider.ReadRetirementDiagnosis() + "; " + ingress.Describe());

                    //◆ Invariant:    After pin release the provider cannot fall back to a live pin query.
                    Assert.Equal(1, launcher.Releases);
                    Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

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

                    string identity = provider.ReadRetirementDiagnosis();
                    Assert.Contains("release scope-retired:Execution/scope-chrome", identity);
                    Assert.Contains("exitObserved true", identity);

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
                    try
                    {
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

        private static string StillOwned(RetireOwnedResult retired)
        {
            if (retired == null) return "no answer";
            if (retired.StillOwned.IsDefault) return "unestablished";
            return string.Join(",", retired.StillOwned.Select(each => each == null
                ? "null" : each.Pid.ToString(CultureInfo.InvariantCulture)));
        }

        //◆ Scope:
        //◆   Covers:     One real sample of this session, then observed settling on a quiet page within fixture
        //◆               windows. Record quiet-window count without a new threshold.
        //◆   Excludes:   Final visual paint, native cadence promise or queue retention; this case does not decode the
        //◆               sample.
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

        //◆ Scope:
        //◆   Covers:     After witnessed source flow and start/final paints, decode the handed-over sample and compare
        //◆               its relative color to the independent document colors. Observe bounded geometry and custody
        //◆               before reader navigation.
        //◆   Excludes:   Initial static delivery, held-frame policy or proving silence excludes unprocessed callbacks.
        //◆               The browser decodes its own output; shared encoder/decoder bias is outside this oracle.
        //◆               Frame geometry: a sample's size follows the browser's content view, which can briefly
        //◆               include a blank strip below the page just after a fresh window's first load, and a still
        //◆               page may receive no sample at the new size until it next paints.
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

                AssertFrameForSession(ingress.AwaitFrame());

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget,
                    "#stopMargin", null, Cut(Budget), CancellationToken.None).Status);

                Assert.True(Within(() =>
                    Actual(Read(page, BrowserReadKind.TextContent, "#state")) == "start"), ingress.Describe());
                int atStart = SettledCount(ingress);
                FrameEvent startSample = LastFrameHandedOver(ingress);

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget,
                    "#fill", null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() =>
                    Actual(Read(page, BrowserReadKind.TextContent, "#state")) == "final"), ingress.Describe());
                //◆ Invariant:    Read the final sample after the cast settles and before the decoder navigations can
                //◆               change it.
                int atFinal = SettledCount(ingress);
                FrameEvent finalSample = LastFrameHandedOver(ingress);

                AssertFrameForSession(startSample);
                AssertFrameForSession(finalSample);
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
                Assert.InRange(start.Width, 1, Bounds.MaxWidth);
                Assert.InRange(start.Height, 1, Bounds.MaxHeight);
                Assert.InRange(final.Width, 1, Bounds.MaxWidth);
                Assert.InRange(final.Height, 1, Bounds.MaxHeight);
                Assert.True(Nearer(start.Mean, StartFill, FinalFill),
                    "the sample handed over at the start state is not a picture of it: " + PictureText(start));
                Assert.True(Nearer(final.Mean, FinalFill, StartFill),
                    "the cast's last sample is not a picture of the page's witnessed final state: "
                    + PictureText(final));

                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        //◆ Invariant:    Settled means handed-over count held still for the fixture’s quiet interval, within its
        //◆               watchdog.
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

        //◆ Scope:
        //◆   Covers:     The first page frame after open, a distinct repaint about a second later and a
        //◆               repaint after a viewport change each show the whole configured viewport.
        //◆   Excludes:   Frames before the page's first paint; a cast cap may downscale and pad the view. A frame
        //◆               between the driver's own resize and the contents sizing during a viewport change, which
        //◆               can still be cropped.
        [Fact]
        public void ChromeProvider_CastsTheWholeViewport_FromTheFirstPageFrame_AndAfterAViewportChange()
        {
            WholeViewportCourse(false);
        }

        //◆ Scope:
        //◆   Covers:     A viewport change made before the first navigation still shows the whole changed
        //◆               viewport in the first page frame and in a later repaint.
        [Fact]
        public void ChromeProvider_CastsTheWholeChangedViewport_WhenTheViewportChangesBeforeTheFirstNavigation()
        {
            WholeViewportCourse(true);
        }

        //◆ Invariant:    Retain the original assertion if owned cleanup also fails.
        private void WholeViewportCourse(bool changeFirst)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                try
                {
                    WholeViewport(provider, launcher, ingress, changeFirst);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithAccountedCleanup(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("cast view assertion and retirement failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void WholeViewport(ChromeProvider provider, JobLaunchedChrome launcher, RecordingIngress ingress,
            bool changeFirst)
        {
            IProviderPage page = Opened(provider, launcher);
            if (changeFirst) Assert.Equal(ProviderOperationStatus.Completed, page.Execute(
                CommandIntent.ConfigureViewport, null, "800x500", Cut(Budget), CancellationToken.None).Status);
            int height = changeFirst ? 500 : 600;
            Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget),
                CancellationToken.None).Status);
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                FiveMarkerPage(), null, Cut(Budget), CancellationToken.None).Status);
            Painted(page, ingress, "white");
            FrameEvent[] opening = Painted(page, ingress, "cyan");
            FrameEvent repaint = opening.Last();
            FrameEvent changed = null;
            if (!changeFirst)
            {
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ConfigureViewport,
                    null, "800x500", Cut(Budget), CancellationToken.None).Status);
                changed = Painted(page, ingress, "magenta").Last();
            }
            AssertWholeView(FirstPageFrame(page, opening), "W", 800, height, "first page frame, 800x"
                + height.ToString(CultureInfo.InvariantCulture) + ", paint white");
            AssertWholeView(ReadMarkers(page, repaint), "C", 800, height, "last frame after the repaint, 800x"
                + height.ToString(CultureInfo.InvariantCulture) + ", paint cyan");
            if (changed != null) AssertWholeView(ReadMarkers(page, changed), "M", 800, 500,
                "last frame after the change to 800x500, paint magenta");
        }

        //◆ Scope:
        //◆   Covers:     A window-id answer that arrives only after the viewport change's cut lapsed is
        //◆               followed by no contents-size call, and the change reports expiry.
        [Fact]
        public void ChromeProvider_SendsNoContentsSize_WhenTheWindowLookupEndsAfterTheViewportChangesCutLapsed()
        {
            ContentsSizeCourse(2, "contents-window:Expired", false);
        }

        //◆ Scope:
        //◆   Covers:     A contents-size answer that arrives only after the viewport change's cut lapsed
        //◆               does not make the change report success, although the browser applied it.
        [Fact]
        public void ChromeProvider_DoesNotReportTheViewportChangeCompleted_WhenTheContentsSizeAnswerEndsAfterItsCutLapsed()
        {
            ContentsSizeCourse(3, "contents-size:Expired", true);
        }

        //◆ Invariant:    Retain the original assertion if owned cleanup also fails.
        private void ContentsSizeCourse(int timer, string code, bool applied)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    new RecordingIngress(), clock);
                try
                {
                    ContentsSize(provider, launcher, clock, timer, code, applied);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    clock.AtNextTimer(null);
                    try { RetiredWithAccountedCleanup(provider, launcher, clock); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("contents-size assertion and retirement failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Jump the clock at the n-th timer armed inside the contents-size helper and read
        //◇               the window's outer size from the page.
        //◇   Because:    The jump lapses the cut while that call is in flight. The driver's own resize leaves the
        //◇               window exactly 800 by 500; only a received contents size adds the window furniture.
        private void ContentsSize(ChromeProvider provider, JobLaunchedChrome launcher, HookedSystemClock clock,
            int timer, string code, bool applied)
        {
            IProviderPage page = Opened(provider, launcher);
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                FiveMarkerPage(), null, clock.Cut(Budget), CancellationToken.None).Status);
            string before = Outer(page, clock, outer => true);
            int seen = 0;
            bool jumped = false;
            Action hook = null;
            hook = () =>
            {
                if (Environment.StackTrace.Contains("FitContents") && ++seen == timer)
                {
                    jumped = true;
                    clock.Jump(TimeSpan.FromHours(1));
                }
                else clock.AtNextTimer(hook);
            };
            clock.AtNextTimer(hook);
            ProviderOperationOutcome change = page.Execute(CommandIntent.ConfigureViewport, null, "800x500",
                clock.Cut(Budget), CancellationToken.None);
            clock.AtNextTimer(null);
            Assert.True(jumped, "the hook never reached contents-size timer " + timer.ToString(
                CultureInfo.InvariantCulture) + "; it saw " + seen.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(ProviderOperationStatus.Expired, change.Status);
            Assert.Equal(code, change.ProviderCode);
            Thread.Sleep(1000);
            Func<string, bool> settled = outer =>
            {
                if (!applied) return outer == "800x500";
                string[] size = outer.Split('x');
                int width = int.Parse(size[0], CultureInfo.InvariantCulture);
                int height = int.Parse(size[1], CultureInfo.InvariantCulture);
                return width > 800 && height > 500 && height < 700;
            };
            string after = Outer(page, clock, settled);
            _output.WriteLine("outer before " + before + ", after the lapsed change " + after);
            Assert.True(settled(after), "the window's outer size after the lapsed change is " + after);
        }

        private static string Outer(IProviderPage page, HookedSystemClock clock, Func<string, bool> settled)
        {
            string outer = null;
            Within(() =>
            {
                outer = Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty), "#outer", clock.Cut(Budget), CancellationToken.None));
                return outer.Length > 0 && settled(outer);
            });
            return outer;
        }

        //◆ Invariant:    Four 40-pixel corner blocks and a 10-pixel centre mark that ignore the pointer;
        //◆               each click on the fill paints the next background and names it after two frames.
        private static string FiveMarkerPage()
        {
            const string html = "<style>html,body{margin:0;height:100%;overflow:hidden}"
                + "#fill{position:fixed;left:0;top:0;width:100%;height:100%;background:#fff}"
                + ".m{position:fixed;width:40px;height:40px;pointer-events:none}"
                + "#state,#outer{position:fixed;left:-9999px;top:0}</style><div id='fill'></div>"
                + "<div class='m' style='left:0;top:0;background:#f00'></div>"
                + "<div class='m' style='right:0;top:0;background:#0c0'></div>"
                + "<div class='m' style='left:0;bottom:0;background:#00f'></div>"
                + "<div class='m' style='right:0;bottom:0;background:#ff0'></div>"
                + "<div class='m' style='left:50%;top:50%;width:10px;height:10px;margin:-5px 0 0 -5px;"
                + "background:#000'></div><div id='state'></div><div id='outer'></div><script>"
                + "var f=document.getElementById('fill'),s=document.getElementById('state'),"
                + "o=document.getElementById('outer'),c=['white','cyan','magenta'],v=['#fff','#0ff','#f0f'],n=0;"
                + "function painted(){requestAnimationFrame(function(){requestAnimationFrame(function(){"
                + "s.textContent=c[n];});});}f.addEventListener('click',function(){n=Math.min(n+1,2);"
                + "f.style.background=v[n];painted();});painted();"
                + "setInterval(function(){o.textContent=outerWidth+'x'+outerHeight;},50);</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ Invariant:    Paint the named state (a click on the fill after the first), witness it, wait until
        //◆               the cast settles and return every frame handed over so far.
        private static FrameEvent[] Painted(IProviderPage page, RecordingIngress ingress, string state)
        {
            if (state != "white") Assert.Equal(ProviderOperationStatus.Completed, page.Execute(
                CommandIntent.ActivateTarget, "#fill", null, Cut(Budget), CancellationToken.None).Status);
            Assert.True(Within(() => Actual(Read(page, BrowserReadKind.TextContent, "#state")) == state),
                ingress.Describe());
            SettledCount(ingress);
            return ingress.Events().Where(each => each.Kind == FrameEventKind.Frame).ToArray();
        }

        private MarkedView FirstPageFrame(IProviderPage page, FrameEvent[] frames)
        {
            for (int at = 0; at < frames.Length && at < 12; at++)
            {
                MarkedView view = ReadMarkers(page, frames[at].Encoded);
                _output.WriteLine("frame #" + (at + 1).ToString(CultureInfo.InvariantCulture) + ": " + view.Text);
                if (view.Background == "W" && view.Boxes[0][2] >= 0) return view;
            }
            Assert.True(false, "none of the first frames shows the page");
            return null;
        }

        private MarkedView ReadMarkers(IProviderPage page, FrameEvent frame)
        {
            return ReadMarkers(page, frame.Encoded);
        }

        private MarkedView ReadMarkers(IProviderPage page, string encoded)
        {
            Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                MarkerReaderPage(encoded), null, Cut(Budget), CancellationToken.None).Status);
            string published = null;
            Assert.True(Within(() =>
            {
                published = Actual(Read(page, BrowserReadKind.TextContent, "#probe"));
                return published.Length > 0;
            }), "the marker reader published nothing");
            string[] parts = published.Split(',');
            Assert.True(parts.Length == 22, "the marker reader answered " + published);
            var read = new int[22];
            for (int at = 0; at < 22; at++)
                if (at != 2) Assert.True(int.TryParse(parts[at], NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out read[at]), "the marker reader answered " + published);
            return new MarkedView(published, read, parts[2]);
        }

        //◆ Invariant:    Decode the delivered base64 in the browser and report the frame size, the
        //◆               dominant background, each corner colour's bounding box and the centre mark's centroid.
        private static string MarkerReaderPage(string encoded)
        {
            const string head = "<style>html,body{margin:0;background:#000}</style><img id='picture'>"
                + "<div id='probe'></div><script>var i=document.getElementById('picture'),"
                + "out=document.getElementById('probe');function k(r,g,b){"
                + "if(r>170&&g<90&&b<90)return 0;if(r<90&&g>140&&b<90)return 1;if(r<90&&g<90&&b>170)return 2;"
                + "if(r>170&&g>170&&b<100)return 3;if(r<50&&g<50&&b<50)return 4;if(r>200&&g>200&&b>200)return 5;"
                + "if(r<90&&g>170&&b>170)return 6;if(r>170&&g<90&&b>170)return 7;return -1;}"
                + "i.onload=function(){try{var c=document.createElement('canvas');c.width=i.naturalWidth;"
                + "c.height=i.naturalHeight;var x=c.getContext('2d');x.drawImage(i,0,0);var w=c.width,h=c.height,"
                + "d=x.getImageData(0,0,w,h).data,box=[],count=[0,0,0,0,0,0,0,0];for(var q=0;q<4;q++)"
                + "box.push([w,h,-1,-1]);for(var y=0;y<h;y++)for(var z=0;z<w;z++){var p=(y*w+z)*4,"
                + "t=k(d[p],d[p+1],d[p+2]);if(t<0)continue;count[t]++;if(t<4){var b=box[t];"
                + "if(z<b[0])b[0]=z;if(y<b[1])b[1]=y;if(z>b[2])b[2]=z;if(y>b[3])b[3]=y;}}"
                + "var bg=['K','W','C','M'][[count[4],count[5],count[6],count[7]].indexOf(Math.max(count[4],"
                + "count[5],count[6],count[7]))],l=box[0][2]<0?0:box[0][0]+45,tp=box[0][2]<0?0:box[0][1]+45,"
                + "r=box[3][2]<0?w-1:box[3][2]-45,bt=box[3][2]<0?h-1:box[3][3]-45,sx=0,sy=0,n=0;"
                + "for(var y2=tp;y2<=bt;y2++)for(var z2=l;z2<=r;z2++){var p2=(y2*w+z2)*4;"
                + "if(k(d[p2],d[p2+1],d[p2+2])==4){sx+=z2;sy+=y2;n++;}}var a=[w,h,bg];"
                + "for(var q2=0;q2<4;q2++)a=a.concat(box[q2]);a.push(n?Math.round(sx/n*10):-1,"
                + "n?Math.round(sy/n*10):-1,n);out.textContent=a.join(',');}"
                + "catch(e){out.textContent='read-failed:'+e.message;}};"
                + "i.onerror=function(){out.textContent='decode-failed';};i.src='data:image/jpeg;base64,";
            const string tail = "';</script>";
            return "data:text/html," + Uri.EscapeDataString(head) + encoded + Uri.EscapeDataString(tail);
        }

        //◆ Invariant:    Boxes are red, green, blue and yellow as left, top, right, bottom; an absent
        //◆               colour has right -1. The centroid is in pixels.
        private sealed class MarkedView
        {
            internal MarkedView(string text, int[] read, string background)
            {
                Text = text;
                Width = read[0];
                Height = read[1];
                Background = background;
                Boxes = new int[4][];
                for (int at = 0; at < 4; at++) Boxes[at] = new[] { read[3 + 4 * at], read[4 + 4 * at],
                    read[5 + 4 * at], read[6 + 4 * at] };
                CentreX = read[19] / 10.0;
                CentreY = read[20] / 10.0;
            }
            internal string Text { get; }
            internal int Width { get; }
            internal int Height { get; }
            internal string Background { get; }
            internal int[][] Boxes { get; }
            internal double CentreX { get; }
            internal double CentreY { get; }
        }

        //◆ Invariant:    The four corner blocks bound one rectangle with the viewport's aspect, each block
        //◆               scaled with it, and the centre mark lies at its middle, each within 3 pixels.
        private void AssertWholeView(MarkedView view, string background, int width, int height, string label)
        {
            _output.WriteLine(label + ": " + view.Text);
            string why = label + " is not the whole viewport: " + view.Text;
            Assert.True(view.Width <= Bounds.MaxWidth && view.Height <= Bounds.MaxHeight, why);
            Assert.True(view.Background == background, why);
            string[] names = { "red top-left", "green top-right", "blue bottom-left", "yellow bottom-right" };
            for (int at = 0; at < 4; at++) Assert.True(view.Boxes[at][2] >= 0, names[at] + " block absent; " + why);
            int[] red = view.Boxes[0], green = view.Boxes[1], blue = view.Boxes[2], yellow = view.Boxes[3];
            double scale = (yellow[2] - red[0] + 1) / (double)width;
            Assert.True(Math.Abs(green[2] - yellow[2]) <= 3 && Math.Abs(green[1] - red[1]) <= 3, why);
            Assert.True(Math.Abs(blue[0] - red[0]) <= 3 && Math.Abs(blue[3] - yellow[3]) <= 3, why);
            Assert.True(Math.Abs(yellow[3] - red[1] + 1 - height * scale) <= 3, "aspect; " + why);
            for (int at = 0; at < 4; at++)
                Assert.True(Math.Abs(view.Boxes[at][2] - view.Boxes[at][0] + 1 - 40 * scale) <= 3
                    && Math.Abs(view.Boxes[at][3] - view.Boxes[at][1] + 1 - 40 * scale) <= 3,
                    names[at] + " block cut; " + why);
            Assert.True(Math.Abs(view.CentreX - (red[0] + yellow[2]) / 2.0) <= 3
                && Math.Abs(view.CentreY - (red[1] + yellow[3]) / 2.0) <= 3, "centre; " + why);
        }

        private static readonly int[] StartFill = { 255, 0, 0 };
        private static readonly int[] FinalFill = { 0, 0, 255 };

        private static string Rgb(int[] colour)
        {
            return "rgb(" + colour[0].ToString(CultureInfo.InvariantCulture) + ","
                + colour[1].ToString(CultureInfo.InvariantCulture) + ","
                + colour[2].ToString(CultureInfo.InvariantCulture) + ")";
        }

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

        //◆ Scope:
        //◆   Covers:     One unconfirmed reserved subscribe and a retired provider’s deliberate silence. Lapse the
        //◆               native await to take the reservation without starting cast.
        //◆   Excludes:   All unconfirmed paths, actual ingress admission or counted lost frames.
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

                FrameEvent report = Assert.Single(ingress.Events());
                Assert.Equal(FrameEventKind.Degradation, report.Kind);
                Assert.Equal("subscribe-unconfirmed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Equal("exec-1", report.ExecutionId);
                Assert.Null(report.Encoded);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(FrameLossGroup.Ordinary, report.Loss.Group);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Assert typed StartUnconfirmed.
                //◇   Because:    The summary omits stage text, so only the typed reason preserves it.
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

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Single(ingress.Events());

                ScreencastOutcome afterRetirement = page.Subscribe(Bounds, Session, clock.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Failed, afterRetirement.Status);
                Assert.Equal(1, ingress.Begins);
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Single(ingress.Events());
            }
        }

        //◆ Invariant:    Enable throwing clock reads only while awaiting animated frame callbacks.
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

        //◆ Scope:
        //◆   Covers:     Real pre-existing page crash followed by provider Close and retained crash observation.
        //◆   Excludes:   Which context-close route produced Done. A page-closed-only implementation could satisfy this
        //◆               test; no extra production observation seam is implied.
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

                Assert.True(page.ReadPageClosed().Closed);
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(ProviderOperationStatus.PageClosed, page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None).Status);
                RetiredWithAccountedCleanup(provider, launcher);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Drop the exact pin without terminating its driver.
        //◇   Because:    NoPin establishes no exit even after adoption. The drop records only whether the wait observed
        //◇               a signal.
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

                bool wasSignalled;
                Assert.True(launcher.DropDriverPinWithoutTerminating(out wasSignalled));
                Assert.False(wasSignalled, "the driver had already exited, so this control cannot establish NoPin over a live driver");
                Assert.False(launcher.DriverPinHeld);
                Assert.Equal(0, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                ProviderCloseOutcome refused = provider.Retire(null, null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Unknown, refused.Status);
                Assert.Contains("release NoPin", provider.ReadRetirementDiagnosis());
                Assert.Contains("exitObserved false", provider.ReadRetirementDiagnosis());
                Assert.Contains("custody released", provider.ReadRetirementDiagnosis());

                Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status);
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a real scope owner’s retired result after it released the exact pin.
        //◇   Because:    Foreign or unestablished relays cannot establish exit. The exact relay on the same provider is
        //◇               the healthy control against unconditional Unknown.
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

                Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None).Status);
                Assert.Equal(0, launcher.Releases);
                Assert.True(launcher.DriverPinHeld);

                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                Assert.False(settled.StillOwned.IsDefault);
                Assert.Empty(settled.StillOwned);
                Assert.Equal(1, launcher.Releases);
                Assert.False(launcher.DriverPinHeld);

                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                var refused = new[]
                {
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(new OwnedScope(Scope.ScopeId + "-other", Scope.Kind), settled),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(new OwnedScope(Scope.ScopeId, OwnedScopeKind.SharedWorker), settled),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(driver), true)),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Owed, default(ImmutableArray<ProcessRef>), true)),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create((ProcessRef)null))),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Expired, ImmutableArray<ProcessRef>.Empty)),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Cancelled, ImmutableArray<ProcessRef>.Empty)),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Unavailable, ImmutableArray<ProcessRef>.Empty)),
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

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Accept an Owed relay whose only entry reuses the driver's PID at another start.
                //◇   Because:    Absence of the exact driver identity, not the status, is the witness. The next case
                //◇               accepts Retired with an empty list.
                var reused = new ProcessRef(driver.Pid, driver.StartTime.AddTicks(1), Scope);
                var owedWithoutDriver = new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(reused), true);
                ProviderCloseOutcome accepted = provider.Retire(Scope, owedWithoutDriver, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, accepted.Status);
                Assert.Equal(0, accepted.CallbacksStillRunning);
                Assert.Contains("release scope-retired:Execution/scope-chrome", provider.ReadRetirementDiagnosis());
                Assert.Contains("exitObserved true", provider.ReadRetirementDiagnosis());

                Assert.Equal(1, launcher.Releases);
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◆ Invariant:    Follow shipping order: stop fan-out, observed scope retirement, then relay to provider. SDK
        //◆               join and profiles remain independently required.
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
                Assert.Equal(1, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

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

                Assert.NotEmpty(provider.ReadProfiles());
                AccountedCleanupAfterCustody(provider, launcher);
            }
        }

        //◆ Scope:
        //◆   Covers:     Independent SDK join when given the strongest constructed driver-exit relay.
        //◆   Excludes:   Real scope retirement for this leg. The provider must still converge only after its actual SDK
        //◆               work joins.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenAValidScopeFactArrivesWhileItsOwnSdkWorkStillActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadRetirementDiagnosis());
                var settled = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);

                ProviderCloseOutcome unjoined = provider.Retire(Scope, settled, Cut(TimeSpan.Zero), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, unjoined.Status);
                Assert.Contains("exitObserved true", provider.ReadRetirementDiagnosis());

                RetiredWithAccountedCleanup(provider, launcher);
                Assert.Contains("custody released", provider.ReadRetirementDiagnosis());
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Refuse adoption after the real purpose handshake and hold an independent exact handle.
        //◇   Because:    Provider must observe its own authenticated driver’s exit after SDK disposal, without an
        //◇               adopted reference or test kill.
        [Fact]
        public void ChromeProvider_ObservesItsOwnUnadoptedDriverExit_WhenTheHandshakeAuthenticatedItAndTheAdoptionWasRefused()
        {
            using (var launcher = new JobLaunchedChrome { RefusesDriverRegistration = true })
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);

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
                    Assert.NotEqual(IntPtr.Zero, node.Handle);
                    Assert.False(node.HasExited);

                    ProviderCloseOutcome unestablished = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                    Assert.NotEqual(ProviderStatus.Done, unestablished.Status);
                    string refused = provider.ReadRetirementDiagnosis();
                    Assert.Contains("release pin-not-polled:Expired", refused);
                    Assert.Contains("exitObserved false", refused);
                    Assert.Contains("custody authenticated", refused);

                    RetiredWithAccountedCleanup(provider, launcher);
                    string observed = provider.ReadRetirementDiagnosis();
                    Assert.Contains("release pin-exit-observed", observed);
                    Assert.Contains("exitObserved true", observed);
                    Assert.Contains("custody released", observed);

                    Assert.True(node.HasExited);

                    Assert.Equal(0, launcher.Releases);
                    Assert.Equal(0, launcher.Registrations);
                }
            }
        }

        //◆ Invariant:    Kill the exact root after Retire starts waiting on its requested page close and before own
        //◆               disconnection.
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

        //◆ Invariant:    Hold message handling in the cast callback during the crash; release it while own Close acts.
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

        //◆ Invariant:    Offset the original clock inside the awaited prior call. Its completion does not allow a late
        //◆               dispatch.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Advance the clock inside the actual hidden-target await.
        //◇   Because:    Separate elapsed Expired from settled duplicate and unparseable unknown without relying on SDK
        //◇               timeout ordering.
        [Fact]
        public void ChromeProvider_AnswersFailedOnlyForASettledNegative_UnknownForAnUnresolvedTarget_AndExpiredAtItsOwnCut()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, Cut(Budget), CancellationToken.None).Status);

                ProviderOperationOutcome ambiguous = page.Execute(CommandIntent.ActivateTarget, "div", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, ambiguous.Status);
                Assert.Equal("target-duplicate", ambiguous.ProviderCode);
                Assert.False(ambiguous.DeliveryObserved);

                ProviderOperationOutcome unresolved = page.Execute(CommandIntent.ActivateTarget, "[", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unresolved.Status);
                Assert.Equal("target-unresolved", unresolved.ProviderCode);
                Assert.False(unresolved.DeliveryObserved);

                bool jumped = false;
                clock.AtNextTimer(() =>
                {
                    jumped = true;
                    clock.Jump(TimeSpan.FromHours(1));
                });

                MonotonicCut hiddenCut = clock.Cut(NeverActionableBudget);
                Assert.False(hiddenCut.Lapsed(clock.GetElapsedTime(hiddenCut.EntryTimestamp)),
                    "the never-actionable target's cut was already lapsed before its call was even made");
                ProviderOperationOutcome hidden = page.Execute(CommandIntent.ActivateTarget, "#hidden", null, hiddenCut, CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, hidden.Status);
                Assert.False(hidden.DeliveryObserved);
                Assert.True(jumped, "the clock-jump hook never ran, so this leg's Expired answer came from a real race, not the controlled cut");
                Assert.True(hiddenCut.Lapsed(clock.GetElapsedTime(hiddenCut.EntryTimestamp)),
                    "the call answered Expired but its own original cut has not lapsed, so that answer did not come from this cut");

                Assert.Equal("", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#visible", null, clock.Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("visible;", Actual(page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#clicks", clock.Cut(Budget), CancellationToken.None)));

                RetiredWithAccountedCleanup(provider, launcher, clock.Cut(Budget), clock);
            }
        }

        //◆ Invariant:    Hold the member observation independently so Navigate must return before it.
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

        //◆ BoundInference:
        //◆   From:       Two identical console texts from distinct activations
        //◆   Warrants:   Distinct session receipts remain ordered and readable until acknowledged, including across
        //◆               retirement.
        //◆   LeavesOpen: Whether a callback arrived while idle or spanning commands.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Wait on the observed callback count.
        //◇   Because:    The SDK delivers asynchronously; an empty read does not establish no event.
        [Fact]
        public void ChromeProvider_RetainsDistinctSameTextConsoleEventsUntilAcknowledgedAndAcrossRetirement()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    "data:text/html;charset=utf-8," + Uri.EscapeDataString("<button id='go' onclick=\"console.log('same-text')\">go</button>"),
                    null, Cut(Budget), CancellationToken.None).Status);

                page.BeginOperationSpan();
                ProviderDiagnostics ended = page.EndOperationSpan();
                Assert.DoesNotContain(ended.Entries, each => each.Kind == "console.log");
                ProviderOperationOutcome idleEmit = page.Execute(CommandIntent.ActivateTarget, "#go", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, idleEmit.Status);
                Assert.True(Within(() => provider.ReadSessionDiagnostics(0).Events.Length >= 1));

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

                Assert.Equal(read.Events.Length, provider.ReadSessionDiagnostics(0).Events.Length);
                SessionDiagnosticsReading afterFirst = provider.ReadSessionDiagnostics(same[0].Sequence);
                Assert.DoesNotContain(afterFirst.Events, each => each.Sequence <= same[0].Sequence);
                Assert.Contains(afterFirst.Events, each => each.Sequence == same[1].Sequence);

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
                    ImmutableArray<ProcessRef> members;
                    string code;
                    ProviderDiagnostics diagnostics;
                    Assert.Equal(ProviderStatus.Failed, provider.Open(Terms(), Scope,
                        new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None,
                        out IProviderPage page, out members, out code, out diagnostics));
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

        private static readonly TimeSpan PassBudget = TimeSpan.FromSeconds(5);

        private static string Field(string identity, string name)
        {
            int at = identity.IndexOf("; " + name + " ", StringComparison.Ordinal);
            Assert.True(at >= 0, "the disclosure has no " + name + " field: " + identity);
            int from = at + name.Length + 3;
            int to = identity.IndexOf(';', from);
            return (to < 0 ? identity.Substring(from) : identity.Substring(from, to - from)).Trim();
        }

        //◆ BoundInference:
        //◆   From:       Announced PID
        //◆   Warrants:   Identity candidate from this case’s owned channel.
        //◆   LeavesOpen: An authenticated identity or exit.
        private static int AnnouncedPid(string channel)
        {
            string text = File.ReadAllText(Path.Combine(channel, "announce.json"));
            int pid = AnnouncedNumber(text, "pid");
            Assert.True(pid > 0, "the announcement carries no identifier: " + text);
            return pid;
        }

        //◆ BoundInference:
        //◆   From:       Announced number
        //◆   Warrants:   The decimal value this document records for exactly this key, or -1 when it records none
        //◆               readably. The value alone establishes no identity, parentage or liveness.
        private static int AnnouncedNumber(string text, string key)
        {
            if (text == null) return -1;
            string quoted = "\"" + key + "\":";
            int at = text.IndexOf(quoted, StringComparison.Ordinal);
            if (at < 0) return -1;
            int from = at + quoted.Length;
            int to = from;
            while (to < text.Length && (char.IsDigit(text[to]) || text[to] == ' ')) to++;
            int value;
            return int.TryParse(text.Substring(from, to - from).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : -1;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Lapse when the owned announcement first appears, before reading it.
        //◇   Because:    Zero-cut stop must preserve the only answering driver. Ordinary retirement passes under the
        //◇               original cleanup lease must authenticate and observe its exact exit.
        [Fact]
        public void ChromeProvider_IdentifiesAndObservesItsStartedDriver_WhenItsWorkCutLapsedBeforeTheFirstAnnounceWasRead()
        {
            var clock = new WitnessChannelClock(TimeSpan.FromMinutes(10));
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
                ProviderDiagnostics diagnostics;
                ProviderStatus opened = provider.Open(Terms(), Scope, Session, clock.Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics);

                Assert.Equal(ProviderStatus.Expired, opened);
                Assert.Equal("driver:Expired", code);
                Assert.Null(page);

                string channel = clock.Channel;
                Assert.NotNull(channel);
                Assert.True(Directory.Exists(channel), "the started driver's own channel was not retained: " + channel);

                string unidentified = provider.ReadRetirementDiagnosis();
                Assert.Equal("none", Field(unidentified, "adopted"));
                Assert.Contains(Field(unidentified, "custody"), new[] { "channel", "pinned" });
                Assert.Contains("exitObserved false", unidentified);
                Assert.Equal(0, launcher.Registrations);
                Assert.False(launcher.DriverPinHeld);

                using (Process node = Process.GetProcessById(AnnouncedPid(channel)))
                {
                    Assert.NotEqual(IntPtr.Zero, node.Handle);
                    Assert.False(node.HasExited);

                    ProviderCloseOutcome stop = null;
                    Assert.True(Within(() =>
                    {
                        stop = provider.Retire(null, null, clock.Cut(TimeSpan.Zero), CancellationToken.None);
                        return stop.CallbacksStillRunning == 0;
                    }), "the driver start never settled: " + provider.ReadRetirementDiagnosis());
                    Assert.NotEqual(ProviderStatus.Done, stop.Status);
                    Assert.False(node.HasExited, "the stop fan-out disposed the acquired driver before its one admitted cleanup pass");
                    Assert.Equal("not-admitted", Field(provider.ReadRetirementDiagnosis(), "resume"));

                    RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, clock.Cut(Budget)), CancellationToken.None);
                    Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                    Assert.False(settled.StillOwned.IsDefault);
                    Assert.Empty(settled.StillOwned);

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

                    Assert.Equal("Established", Field(observed, "resume"));
                    Assert.Equal("pin-exit-observed", Field(observed, "release"));
                    Assert.Contains("exitObserved true", observed);
                    Assert.Equal("released", Field(observed, "custody"));
                    Assert.Equal("none", Field(observed, "adopted"));
                    Assert.Equal(0, launcher.Registrations);
                    Assert.Equal(0, launcher.Releases);

                    Assert.True(node.HasExited);
                }

                Assert.False(Directory.Exists(channel), "the released custody left its channel behind: " + channel);
                AccountedCleanupAfterCustody(provider, launcher);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Remove only the test-owned announcement.
        //◇   Because:    An unidentifiable driver must release its channel/pin and unblock disposal at lease end while
        //◇               retirement stays honestly owed.
        [Fact]
        public void ChromeProvider_ReleasesAnUnidentifiableCustodyAndDisposesItsDriver_WhenTheOneCleanupLeaseEnded()
        {
            var clock = new WitnessChannelClock(TimeSpan.FromMinutes(10));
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

                Assert.False(Directory.Exists(channel), "an unidentifiable custody kept its channel: " + channel);

                for (int pass = 0; pass < 3; pass++)
                    Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, clock.Cut(PassBudget), CancellationToken.None).Status);
                AccountedCleanupAfterCustody(provider, launcher);
            }
        }

        private static readonly TimeSpan LeasedPassBudget = TimeSpan.FromMilliseconds(300);

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Park the real setup read after announcement and work-cut lapse.
        //◇   Because:    The first admitted retirement must open its cleanup lease despite postponed inspection. Its
        //◇               expiry releases disposal without waiting for setup to quiesce.
        [Fact]
        public void ChromeProvider_OpensTheCustodyBoundAndStillDisposesItsDriver_WhenAnAdmittedRetirementFindsTheSetupActing()
        {
            var clock = new WitnessChannelClock(TimeSpan.FromMinutes(10), true);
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

                        ProviderCloseOutcome postponed = provider.Retire(null, null, clock.Cut(LeasedPassBudget), CancellationToken.None);
                        Assert.NotEqual(ProviderStatus.Done, postponed.Status);
                        Assert.Equal("setup-acting", Field(provider.ReadRetirementDiagnosis(), "resume"));
                        Assert.False(opening.Finished);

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
                        Assert.Equal(ProviderStatus.Failed, opening.Result());
                        Assert.Equal("provider-retired", openedCode);

                        for (int pass = 0; pass < 3; pass++)
                            Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, clock.Cut(PassBudget), CancellationToken.None).Status);
                        string owed = provider.ReadRetirementDiagnosis();
                        _output.WriteLine("setup-acting custody settled as " + owed);
                        Assert.Contains("exitObserved false", owed);
                        Assert.Equal("released", Field(owed, "custody"));
                        Assert.False(Directory.Exists(clock.Channel), "the released custody kept its channel: " + clock.Channel);

                        Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, clock.Cut(Budget)), CancellationToken.None).Status);
                        AccountedCleanupAfterCustody(provider, launcher);
                    }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("acting-setup assertion and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        //◆ Invariant:    These are the process variables a start stages for its driver; the subject keeps their names
        //◆               private, so this case names them itself.
        private const string NodeOptionsVariable = "NODE_OPTIONS";
        private const string WitnessVariable = "MEGA_PW_WITNESS";

        //◆ Scope:
        //◆   Covers:     The staged process environment observed from outside the start, at the one established moment
        //◆               after real submission, and the same start's actual driver adoption and page.
        //◆   Excludes:   What any concurrently spawned peer inherited, and every other interval.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the two variables against the values read before Open, not against absence.
        //◇   Because:    A host NODE_OPTIONS must survive the start, so absence would be the wrong oracle and an
        //◇               inherited value would hide a requirement still held through identification.
        [Fact]
        public void ChromeProvider_RestoresTheStagedAdmissionEnvironmentAtSubmission_AndStillIdentifiesItsRealDriver()
        {
            var clock = new WitnessChannelClock(TimeSpan.Zero, true, WitnessLatch.Announced);
            string foreign = null;
            try
            {
                ForeignChannel(announced: true, channel: out foreign);
                string priorOptions = Environment.GetEnvironmentVariable(NodeOptionsVariable);
                string priorWitness = Environment.GetEnvironmentVariable(WitnessVariable);
                using (var launcher = new JobLaunchedChrome())
                {
                    var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                    Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                    IProviderPage opened = null;
                    string openedCode = null;
                    var opening = new Background<ProviderStatus>(() =>
                    {
                        IProviderPage page;
                        ImmutableArray<ProcessRef> members;
                        string code;
                        ProviderDiagnostics diagnostics;
                        ProviderStatus answer = provider.Open(Terms(), Scope, Session, clock.Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics);
                        opened = page;
                        openedCode = code;
                        return answer;
                    });
                    Exception failure = null;
                    try
                    {
                        clock.Starter.AwaitEntered(() => "driver " + provider.ReadRetirementDiagnosis());
                        string identifying = provider.ReadRetirementDiagnosis();
                        _output.WriteLine("submitted start parked in identification as " + identifying);
                        string channel = clock.Channel;
                        Assert.NotNull(channel);
                        Assert.True(Directory.Exists(channel), "the submitted start kept no channel: " + channel);
                        Assert.NotEqual(foreign, channel);
                        Assert.True(Directory.Exists(foreign), "a channel this process never staged was removed: " + foreign);
                        using (Process node = Process.GetProcessById(AnnouncedPid(channel)))
                        {
                            Assert.NotEqual(IntPtr.Zero, node.Handle);
                            Assert.False(node.HasExited, "the announcing driver had already exited");
                        }
                        Assert.NotEqual("none", Field(identifying, "startingDriver"));
                        Assert.Equal("none", Field(identifying, "adopted"));

                        Assert.Equal(priorOptions, Environment.GetEnvironmentVariable(NodeOptionsVariable));
                        Assert.Equal(priorWitness, Environment.GetEnvironmentVariable(WitnessVariable));
                    }
                    catch (Exception primary) { failure = primary; }
                    finally
                    {
                        clock.Starter.Release();
                        try
                        {
                            Assert.Equal(ProviderStatus.Done, opening.Result());
                            Assert.Equal("opened", openedCode);
                            Assert.NotNull(opened);
                            string identified = provider.ReadRetirementDiagnosis();
                            _output.WriteLine("identified start settled as " + identified);
                            Assert.StartsWith("registered;", identified);
                            Assert.NotEqual("none", Field(identified, "adopted"));
                            Assert.Equal("released", Field(identified, "custody"));
                            Assert.Equal(1, launcher.Registrations);
                            Assert.True(launcher.DriverPinHeld);
                            Assert.False(Directory.Exists(clock.Channel), "the authenticated custody kept its channel: " + clock.Channel);

                            Assert.Equal(ProviderOperationStatus.Completed,
                                opened.Execute(CommandIntent.Navigate, GreetingPage(), null, clock.Cut(Budget), CancellationToken.None).Status);
                            Assert.Equal("hello", Actual(Read(opened, BrowserReadKind.TextContent, "#greeting")));

                            Assert.Equal(priorOptions, Environment.GetEnvironmentVariable(NodeOptionsVariable));
                            Assert.Equal(priorWitness, Environment.GetEnvironmentVariable(WitnessVariable));
                            RetiredWithAccountedCleanup(provider, launcher, clock);
                        }
                        catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("identified start assertion and retirement failed", failure, cleanup); }
                    }
                    if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                }
            }
            finally { RemoveForeignChannel(foreign); }
        }

        //◆ Scope:
        //◆   Covers:     One ended work cut read at the last admission point before submission, with this start's own
        //◆               absent driver task, custody, registration and stage.
        //◆   Excludes:   Any claim about a start that already submitted, and the browser's own launch answer.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     End the work cut at the staged channel, before any announcement can exist.
        //◇   Because:    That is the last moment the start can still refuse with no SDK driver of its own to own, so a
        //◇               submitted driver here would be an unowned process.
        [Fact]
        public void ChromeProvider_SubmitsNoDriverAndDrainsItsStage_WhenTheWorkCutLapsedBeforeSubmission()
        {
            var clock = new WitnessChannelClock(TimeSpan.FromMinutes(10), false, WitnessLatch.Staged);
            string priorOptions = Environment.GetEnvironmentVariable(NodeOptionsVariable);
            string priorWitness = Environment.GetEnvironmentVariable(WitnessVariable);
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
                ProviderDiagnostics diagnostics;
                Assert.Equal(ProviderStatus.Expired,
                    provider.Open(Terms(), Scope, Session, clock.Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
                Assert.Equal("driver-not-admitted:Expired", code);
                Assert.Null(page);

                string unsubmitted = provider.ReadRetirementDiagnosis();
                _output.WriteLine("lapsed start refused submission as " + unsubmitted);
                Assert.StartsWith("none;", unsubmitted);
                Assert.Equal("none", Field(unsubmitted, "startingDriver"));
                Assert.Equal("none", Field(unsubmitted, "custody"));
                Assert.Equal("none", Field(unsubmitted, "adopted"));
                Assert.Equal(0, launcher.Registrations);
                Assert.False(launcher.DriverPinHeld);

                string staged = clock.Channel;
                Assert.NotNull(staged);
                Assert.False(Directory.Exists(staged), "the unsubmitted start left its stage behind: " + staged);
                Assert.Equal(priorOptions, Environment.GetEnvironmentVariable(NodeOptionsVariable));
                Assert.Equal(priorWitness, Environment.GetEnvironmentVariable(WitnessVariable));

                RetiredWithAccountedCleanup(provider, launcher, clock);
            }
        }

        //◆ Scope:
        //◆   Covers:     The same last admission point read for a withdrawn token instead of elapsed time.
        //◆   Excludes:   Withdrawal at any other phase, and any already submitted start.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Withdraw the token while the start is parked at its own staged channel.
        //◇   Because:    Cancellation is owed at the same point as elapsed time, and the park establishes that the
        //◇               driver had not yet been submitted when the token was withdrawn.
        [Fact]
        public void ChromeProvider_SubmitsNoDriverAndDrainsItsStage_WhenItsTokenWasWithdrawnBeforeSubmission()
        {
            var clock = new WitnessChannelClock(TimeSpan.Zero, true, WitnessLatch.Staged);
            string foreign = null;
            try
            {
                ForeignChannel(announced: false, channel: out foreign);
                string priorOptions = Environment.GetEnvironmentVariable(NodeOptionsVariable);
                string priorWitness = Environment.GetEnvironmentVariable(WitnessVariable);
                using (var withdrawn = new CancellationTokenSource())
                using (var launcher = new JobLaunchedChrome())
                {
                    var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                    Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
                    IProviderPage opened = null;
                    string openedCode = null;
                    var opening = new Background<ProviderStatus>(() =>
                    {
                        IProviderPage page;
                        ImmutableArray<ProcessRef> members;
                        string code;
                        ProviderDiagnostics diagnostics;
                        ProviderStatus answer = provider.Open(Terms(), Scope, Session, clock.Cut(Budget), withdrawn.Token, out page, out members, out code, out diagnostics);
                        opened = page;
                        openedCode = code;
                        return answer;
                    });
                    Exception failure = null;
                    try
                    {
                        clock.Starter.AwaitEntered(() => "driver " + provider.ReadRetirementDiagnosis());
                        string staging = provider.ReadRetirementDiagnosis();
                        _output.WriteLine("start parked at its staged channel as " + staging);
                        string staged = clock.Channel;
                        Assert.NotNull(staged);
                        Assert.True(Directory.Exists(staged), "the park left no staged channel: " + staged);
                        Assert.NotEqual(foreign, staged);
                        Assert.True(Directory.Exists(foreign), "a channel this process never staged was removed: " + foreign);
                        Assert.False(File.Exists(Path.Combine(staged, "announce.json")), "this start had already submitted its driver");
                        Assert.Equal("none", Field(staging, "startingDriver"));
                        Assert.Equal("none", Field(staging, "custody"));
                        withdrawn.Cancel();
                    }
                    catch (Exception primary) { failure = primary; }
                    finally
                    {
                        clock.Starter.Release();
                        try
                        {
                            Assert.Equal(ProviderStatus.Unknown, opening.Result());
                            Assert.Equal("driver-not-admitted:Cancelled", openedCode);
                            Assert.Null(opened);
                            string unsubmitted = provider.ReadRetirementDiagnosis();
                            _output.WriteLine("withdrawn start settled as " + unsubmitted);
                            Assert.StartsWith("none;", unsubmitted);
                            Assert.Equal("none", Field(unsubmitted, "startingDriver"));
                            Assert.Equal("none", Field(unsubmitted, "custody"));
                            Assert.Equal("none", Field(unsubmitted, "adopted"));
                            Assert.Equal(0, launcher.Registrations);
                            Assert.False(Directory.Exists(clock.Channel), "the withdrawn start left its stage behind: " + clock.Channel);
                            Assert.Equal(priorOptions, Environment.GetEnvironmentVariable(NodeOptionsVariable));
                            Assert.Equal(priorWitness, Environment.GetEnvironmentVariable(WitnessVariable));
                            RetiredWithAccountedCleanup(provider, launcher, clock);
                        }
                        catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("withdrawn start assertion and retirement failed", failure, cleanup); }
                    }
                    if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                }
            }
            finally { RemoveForeignChannel(foreign); }
        }

        //◆ Scope:
        //◆   Covers:     One attached real page that already received and acknowledged a console event, hand-driven
        //◆               through each exact retirement order: the old forced order that tore the connection down
        //◆               before any join, and the joined order this owner now composes. Both end with the real
        //◆               owned-process stop and the scoped provider passes, and both require owned cleanup.
        //◆   Excludes:   Evidence policy, Record folding, any published row, and the caller choreography itself,
        //◆               which this case hand-drives rather than observes. A genuine browser loss keeps its own
        //◆               cases; neither arm establishes anything about loss attribution.
        //◆ Invariant:    The forced arm's Interrupted standing is the defect this seam replaces, kept as its own
        //◆               control. Its page standing is reported, not asserted, because the exact faulted close the
        //◆               banked receipt observed is one native observation rather than a law.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Receive and acknowledge one real console event before either order runs.
        //◇   Because:    A quiet session can reach the same aggregate through the separate unattached-prefix question,
        //◇               so only an already observed collection discriminates the close join itself.
        [Fact]
        public void ChromeProvider_InterruptsItsSessionDiagnostics_WhenTheOldForcedOrderToreDownBeforeAnyJoin() { RetirementOrder(false); }

        [Fact]
        public void ChromeProvider_KeepsItsObservedSessionDiagnostics_WhenTheJoinedOrderClosesItsPageBeforeTheProcessesStop() { RetirementOrder(true); }

        private void RetirementOrder(bool joined)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderOperationStatus.Completed,
                        page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None).Status);
                    Assert.Equal("hello", Actual(Read(page, BrowserReadKind.TextContent, "#greeting")));

                    SessionDiagnosticsReading received = null;
                    Assert.True(Within(() =>
                    {
                        received = provider.ReadSessionDiagnostics(0);
                        return received.Status == SessionDiagnosticsReadingStatus.Read && received.Events.Length != 0;
                    }), "the navigated console event never reached this session's observer");
                    Assert.Equal(DiagnosticsCollection.Observed, received.Collection);
                    long acknowledged = received.LastSequence;
                    SessionDiagnosticsReading drained = provider.ReadSessionDiagnostics(acknowledged);
                    Assert.Empty(drained.Events);
                    Assert.Equal(DiagnosticsCollection.Observed, drained.Collection);
                    Assert.Equal(0L, drained.Dropped);

                    //◆ Invariant:    No authored EndSession runs in either arm, and the joined arm authors no page
                    //◆               close either. These are retirement's own requests, hand-driven in the exact
                    //◆               order under test, and each zero-cut answer must be positively reached.
                    if (joined)
                    {
                        ProviderCloseOutcome requested = provider.CloseOwnPages(Cut(TimeSpan.Zero), CancellationToken.None);
                        _output.WriteLine("early close request answered " + requested.Status.ToString());
                        ProviderCloseOutcome stage = provider.JoinOwnPagesThenDetach(Cut(Budget), CancellationToken.None);
                        Assert.Equal(ProviderStatus.Done, stage.Status);
                    }
                    else
                    {
                        ProviderCloseOutcome stop = provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                        Assert.NotEqual(ProviderStatus.Done, stop.Status);
                        page.Unsubscribe(Cut(TimeSpan.Zero), CancellationToken.None);
                        Assert.NotEqual(ProviderStatus.Done, page.Close(Cut(TimeSpan.Zero), CancellationToken.None).Status);
                    }

                    RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                    Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                    Assert.False(settled.StillOwned.IsDefault);
                    Assert.Empty(settled.StillOwned);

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
                    string standing = provider.ReadRetirementDiagnosis();
                    _output.WriteLine((joined ? "joined" : "forced") + " order converged to " + retired.Status.ToString()
                        + " after " + passes.ToString(CultureInfo.InvariantCulture) + " passes; pages " + Field(standing, "pages"));
                    Assert.Equal(ProviderStatus.Done, retired.Status);
                    Assert.Equal(0, retired.CallbacksStillRunning);
                    if (joined)
                    {
                        Assert.Contains("close=RanToCompletion", Field(standing, "pages"));
                        Assert.Contains("contextClosed=true", Field(standing, "pages"));
                    }

                    SessionDiagnosticsReading afterRetirement = provider.ReadSessionDiagnostics(acknowledged);
                    _output.WriteLine("session diagnostics after the " + (joined ? "joined" : "forced") + " order: collection "
                        + afterRetirement.Collection.ToString()
                        + "; received " + afterRetirement.Received.ToString(CultureInfo.InvariantCulture)
                        + "; dropped " + afterRetirement.Dropped.ToString(CultureInfo.InvariantCulture)
                        + "; acting " + afterRetirement.CallbacksActing.ToString(CultureInfo.InvariantCulture));
                    Assert.True(afterRetirement.Retired);
                    Assert.Empty(afterRetirement.Events);
                    Assert.Equal(0L, afterRetirement.Dropped);
                    Assert.Equal(0, afterRetirement.CallbacksActing);
                    Assert.True(afterRetirement.Received >= 1, "the acknowledged console event was not folded into the retired totals");
                    Assert.Equal(joined ? DiagnosticsCollection.Observed : DiagnosticsCollection.Interrupted, afterRetirement.Collection);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { AccountedCleanupAfterCustody(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("retirement-order assertion and cleanup failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void AccountedCleanupAfterCustody(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            AccountOwnedProfiles(provider);
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
            while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
            Assert.Equal(0, launcher.ActiveProcesses());
        }

        //◆ Invariant:    Staged is the channel this process's own start has staged and not yet submitted, read from
        //◆               its own admission value. Announced is that same channel once its own driver announced this
        //◆               process as its parent.
        private enum WitnessLatch { Staged, Announced }

        private static readonly int OwnPid = Process.GetCurrentProcess().Id;

        //◆ Invariant:    Hand the caller this channel's path before the first write that can fail, so a refused
        //◆               creation or announcement still leaves the case holding what it must remove.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Create one channel of the same shape that this process did not stage.
        //◇   Because:    The latch must select by actual ownership rather than by shape or arrival order, and no case
        //◇               may remove a channel another owner is still using.
        private static void ForeignChannel(bool announced, out string channel)
        {
            channel = Path.Combine(Path.GetTempPath(), "mega-driver-witness-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(channel);
            if (announced)
                File.WriteAllText(Path.Combine(channel, "announce.json"),
                    "{\"pid\":" + OwnPid.ToString(CultureInfo.InvariantCulture)
                    + ",\"ppid\":0,\"execPath\":\"foreign\",\"secret\":\"foreign\"}");
        }

        private static void RemoveForeignChannel(string channel)
        {
            try { if (channel != null && Directory.Exists(channel)) Directory.Delete(channel, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        //◆ Invariant:    Offset the real clock once on the first latched reading of this case’s own new channel. Later
        //◆               readings advance normally. SDK timers and the subject watch are unchanged.
        private sealed class WitnessChannelClock : TimeProvider
        {
            private readonly string[] _baseline;
            private readonly long _offsetTicks;
            private readonly bool _holdStarter;
            private readonly WitnessLatch _at;
            private long _offset;
            private int _latched;
            private string _channel;

            internal WitnessChannelClock(TimeSpan lapse) : this(lapse, false, WitnessLatch.Announced)
            {
            }

            internal WitnessChannelClock(TimeSpan lapse, bool holdStarter) : this(lapse, holdStarter, WitnessLatch.Announced)
            {
            }

            //◆ Invariant:    holdStarter parks that one latching read, after the channel and offset are established.
            internal WitnessChannelClock(TimeSpan lapse, bool holdStarter, WitnessLatch at)
            {
                _baseline = Channels();
                _offsetTicks = (long)(lapse.TotalSeconds * TimeProvider.System.TimestampFrequency);
                _holdStarter = holdStarter;
                _at = at;
            }

            internal Hold Starter { get; } = new Hold();

            internal string Channel { get { return Volatile.Read(ref _channel); } }

            public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }

            public override long GetTimestamp()
            {
                Latch();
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

            private void Latch()
            {
                if (Volatile.Read(ref _latched) != 0) return;
                string admission = _at == WitnessLatch.Staged ? Environment.GetEnvironmentVariable(WitnessVariable) : null;
                if (_at == WitnessLatch.Staged && string.IsNullOrEmpty(admission)) return;
                string reached = null;
                foreach (string channel in Channels())
                {
                    if (Array.IndexOf(_baseline, channel) >= 0) continue;
                    if (!Ours(channel, admission)) continue;
                    reached = channel;
                }
                if (reached == null) return;
                if (Interlocked.Exchange(ref _latched, 1) != 0) return;
                Volatile.Write(ref _channel, reached);
                Interlocked.Add(ref _offset, _offsetTicks);
                if (_holdStarter) Starter.Enter(CancellationToken.None, false);
            }

            //◆ BoundInference:
            //◆   From:       Channel ownership
            //◆   Warrants:   Staged: this process's own current admission value names this exact channel, so its own
            //◆               start has staged it and has not yet submitted. Announced: the announcement in it records
            //◆               this process as the driver's parent, which the witness writes only after checking it.
            //◆               A channel of matching shape owned by anyone else satisfies neither test.
            //◆   LeavesOpen: Which start inside this process staged it, were two ever admitted at once.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Read the admission value and the announcement that already exist.
            //◇   Because:    Shape and arrival order cannot distinguish an unrelated channel, and no production hook,
            //◇               document format or shared temporary root may be added to tell them apart.
            private bool Ours(string channel, string admission)
            {
                if (_at == WitnessLatch.Staged) return admission.IndexOf(Path.GetFileName(channel), StringComparison.Ordinal) >= 0;
                string announced;
                try { announced = File.ReadAllText(Path.Combine(channel, "announce.json")); }
                catch (Exception) { return false; }
                return AnnouncedNumber(announced, "ppid") == OwnPid;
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
