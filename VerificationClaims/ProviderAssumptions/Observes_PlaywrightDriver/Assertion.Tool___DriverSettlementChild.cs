//◆ Scope: Calibrate the settlement child's join of its own Job against one real member that child holds.
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ Scope:
    //◆   Covers:     The arm child's own-Job join: a real member it started is named and forbids reporting success,
    //◆               and that member's own release lets the same join read the list down to the child alone.
    //◆   Excludes:   The SDK, Chrome and every provider behaviour; this arm starts neither of them. It says nothing
    //◆               about any historical survivor on another machine.
    public sealed class DriverSettlementChildToolTest
    {
        private readonly ITestOutputHelper _output;

        public DriverSettlementChildToolTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Judge by Job membership and the arm's exit code, never by elapsed time.
        //◇   Because:    The duty is that a listed member refuses the arm's success, not that some wait was long
        //◇               enough. The member ends on the release its own arm writes, so this control's containment
        //◇               stays ordinary and unforced and the deliberate member is accounted for by its creator.
        [Fact]
        public void Run_NamesAHeldMemberOfItsOwnJob_RefusesSuccess_AndReadsItsJobSelfOnlyAfterThatMembersRelease()
        {
            SettlementRun run = DriverSettlementChild.Run(DriverSettlementChild.JoinRefusalArm);
            run.Check(() =>
            {
                _output.WriteLine(run.Describe());
                Assert.NotNull(run.Job);
                Assert.NotNull(run.Record);
                Assert.Null(run.Record.Read("premise"));
                Assert.Null(run.Record.Read("childFault"));
                Assert.True(run.Job.NormalCompletion, "the arm's own child did not complete normally inside its Job: " + run.Describe());
                Assert.False(run.Job.ForcedCleanup);
                Assert.True(run.Job.CleanupConfirmed);
                Assert.Equal(0, run.Job.LiveMembers);

                Assert.Equal(DriverSettlementChild.LingeringMemberExit, run.Job.ExitCode);
                Assert.Equal("true", run.Record.Read("memberAlive"));
                Assert.Equal("others-remain", run.Record.Read("heldJobJoin"));
                Assert.Equal(run.Record.Read("memberPid"), run.Record.Read("heldJobOthers"));
                Assert.Equal("true", run.Record.Read("memberExitObserved"));
                Assert.Equal("0", run.Record.Read("memberExitCode"));
                Assert.Equal("self-only", run.Record.Read("jobJoin"));
                Assert.Equal("1", run.Record.Read("jobMembers"));
            });
        }
    }
}
