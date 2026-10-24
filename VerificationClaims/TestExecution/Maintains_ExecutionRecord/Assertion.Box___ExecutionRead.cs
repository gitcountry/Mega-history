// ◆ Box cases for ExecutionRead through the public box factory over real storage: controlled box evidence with the
//   scripted write authority, not the M1 join.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionReadBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] one settled revision survives reconstruction; pins the record cannot satisfy answer
        //   Unavailable(ExpectedRecordMissing), never an invented or older record; an unknown binding is Absent.
        [Fact]
        public void ReadExecution_ReturnsSettledRevision_AfterReconstruction_AndHonoursPins()
        {
            ExecutionRecordOffer offer = _setup.Compose();
            ExecutionBinding binding = offer.Activation.BindInvocation("inv-1");
            Assert.Equal(ActivateStatus.Accepted, offer.Activation.Activate(ExecutionRecordSpecimen.Activation(_setup.Grant(binding, 2, GrantPurpose.Live), "inv-1", _setup.Cut()), CancellationToken.None).Status);
            IExecutionRead fresh = _setup.Compose().Read;
            ReadExecutionResult found = fresh.ReadExecution(new ReadExecutionRequest(binding, 1, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Found, found.Status);
            Assert.Equal(1, found.Snapshot.Revision);
            Assert.Empty(found.Snapshot.Commands);
            Assert.Null(found.Snapshot.Terminal);
            Assert.Null(found.Snapshot.RecordingClosure);
            ReadExecutionResult ahead = fresh.ReadExecution(new ReadExecutionRequest(binding, 2, "", _setup.Cut()), CancellationToken.None);
            Assert.Equal(ReadExecutionStatus.Unavailable, ahead.Status);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, ahead.Unavailable);
            Assert.Equal(ReadUnavailableReason.ExpectedRecordMissing, fresh.ReadExecution(new ReadExecutionRequest(binding, 1, "terminal-x", _setup.Cut()), CancellationToken.None).Unavailable);
            Assert.Equal(ReadExecutionStatus.Absent, fresh.ReadExecution(new ReadExecutionRequest(offer.Activation.BindInvocation("inv-2"), 0, "", _setup.Cut()), CancellationToken.None).Status);
        }
    }
}
