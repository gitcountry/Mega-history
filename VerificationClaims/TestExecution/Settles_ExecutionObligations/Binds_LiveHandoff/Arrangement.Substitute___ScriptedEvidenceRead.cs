// ◆ Controlled inventory read for the live-handoff unit: answers one scripted ReadEvidence result and records each
//   request with its token; series, source and payload reads are never reached.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Binds_LiveHandoff
{
    internal sealed class ScriptedEvidenceRead : IEvidenceRead
    {
        private readonly List<ReadEvidenceRequest> _requests = new List<ReadEvidenceRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();

        internal ScriptedEvidenceRead(EvidenceAnswer answer) { Answer = answer; }

        internal EvidenceAnswer Answer { get; set; }
        internal IReadOnlyList<ReadEvidenceRequest> Requests { get { return _requests; } }
        internal IReadOnlyList<CancellationToken> Tokens { get { return _tokens; } }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            _tokens.Add(cancellation);
            return Answer;
        }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw Unreached(); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw Unreached(); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw Unreached(); }

        private static Exception Unreached() { return new InvalidOperationException("not part of the live-handoff unit's protocol"); }
    }
}
