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
        private readonly Queue<EvidenceAnswer> _later = new Queue<EvidenceAnswer>();
        internal readonly List<EvidenceReadCursor> Released = new List<EvidenceReadCursor>();
        internal Action OnRead { get; set; }
        internal void Then(params EvidenceAnswer[] answers) { foreach (EvidenceAnswer answer in answers) _later.Enqueue(answer); }

        internal ScriptedEvidenceRead(EvidenceAnswer answer) { Answer = answer; }

        internal EvidenceAnswer Answer { get; set; }
        internal IReadOnlyList<ReadEvidenceRequest> Requests { get { return _requests; } }
        internal IReadOnlyList<CancellationToken> Tokens { get { return _tokens; } }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            _tokens.Add(cancellation);
            if (request.Selection.Kind != EvidenceReadKind.Summary) throw new InvalidOperationException("handoff reads only inventory Summary");
            OnRead?.Invoke();
            EvidenceAnswer answer = Answer;
            if (_later.Count > 0) Answer = _later.Dequeue();
            return answer;
        }

        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { Released.Add(cursor); }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw Unreached(); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw Unreached(); }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw Unreached(); }
        public void ReleaseSourceRead(SourceReadCursor cursor) { throw Unreached(); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw Unreached(); }

        private static Exception Unreached() { return new InvalidOperationException("not part of the live-handoff unit's protocol"); }
    }
}
