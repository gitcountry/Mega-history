// ◆ Cases for CommandSemantics: typed validity, verbatim authored preservation, the digest over the one consumed
//   value and the timeout set and reset rules. Pure; every expectation is written independently of the subject.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class CommandSemanticsUnitTest
    {
        [Fact]
        public void ReadSelection_IsExplicitAndTyped_AndChangesMeaningWithIdenticalRawFields()
        {
            var text = new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty);
            var value = new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty);
            AuthoredLine first = Selected(text, CommandIntent.VerifyProperty, ImmutableArray.Create("expected"));
            AuthoredLine second = Selected(value, CommandIntent.VerifyProperty, ImmutableArray.Create("expected"));
            Assert.True(CommandSemantics.IsWellFormed(first));
            Assert.True(CommandSemantics.IsWellFormed(second));
            Assert.Equal(first.OriginalFields.ToArray(), second.OriginalFields.ToArray());
            Assert.NotEqual(Digest(first).ProtectedInputDigest, Digest(second).ProtectedInputDigest);
            Assert.Same(text, Digest(first).ReadSelection);
            Assert.Same(value, Digest(second).ReadSelection);
            foreach (BrowserReadSelection invalid in new[] { null, BrowserReadSelection.None,
                new BrowserReadSelection((BrowserReadKind)99, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TextContent, "unused", null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, default(ImmutableArray<string>)),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) })
                Assert.False(CommandSemantics.IsWellFormed(Selected(invalid, CommandIntent.VerifyProperty, ImmutableArray.Create("expected"))));
            Assert.False(CommandSemantics.IsWellFormed(Selected(text, CommandIntent.VerifyProperty, ImmutableArray<string>.Empty)));
            Assert.False(CommandSemantics.IsWellFormed(Selected(text, CommandIntent.VerifyProperty, ImmutableArray.Create((string)null))));
            Assert.False(CommandSemantics.IsWellFormed(Selected(text, CommandIntent.Navigate, ImmutableArray<string>.Empty)));
            var row = new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Name", "Total"));
            var reverse = new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Total", "Name"));
            AuthoredLine table = Selected(row, CommandIntent.VerifyCollection, ImmutableArray.Create("a", "b"));
            Assert.True(CommandSemantics.IsWellFormed(table));
            Assert.NotEqual(Digest(table).ProtectedInputDigest, Digest(Selected(reverse, CommandIntent.VerifyCollection, ImmutableArray.Create("a", "b"))).ProtectedInputDigest);
            Assert.False(CommandSemantics.IsWellFormed(Selected(new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "different", row.Columns), CommandIntent.VerifyCollection, ImmutableArray.Create("a", "b"))));
            Assert.False(CommandSemantics.IsWellFormed(Selected(new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "", ImmutableArray.Create("Name", "Name")), CommandIntent.VerifyCollection, ImmutableArray.Create("a", "b"))));
        }

        private static AuthoredLine Selected(BrowserReadSelection selection, CommandIntent intent, ImmutableArray<string> expected)
        {
            return new AuthoredLine("id", 1, "same command", intent, WaitIntent.NotAWait, null, "#target", "same qualifier", expected, "g", "p", ImmutableArray.Create("same", "raw"), "", selection);
        }
        private static readonly CommandIntent[] NotWaits =
        {
            CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.Navigate, CommandIntent.ConfigureViewport,
            CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption, CommandIntent.VerifyProperty,
            CommandIntent.VerifyCollection,
        };

        // [Constraint] Each supported intent is well-formed only with its legal wait intent: WaitCondition with Neutral
        //   or Verification, every other intent with NotAWait; an undefined intent or wait value is refused.
        [Fact]
        public void IsWellFormed_AcceptsEachIntentOnlyWithItsLegalWaitIntent()
        {
            foreach (CommandIntent intent in NotWaits)
            {
                Assert.True(CommandSemantics.IsWellFormed(Line(intent, WaitIntent.NotAWait, null)), intent + " with NotAWait");
                Assert.False(CommandSemantics.IsWellFormed(Line(intent, WaitIntent.Neutral, null)), intent + " with Neutral");
                Assert.False(CommandSemantics.IsWellFormed(Line(intent, WaitIntent.Verification, null)), intent + " with Verification");
            }
            Assert.True(CommandSemantics.IsWellFormed(Line(CommandIntent.WaitCondition, WaitIntent.Neutral, null)));
            Assert.True(CommandSemantics.IsWellFormed(Line(CommandIntent.WaitCondition, WaitIntent.Verification, null)));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.WaitCondition, WaitIntent.NotAWait, null)));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.WaitCondition, (WaitIntent)7, null)));
            Assert.False(CommandSemantics.IsWellFormed(Line((CommandIntent)99, WaitIntent.NotAWait, null)));
        }

        // [Constraint] OperationTimeout belongs exactly to a set line, in whole non-negative milliseconds; a set or
        //   reset line consumes no other value. A setting outside the product range (0 ms, 90 s + 1 ms) is still
        //   well-formed: the range is decided at execution, not here.
        [Fact]
        public void IsWellFormed_TypesTheTimeoutSettingExactly_AndLeavesTheRangeToExecution()
        {
            Assert.True(CommandSemantics.IsWellFormed(Setting(TimeSpan.FromMilliseconds(1500))));
            Assert.True(CommandSemantics.IsWellFormed(Setting(TimeSpan.Zero)));
            Assert.True(CommandSemantics.IsWellFormed(Setting(TimeSpan.FromMilliseconds(90001))));
            Assert.True(CommandSemantics.IsWellFormed(Line(CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, "")));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, null, "")));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.Navigate, WaitIntent.NotAWait, TimeSpan.FromSeconds(1))));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, TimeSpan.FromSeconds(1), "")));
            Assert.False(CommandSemantics.IsWellFormed(Setting(TimeSpan.FromMilliseconds(-1))));
            Assert.False(CommandSemantics.IsWellFormed(Setting(TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond * 100 + 1))));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, TimeSpan.FromSeconds(1), "1000")));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, TimeSpan.FromSeconds(1), "", ImmutableArray.Create("x"))));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, "10000")));
            Assert.False(CommandSemantics.IsWellFormed(Line(CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, "", ImmutableArray.Create("x"))));
        }

        [Fact]
        public void IsWellFormed_RefusesAMissingLineOrMissingCollections()
        {
            Assert.False(CommandSemantics.IsWellFormed(null));
            Assert.False(CommandSemantics.IsWellFormed(new AuthoredLine("id", 1, null, CommandIntent.Navigate, WaitIntent.NotAWait, null, "t", "v", ImmutableArray<string>.Empty, "g", "p", ImmutableArray<string>.Empty, "", BrowserReadSelection.None)));
            Assert.False(CommandSemantics.IsWellFormed(new AuthoredLine("id", 1, "c", CommandIntent.Navigate, WaitIntent.NotAWait, null, "t", "v", default(ImmutableArray<string>), "g", "p", ImmutableArray<string>.Empty, "", BrowserReadSelection.None)));
            Assert.False(CommandSemantics.IsWellFormed(new AuthoredLine("id", 1, "c", CommandIntent.Navigate, WaitIntent.NotAWait, null, "t", "v", ImmutableArray<string>.Empty, "g", "p", default(ImmutableArray<string>), "", BrowserReadSelection.None)));
        }

        // [Constraint] The meaning keeps every authored field verbatim and takes the intent from the typed field only:
        //   a Command spelled like another operation never changes the intent.
        [Fact]
        public void Meaning_KeepsTheAuthoredFieldsVerbatim_AndReadsTheIntentOnlyFromTheTypedField()
        {
            ImmutableArray<string> fields = ImmutableArray.Create(" binding = #name ", "value=Bob");
            var line = new AuthoredLine("page|3|group", 3, "  Verify_Property ", CommandIntent.EnterText, WaitIntent.NotAWait, null, "#name", "Bob", ImmutableArray<string>.Empty, "Login group", "LoginPage", fields, "row-7", BrowserReadSelection.None);

            ProtectedCommandMeaning meaning = CommandSemantics.Meaning(line, "session-1", TimeSpan.FromSeconds(4), "set");

            Assert.Equal("page|3|group", meaning.AuthoredId);
            Assert.Equal(3, meaning.Row);
            Assert.Equal(CommandIntent.EnterText, meaning.Intent);
            Assert.Equal(WaitIntent.NotAWait, meaning.WaitIntent);
            Assert.Equal("  Verify_Property ", meaning.OriginalCommand);
            Assert.Equal("#name", meaning.OriginalTarget);
            Assert.Equal("Login group", meaning.Group);
            Assert.Equal("LoginPage", meaning.Page);
            Assert.Equal(fields, meaning.OriginalFields);
            Assert.Equal("row-7", meaning.CollectionRowKey);
            Assert.Equal("session-1", meaning.SessionId);
            Assert.Equal(TimeSpan.FromSeconds(4), meaning.EffectiveTimeout);
            Assert.Equal("set", meaning.TimeoutSource);
        }

        // [Constraint] The digest is ValueDigest over the consumed values in order (the value, then the expected
        //   values): order, null and empty stay distinct.
        [Fact]
        public void Meaning_DigestsTheConsumedValuesInOrder()
        {
            var columns = ImmutableArray.Create("First", "Second");
            var selection = new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "", columns);
            AuthoredLine a = new AuthoredLine("id", 1, "command", CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, "#target", "text", ImmutableArray.Create("a", "b"), "g", "p", ImmutableArray.Create("field"), "", selection);
            AuthoredLine b = new AuthoredLine("id", 1, "command", CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, "#target", "text", ImmutableArray.Create("b", "a"), "g", "p", ImmutableArray.Create("field"), "", selection);
            ProtectedCommandMeaning entered = Digest(a);
            ProtectedCommandMeaning reordered = Digest(b);
            ProtectedCommandMeaning nullValue = Digest(Line(CommandIntent.EnterText, WaitIntent.NotAWait, null, null, ImmutableArray<string>.Empty));
            ProtectedCommandMeaning emptyValue = Digest(Line(CommandIntent.EnterText, WaitIntent.NotAWait, null, "", ImmutableArray<string>.Empty));

            Assert.Equal(ValueDigest.Of(ImmutableArray.Create("browser-read/v1", "4", "Key", "", "2", "First", "Second", "text", "2", "a", "b")), entered.ProtectedInputDigest);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create("browser-read/v1", "4", "Key", "", "2", "First", "Second", "text", "2", "b", "a")), reordered.ProtectedInputDigest);
            Assert.NotEqual(entered.ProtectedInputDigest, reordered.ProtectedInputDigest);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create((string)null)), nullValue.ProtectedInputDigest);
            Assert.NotEqual(nullValue.ProtectedInputDigest, emptyValue.ProtectedInputDigest);
        }

        // [Constraint] A set line's one consumed value is the setting itself, as invariant whole milliseconds, so two
        //   settings never share a digest while their (empty) ProtectedValue is equal, and the same setting always
        //   gives the same digest whatever its original field text.
        [Fact]
        public void Meaning_OfASetLine_DigestsTheSettingItself()
        {
            ProtectedCommandMeaning fast = Digest(Setting(TimeSpan.FromMilliseconds(1500)));
            ProtectedCommandMeaning slow = Digest(Setting(TimeSpan.FromMilliseconds(1501)));
            ProtectedCommandMeaning sameAsFast = Digest(new AuthoredLine("id", 1, "set operation timeout", CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, TimeSpan.FromMilliseconds(1500), "", "", ImmutableArray<string>.Empty, "g", "p", ImmutableArray.Create("milliseconds=01500"), "", BrowserReadSelection.None));

            Assert.Equal(ValueDigest.Of(ImmutableArray.Create("1500")), fast.ProtectedInputDigest);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create("1501")), slow.ProtectedInputDigest);
            Assert.Equal(fast.ProtectedInputDigest, sameAsFast.ProtectedInputDigest);
            Assert.Equal(new[] { "1500" }, CommandSemantics.ConsumedValues(Setting(TimeSpan.FromMilliseconds(1500))).ToArray());
        }

        // [Constraint] An establish- or end-session line consumes no value payload: its consumed values are the empty
        //   sequence and its digest ValueDigest.Of([]) even when it carries a nonempty authored value and expected
        //   values, while the meaning keeps its command, target and fields verbatim (Root B/Page ruling).
        [Fact]
        public void Meaning_OfASessionLine_DigestsAnEmptyPayload_AndKeepsItsAuthoredTrace()
        {
            foreach (CommandIntent intent in new[] { CommandIntent.EstablishSession, CommandIntent.EndSession })
            {
                var line = new AuthoredLine("s-1", 4, "Login As | admin |", intent, WaitIntent.NotAWait, null, " https://site/Login ", "unused value", ImmutableArray.Create("unused expected"), "g", "p", ImmutableArray.Create("Login As", " admin "), "", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "", ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);

                ProtectedCommandMeaning meaning = Digest(line);

                Assert.Empty(CommandSemantics.ConsumedValues(line));
                Assert.Equal(ValueDigest.Of(ImmutableArray<string>.Empty), meaning.ProtectedInputDigest);
                Assert.NotEqual(ValueDigest.Of(ImmutableArray.Create("unused value", "unused expected")), meaning.ProtectedInputDigest);
                Assert.Same(line.Command, meaning.OriginalCommand);
                Assert.Equal(" https://site/Login ", meaning.OriginalTarget);
                Assert.Equal(new[] { "Login As", " admin " }, meaning.OriginalFields.ToArray());
            }
        }

        // [Constraint] Null is malformed for browser/session intents. Empty is valid for the real targetless end and
        //   viewport; required-target reads/actions/session start need an actual supplied target. Settings remain
        //   well-formed whatever their unused Target.
        [Fact]
        public void IsWellFormed_RefusesANullTarget_ForEveryTargetedIntent()
        {
            var targeted = new[]
            {
                CommandIntent.EstablishSession, CommandIntent.EndSession, CommandIntent.Navigate, CommandIntent.ConfigureViewport,
                CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption, CommandIntent.VerifyProperty,
                CommandIntent.VerifyCollection, CommandIntent.WaitCondition,
            };
            foreach (CommandIntent intent in targeted)
            {
                WaitIntent wait = intent == CommandIntent.WaitCondition ? WaitIntent.Neutral : WaitIntent.NotAWait;
                Assert.False(CommandSemantics.IsWellFormed(Targeted(intent, wait, null)), intent + " with a null target");
                bool targetless = intent == CommandIntent.EndSession || intent == CommandIntent.ConfigureViewport;
                Assert.Equal(targetless, CommandSemantics.IsWellFormed(Targeted(intent, wait, "")));
                Assert.True(CommandSemantics.IsWellFormed(Targeted(intent, wait, "#actual")), intent + " with an actual target");
            }
            Assert.True(CommandSemantics.IsWellFormed(new AuthoredLine("id", 1, "set", CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, TimeSpan.FromSeconds(1), null, "", ImmutableArray<string>.Empty, "g", "p", ImmutableArray.Create("set"), "", BrowserReadSelection.None)));
            Assert.True(CommandSemantics.IsWellFormed(new AuthoredLine("id", 1, "reset", CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, null, "", ImmutableArray<string>.Empty, "g", "p", ImmutableArray.Create("reset"), "", BrowserReadSelection.None)));
        }

        private static AuthoredLine Targeted(CommandIntent intent, WaitIntent wait, string target)
        {
            return new AuthoredLine("id", 1, "command", intent, wait, null, target, "value", intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection ? ImmutableArray.Create("expected") : ImmutableArray<string>.Empty, "g", "p", ImmutableArray.Create("field"), "", Selection(intent));
        }

        [Fact]
        public void RequestedTimeout_IsTheSetting_OrTheDefaultForAReset_AndNothingForOtherLines()
        {
            Assert.Equal(TimeSpan.FromMilliseconds(250), CommandSemantics.RequestedTimeout(Setting(TimeSpan.FromMilliseconds(250))));
            Assert.Equal(TimeSpan.FromMilliseconds(99), CommandSemantics.RequestedTimeout(Setting(TimeSpan.FromMilliseconds(99))));
            Assert.Equal(TimeSpan.FromSeconds(10), CommandSemantics.RequestedTimeout(Line(CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, "")));
            Assert.Null(CommandSemantics.RequestedTimeout(Line(CommandIntent.Navigate, WaitIntent.NotAWait, null)));
            Assert.Null(CommandSemantics.RequestedTimeout(Line(CommandIntent.WaitCondition, WaitIntent.Neutral, null)));
        }

        // [Constraint] 100 ms and 90 s are inclusive; the twins just outside are not.
        [Fact]
        public void InSettableRange_IncludesBothEnds_AndNothingOutside()
        {
            Assert.False(CommandSemantics.InSettableRange(TimeSpan.FromMilliseconds(99)));
            Assert.True(CommandSemantics.InSettableRange(TimeSpan.FromMilliseconds(100)));
            Assert.True(CommandSemantics.InSettableRange(TimeSpan.FromSeconds(90)));
            Assert.False(CommandSemantics.InSettableRange(TimeSpan.FromMilliseconds(90001)));
        }

        private static ProtectedCommandMeaning Digest(AuthoredLine line)
        {
            Assert.True(CommandSemantics.IsWellFormed(line));
            return CommandSemantics.Meaning(line, "s", TimeSpan.FromSeconds(10), "default");
        }

        private static AuthoredLine Setting(TimeSpan requested)
        {
            return new AuthoredLine("id", 1, "set operation timeout", CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, requested, "", "", ImmutableArray<string>.Empty, "g", "p", ImmutableArray.Create("milliseconds=" + ((long)requested.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture)), "", BrowserReadSelection.None);
        }

        private static AuthoredLine Line(CommandIntent intent, WaitIntent wait, TimeSpan? timeout)
        {
            return Line(intent, wait, timeout, "value");
        }

        private static AuthoredLine Line(CommandIntent intent, WaitIntent wait, TimeSpan? timeout, string value)
        {
            return Line(intent, wait, timeout, value, intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection ? ImmutableArray.Create("expected") : ImmutableArray<string>.Empty);
        }

        private static AuthoredLine Line(CommandIntent intent, WaitIntent wait, TimeSpan? timeout, string value, ImmutableArray<string> expected)
        {
            return new AuthoredLine("id", 1, "command", intent, wait, timeout, "#target", value, expected, "g", "p", ImmutableArray.Create("field"), "", Selection(intent));
        }

        private static BrowserReadSelection Selection(CommandIntent intent)
        {
            if (intent == CommandIntent.VerifyCollection) return new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "", ImmutableArray.Create("Column"));
            if (intent == CommandIntent.WaitCondition) return new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty);
            if (intent == CommandIntent.VerifyProperty) return new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty);
            return BrowserReadSelection.None;
        }
    }
}
