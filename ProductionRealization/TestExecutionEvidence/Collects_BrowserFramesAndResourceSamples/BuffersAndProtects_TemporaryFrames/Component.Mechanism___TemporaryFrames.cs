// ◆ Temporary-disk frame files under <temporary root>/<execution id>; holds an Enforces_SingleExecutionWriter write
//   tail around each native call and reports every deletion outcome.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class TemporaryFrames : ITemporaryFrames
    {
        internal TemporaryFrames(string temporaryRoot, IExecutionWriteTail writeTail, TimeProvider time) { throw new NotImplementedException(); }
        public TemporaryOutcome Write(TemporaryTenure tenure, string frameId, ImmutableArray<byte> jpeg, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TemporaryRead Read(TemporaryTenure tenure, string frameId, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public TemporaryOutcome Delete(TemporaryTenure tenure, string frameId, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public DirectoryRemoval RemoveExecution(TemporaryTenure tenure, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
