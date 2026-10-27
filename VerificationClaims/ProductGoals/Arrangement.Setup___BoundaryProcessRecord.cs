// ◆ Seeds a real durable execution and inventory through their public boxes for the shipping rows read.
//   Process identities are test data; no browser or process exit is performed.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.ProductGoals
{
    internal static class BoundaryProcessRecord
    {
        internal static ExecutionBinding Seed(ShippingRuntimeCommand command, DateTimeOffset birth)
        {
            var root = new StorageRoot(command.DataRoot);
            SingleExecutionWriterOffer writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(root, TimeProvider.System));
            ExecutionRecordOffer record = ExecutionRecordBox.Create(new ExecutionRecordOptions(root, TimeProvider.System), writer.WriteTail);
            ExecutionBinding binding = record.Activation.BindInvocation("boundary-process-identity");
            AcquireResult acquired = writer.Authority.Acquire(new AcquireRequest(binding, "boundary-record-seed", GrantPurpose.Live, Cut()), CancellationToken.None);
            Require(acquired.Status == AcquireStatus.Acquired, "authority acquisition: " + acquired.Status);
            EvidenceBytesOffer qualification = null;
            Exception primary = null;
            try
            {
                WriterGrant grant = acquired.Grant;
                var activation = new ActivateRequest(grant, "boundary-process-identity", new ExternalReferences("run", "test", "attempt"),
                    new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                    new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                    new DeadlineCoordinates(0, "seed-clock", TimeSpan.FromMinutes(20)), Time(1), Cut());
                ActivateResult accepted = record.Activation.Activate(activation, CancellationToken.None);
                Require(accepted.Status == ActivateStatus.Accepted, "activation: " + accepted.Status);
                qualification = EvidenceBytesBox.Create(new EvidenceBytesOptions(command.DataRoot, TimeProvider.System));
                EvidenceInventoryOffer evidence = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(root, TimeProvider.System),
                    record.Read, writer.WriteTail, qualification.Qualification);
                ProducerAnswer registered = evidence.Intake.RegisterProducer(new RegisterProducerRequest(grant,
                    new ProducerRef(binding.ExecutionId, "identity-producer", EvidenceSourceKind.ResourceSeries, 1), Cut()), CancellationToken.None);
                Require(registered.Status == ProducerStatus.Registered, "inventory registration: " + registered.Status);
                foreach (LifecycleFact fact in new[] {
                    Fact("member-a", LifecycleFactKind.Participant, new ParticipantIdentity(7001, birth, "BrowserMember")),
                    Fact("member-b", LifecycleFactKind.Participant, new ParticipantIdentity(7001, birth.AddTicks(1), "BrowserMember")),
                    Fact("loss:known", LifecycleFactKind.BoundaryObservation, new ParticipantIdentity(7001, birth.AddTicks(1), "BrowserMember")),
                    Fact("loss:unknown", LifecycleFactKind.BoundaryObservation, null) })
                {
                    LifecycleAnswer answer = record.History.RecordLifecycle(new LifecycleRequest(grant, fact, Cut()), CancellationToken.None);
                    Require(answer.Status == LifecycleStatus.Accepted, "lifecycle record: " + answer.Status);
                }
                return binding;
            }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                var cleanup = new List<Exception>();
                if (qualification != null)
                {
                    try
                    {
                        QualificationRetirement retired = qualification.Retirement.Retire(Cut(), CancellationToken.None);
                        Require(retired == QualificationRetirement.Retired, "inert qualification retirement: " + retired);
                    }
                    catch (Exception failure) { cleanup.Add(failure); }
                }
                try
                {
                    ReleaseResult released = writer.Authority.Release(new ReleaseRequest(acquired.Grant, Cut()), CancellationToken.None);
                    Require(released.Status == AuthorityReleaseStatus.Released, "authority release: " + released.Status);
                }
                catch (Exception failure) { cleanup.Add(failure); }
                if (cleanup.Count != 0)
                {
                    if (primary != null) cleanup.Insert(0, primary);
                    throw new AggregateException("boundary record setup cleanup failed", cleanup);
                }
            }
        }

        private static LifecycleFact Fact(string identity, LifecycleFactKind kind, ParticipantIdentity participant)
        {
            bool boundary = kind == LifecycleFactKind.BoundaryObservation;
            return new LifecycleFact(identity, kind, boundary ? BoundaryKind.Chrome : BoundaryKind.None,
                boundary ? BoundaryObservationKind.StopObserved : BoundaryObservationKind.None, ObservedEffect.None,
                TerminalDeliveryStanding.None, null, participant, null, Time(20), boundary ? Time(7) : null, null,
                OwnClosureScope.None, null, boundary ? new ObservedSession("session-1", 3) : null, null, 0);
        }

        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        private static ObservationTime Time(long tick)
        {
            return new ObservationTime("seed-clock", false, 0, tick, Disposition.Unavailable, new DateTimeOffset(),
                new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static void Require(bool established, string setting)
        {
            if (!established) throw new InvalidOperationException("boundary record precondition failed: " + setting);
        }
    }
}
