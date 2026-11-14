//◆ Scope: Encode and decode the canonical payloads of preserved Record facts.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal static class RecordFactPayloads
    {
        //◆ Invariant:    The stream head keeps its reserved kind code. Commands row codes are their kind plus one.
        internal const int StreamHeadCode = 0;
        private const string FormatFamily = "mega-record-frames/v";
        internal const string FormatId = FormatFamily + "8";
        internal const string LatestRetainedFormatId = FormatFamily + "7";
        internal const string RetainedFormatId = FormatFamily + "6";
        internal const string PriorRetainedFormatId = FormatFamily + "5";
        internal const string EarlierRetainedFormatId = FormatFamily + "4";
        internal const string EarliestFormatId = FormatFamily + "3";
        internal const RecordFormat WriteFormat = RecordFormat.V8;
        //◆ Invariant:    Evidence and Commands use separate code bands.
        private const int EvidenceCodeBase = 1000;
        //◆ Invariant:    Session diagnostics requires its schema tag before Identity. The retained untagged shape is
        //◆               distinguishable from the current one.
        private const byte UnassignedSchemaTag = 2;

        //◇ CiteReliedOnFact:
        //◇   Source:     DateTime and DateTimeOffset platform bounds.
        //◇   Fact:       An invalid stored UTC coordinate or offset must fail before a value is constructed.
        private const long MaximumDateTicks = 3155378975999999999L;
        private const long MaximumOffsetTicks = 504000000000L;

        internal static ImmutableArray<byte> BuildStreamHead(ExecutionBinding binding, RecordStream stream)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                writer.Write(StreamHeadCode);
                Put(writer, FormatId);
                writer.Write((int)stream);
                Put(writer, binding.Root.Identity);
                Put(writer, binding.ExecutionId);
                Put(writer, binding.ActivationId);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static StreamHeadDecode DecodeStreamHead(ImmutableArray<byte> payload)
        {
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) bytes[i] = payload[i];
            try
            {
                using (var buffer = new MemoryStream(bytes, 0, bytes.Length, false))
                using (var reader = new BinaryReader(buffer, new UTF8Encoding(false, true), true))
                {
                    if (reader.ReadInt32() != StreamHeadCode) return NoStreamHead();
                    //◆ Invariant:    Refuse an unestablished head version before reading later fields.
                    string stated = TakeText(reader, bytes.Length);
                    RecordFormat? format = Established(stated);
                    if (!format.HasValue) return NoStreamHead(IsRecordVersion(stated));
                    var stream = (RecordStream)TakeCode(reader, 1);
                    string root = TakeText(reader, bytes.Length);
                    string executionId = TakeText(reader, bytes.Length);
                    string activationId = TakeText(reader, bytes.Length);
                    return new StreamHeadDecode(true, format.Value, stream, root, executionId, activationId);
                }
            }
            catch (InvalidDataException) { return NoStreamHead(); }
            catch (IOException) { return NoStreamHead(); }
        }

        //◆ Invariant:    Commands preamble carries kind, canonical key and its own proposed terminal. Key inspection
        //◆               does not decode the body.
        internal static ImmutableArray<byte> BuildActivation(ActivationSnapshot activation)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, CommandFactKind.Activation, "", null);
                PutActivation(writer, activation);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildCommand(CommandFactKind kind, CommandFact command,
            TerminalSnapshot terminal)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, kind, command.Admission.Reference.AdmissionId, terminal);
                PutFact(writer, command);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildRecordingClosed(RecordingClosure closure, TerminalSnapshot terminal)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, CommandFactKind.RecordingClosed, closure.Identity, terminal);
                PutClosure(writer, closure);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildLifecycle(LifecycleFact fact, TerminalSnapshot terminal)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, CommandFactKind.Lifecycle, fact.Identity, terminal);
                PutLifecycle(writer, fact);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildHandoff(HandoffFact handoff)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, CommandFactKind.Handoff, handoff.Identity, null);
                PutHandoff(writer, handoff);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        //◆ Invariant:    Evidence preamble carries banded kind and identity, without a terminal proposal.
        internal static ImmutableArray<byte> BuildFinalized(FinalizedFact finalized)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, CommandFactKind.Finalized, finalized.Identity, null);
                PutFinalized(writer, finalized);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        //◆ Invariant:    A publication report proposes no terminal.
        internal static ImmutableArray<byte> BuildPublication(PublicationFact publication)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutPreamble(writer, CommandFactKind.Publication, publication.Identity, null);
                PutPublication(writer, publication);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildSample(ResourceSample sample)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.ResourceSample, sample.TickId);
                PutSample(writer, sample);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        //◆ Invariant:    A Gap writes the shape its Evidence stream states.
        internal static ImmutableArray<byte> BuildGap(GapFact gap, RecordFormat format)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.Gap, gap.Identity);
                PutGap(writer, gap, format);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        //◆ Invariant:    Window encoding stops near the row limit and returns no payload when the frame set cannot fit.
        internal static ImmutableArray<byte> BuildWindow(WindowFact window, long rowBound)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.Window, window.WindowId);
                if (!PutWindow(writer, buffer, window, rowBound)) return default(ImmutableArray<byte>);
                writer.Flush();
                if (buffer.Length + RecordFraming.OverheadBytes > rowBound) return default(ImmutableArray<byte>);
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildProgress(JobProgress progress)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.JobProgress, ProgressIdentity(progress));
                PutProgress(writer, progress);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildArtifact(QualifiedArtifact artifact)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.QualifiedArtifact, artifact.ArtifactId);
                PutArtifact(writer, artifact);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildAbsence(InputAbsence absence)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.InputAbsence, absence.FrameId);
                PutAbsence(writer, absence);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildJob(VideoJob job)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.Job, job.JobId);
                PutJob(writer, job);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildStill(StillFact still)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.Still, still.StillId);
                PutStill(writer, still);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildSessionDiagnostics(UnassignedDiagnostics diagnostics)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.SessionDiagnostics, diagnostics.Identity);
                PutUnassigned(writer, diagnostics);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static ImmutableArray<byte> BuildCaptureClosed(CaptureClosure closure)
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, new UTF8Encoding(false, true), true))
            {
                PutEvidencePreamble(writer, EvidenceFactKind.CaptureClosed, closure.Identity);
                PutCaptureClosure(writer, closure);
                writer.Flush();
                bytes = buffer.ToArray();
            }
            return ImmutableArray.Create(bytes);
        }

        internal static EvidenceRowDecode DecodeEvidenceIdentity(ImmutableArray<byte> payload)
        {
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) bytes[i] = payload[i];
            try
            {
                using (var buffer = new MemoryStream(bytes, 0, bytes.Length, false))
                using (var reader = new BinaryReader(buffer, new UTF8Encoding(false, true), true))
                {
                    int code = reader.ReadInt32();
                    if (!WrittenEvidence(code)) return NoEvidenceRow();
                    string identity = TakeText(reader, bytes.Length);
                    if (identity == null) return NoEvidenceRow();
                    return new EvidenceRowDecode(true, (EvidenceFactKind)(code - EvidenceCodeBase - 1), identity);
                }
            }
            catch (InvalidDataException) { return NoEvidenceRow(); }
            catch (IOException) { return NoEvidenceRow(); }
        }

        //◆ Invariant:    An Evidence row must use its own supported code band and agree with its canonical payload key.
        internal static RecordedEvidenceDecode DecodeEvidence(ImmutableArray<byte> payload, long sequence,
            RecordFormat format)
        {
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) bytes[i] = payload[i];
            try
            {
                using (var buffer = new MemoryStream(bytes, 0, bytes.Length, false))
                using (var reader = new BinaryReader(buffer, new UTF8Encoding(false, true), true))
                {
                    int code = reader.ReadInt32();
                    int cap = bytes.Length;
                    if (!WrittenEvidence(code)) return new RecordedEvidenceDecode(false, null);
                    string stated = TakeText(reader, cap);
                    if (stated == null) return new RecordedEvidenceDecode(false, null);
                    var kind = (EvidenceFactKind)(code - EvidenceCodeBase - 1);
                    if (kind == EvidenceFactKind.JobProgress)
                    {
                        JobProgress progress = TakeProgress(reader, cap);
                        //◆ Invariant:    The job progress body must agree with its terminal or nonterminal frame key.
                        if (progress != null && !string.Equals(stated, ProgressIdentity(progress)))
                            return new RecordedEvidenceDecode(false, null);
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, progress, null, null));
                    }
                    if (kind == EvidenceFactKind.QualifiedArtifact)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, null, TakeArtifact(reader, cap), null));
                    if (kind == EvidenceFactKind.InputAbsence)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, null, null, TakeAbsence(reader, cap)));
                    if (kind == EvidenceFactKind.ResourceSample)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null,
                            TakeSample(reader, cap), null, null, null, null, null));
                    if (kind == EvidenceFactKind.Window)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null,
                            TakeWindow(reader, cap), null, null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.Still)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null,
                            TakeStill(reader, cap), null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.CaptureClosed)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind,
                            TakeCaptureClosure(reader, cap), null, null, null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.Job)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            TakeJob(reader, cap), null, null, null));
                    if (kind == EvidenceFactKind.SessionDiagnostics)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, null, null, null, TakeUnassigned(reader, cap)));
                    return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null,
                        TakeGap(reader, cap, format), null, null, null, null));
                }
            }
            catch (InvalidDataException) { return new RecordedEvidenceDecode(false, null); }
            catch (IOException) { return new RecordedEvidenceDecode(false, null); }
        }

        private static bool WrittenEvidence(int code)
        {
            return code == EvidenceCodeBase + (int)EvidenceFactKind.ResourceSample + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.Gap + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.Window + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.Still + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.CaptureClosed + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.Job + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.JobProgress + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.QualifiedArtifact + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.InputAbsence + 1
                || code == EvidenceCodeBase + (int)EvidenceFactKind.SessionDiagnostics + 1;
        }

        private static RecordedEvidenceDecode DecodedEvidence(RecordedEvidence fact)
        {
            if (fact.Kind == EvidenceFactKind.ResourceSample)
                return new RecordedEvidenceDecode(
                    fact.ResourceSample != null && fact.ResourceSample.TickId != null, fact);
            if (fact.Kind == EvidenceFactKind.Window)
                return new RecordedEvidenceDecode(fact.Window != null && fact.Window.WindowId != null, fact);
            if (fact.Kind == EvidenceFactKind.Still)
                return new RecordedEvidenceDecode(fact.Still != null && fact.Still.StillId != null, fact);
            if (fact.Kind == EvidenceFactKind.CaptureClosed)
                return new RecordedEvidenceDecode(
                    fact.CaptureClosed != null && fact.CaptureClosed.Identity != null, fact);
            if (fact.Kind == EvidenceFactKind.Job)
                return new RecordedEvidenceDecode(fact.Job != null && fact.Job.JobId != null, fact);
            if (fact.Kind == EvidenceFactKind.JobProgress)
                return new RecordedEvidenceDecode(
                    fact.JobProgress != null && fact.JobProgress.JobId != null, fact);
            if (fact.Kind == EvidenceFactKind.QualifiedArtifact)
                return new RecordedEvidenceDecode(fact.Artifact != null && fact.Artifact.ArtifactId != null, fact);
            if (fact.Kind == EvidenceFactKind.InputAbsence)
                return new RecordedEvidenceDecode(
                    fact.InputAbsence != null && fact.InputAbsence.FrameId != null, fact);
            if (fact.Kind == EvidenceFactKind.SessionDiagnostics)
                return new RecordedEvidenceDecode(
                    fact.SessionDiagnostics != null && fact.SessionDiagnostics.Identity != null, fact);
            return new RecordedEvidenceDecode(fact.Gap != null && fact.Gap.Identity != null, fact);
        }

        private static EvidenceRowDecode NoEvidenceRow()
        {
            return new EvidenceRowDecode(false, EvidenceFactKind.CaptureClosed, null);
        }

        private static void PutEvidencePreamble(BinaryWriter writer, EvidenceFactKind kind, string identity)
        {
            writer.Write(EvidenceCodeBase + (int)kind + 1);
            Put(writer, identity);
        }

        internal static RowIdentityDecode DecodeRowIdentity(ImmutableArray<byte> payload)
        {
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) bytes[i] = payload[i];
            try
            {
                using (var buffer = new MemoryStream(bytes, 0, bytes.Length, false))
                using (var reader = new BinaryReader(buffer, new UTF8Encoding(false, true), true))
                {
                    int code = reader.ReadInt32();
                    if (!Written(code)) return new RowIdentityDecode(false, CommandFactKind.Activation, null, null);
                    string identity = TakeText(reader, bytes.Length);
                    if (identity == null) return new RowIdentityDecode(false, CommandFactKind.Activation, null, null);
                    return new RowIdentityDecode(true, (CommandFactKind)(code - 1), identity,
                        TakeTerminal(reader, bytes.Length));
                }
            }
            catch (InvalidDataException) { return new RowIdentityDecode(false, CommandFactKind.Activation, null, null); }
            catch (IOException) { return new RowIdentityDecode(false, CommandFactKind.Activation, null, null); }
        }

        private static bool Written(int code)
        {
            return code == (int)CommandFactKind.Activation + 1 || code == (int)CommandFactKind.Admission + 1
                || code == (int)CommandFactKind.Issuance + 1 || code == (int)CommandFactKind.Result + 1
                || code == (int)CommandFactKind.Uncertainty + 1 || code == (int)CommandFactKind.Lifecycle + 1
                || code == (int)CommandFactKind.RecordingClosed + 1 || code == (int)CommandFactKind.Handoff + 1
                || code == (int)CommandFactKind.Finalized + 1 || code == (int)CommandFactKind.Publication + 1;
        }

        //◆ Invariant:    Command-keyed rows use AdmissionId and carry one CommandFact.
        internal static bool Commanded(CommandFactKind kind)
        {
            return kind == CommandFactKind.Admission || kind == CommandFactKind.Issuance
                || kind == CommandFactKind.Uncertainty || kind == CommandFactKind.Result;
        }

        private static void PutPreamble(BinaryWriter writer, CommandFactKind kind, string identity,
            TerminalSnapshot terminal)
        {
            writer.Write((int)kind + 1);
            Put(writer, identity);
            PutTerminal(writer, terminal);
        }

        //◆ Invariant:    A Commands row must use a supported row kind and preserve its exact sequence. A head payload
        //◆               is not a row.
        internal static RecordedCommandDecode DecodeCommand(ImmutableArray<byte> payload, long sequence,
            RecordFormat format)
        {
            byte[] bytes = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++) bytes[i] = payload[i];
            try
            {
                using (var buffer = new MemoryStream(bytes, 0, bytes.Length, false))
                using (var reader = new BinaryReader(buffer, new UTF8Encoding(false, true), true))
                {
                    int code = reader.ReadInt32();
                    int cap = bytes.Length;
                    if (!Written(code)) return new RecordedCommandDecode(false, null);
                    if (TakeText(reader, cap) == null) return new RecordedCommandDecode(false, null);
                    TerminalSnapshot terminal = TakeTerminal(reader, cap);
                    var kind = (CommandFactKind)(code - 1);
                    if (kind == CommandFactKind.Activation)
                        return Decoded(new RecordedCommand(sequence, kind, TakeActivation(buffer, reader, cap, format), null, null,
                            terminal, null, null, null, null, null));
                    if (kind == CommandFactKind.RecordingClosed)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal,
                            TakeClosure(reader, cap), null, null, null, null));
                    if (kind == CommandFactKind.Lifecycle)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, TakeLifecycle(reader, cap, format),
                            terminal, null, null, null, null, null));
                    if (kind == CommandFactKind.Handoff)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal, null,
                            TakeHandoff(reader, cap), null, null, null));
                    if (kind == CommandFactKind.Finalized)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal, null,
                            null, TakeFinalized(reader, cap), null, null));
                    if (kind == CommandFactKind.Publication)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal, null,
                            null, null, TakePublication(reader, cap), null));
                    return Decoded(new RecordedCommand(sequence, kind, null, TakeFact(reader, cap, format), null, terminal,
                        null, null, null, null, null));
                }
            }
            catch (InvalidDataException) { return new RecordedCommandDecode(false, null); }
            catch (IOException) { return new RecordedCommandDecode(false, null); }
        }

        //◆ Invariant:    Refuse decoded rows missing the members their own kind requires.
        private static RecordedCommandDecode Decoded(RecordedCommand fact)
        {
            if (fact.Kind == CommandFactKind.Activation)
                return new RecordedCommandDecode(fact.Activation != null, fact);
            if (fact.Kind == CommandFactKind.RecordingClosed)
                return new RecordedCommandDecode(
                    fact.RecordingClosed != null && fact.RecordingClosed.Identity != null, fact);
            if (fact.Kind == CommandFactKind.Lifecycle)
                return new RecordedCommandDecode(fact.Lifecycle != null && fact.Lifecycle.Identity != null, fact);
            if (fact.Kind == CommandFactKind.Handoff)
                return new RecordedCommandDecode(fact.Handoff != null && fact.Handoff.Identity != null, fact);
            //◆ Precondition: Finalized requires its terminal basis. Evidence remains optional for an execution that
            //◆               bound no such source.
            if (fact.Kind == CommandFactKind.Finalized)
                return new RecordedCommandDecode(fact.Finalized != null && fact.Finalized.Identity != null
                    && fact.Finalized.Terminal != null, fact);
            //◆ Precondition: A publication row requires the Commands extent it names. Null Evidence is lawful when the
            //◆               finalized pair bound none.
            if (fact.Kind == CommandFactKind.Publication)
                return new RecordedCommandDecode(fact.Publication != null && fact.Publication.Identity != null
                    && fact.Publication.Commands != null, fact);
            bool admitted = fact.Command != null && fact.Command.Admission != null
                && fact.Command.Admission.Reference != null
                && fact.Command.Admission.Reference.AdmissionId != null;
            if (!admitted) return new RecordedCommandDecode(false, fact);
            if (fact.Kind == CommandFactKind.Admission) return new RecordedCommandDecode(true, fact);
            //◆ Precondition: An issuance row requires its issuance and attempt identity.
            if (fact.Kind == CommandFactKind.Result || fact.Kind == CommandFactKind.Uncertainty)
                return new RecordedCommandDecode(true, fact);
            return new RecordedCommandDecode(
                fact.Command.Issuance != null && fact.Command.Issuance.AttemptId != null, fact);
        }

        private static RecordFormat? Established(string stated)
        {
            if (string.Equals(stated, FormatId, StringComparison.Ordinal)) return RecordFormat.V8;
            if (string.Equals(stated, LatestRetainedFormatId, StringComparison.Ordinal)) return RecordFormat.V7;
            if (string.Equals(stated, RetainedFormatId, StringComparison.Ordinal)) return RecordFormat.V6;
            if (string.Equals(stated, PriorRetainedFormatId, StringComparison.Ordinal)) return RecordFormat.V5;
            if (string.Equals(stated, EarlierRetainedFormatId, StringComparison.Ordinal)) return RecordFormat.V4;
            if (string.Equals(stated, EarliestFormatId, StringComparison.Ordinal)) return RecordFormat.V3;
            return null;
        }

        private static bool IsRecordVersion(string format)
        {
            if (format == null || !format.StartsWith(FormatFamily, StringComparison.Ordinal)
                || format.Length <= FormatFamily.Length || format.Length > FormatFamily.Length + 9) return false;
            for (int i = FormatFamily.Length; i < format.Length; i++)
                if (format[i] < '0' || format[i] > '9') return false;
            return true;
        }

        private static StreamHeadDecode NoStreamHead(bool unsupportedFormat = false)
        {
            return new StreamHeadDecode(false, WriteFormat, RecordStream.Commands, null, null, null,
                unsupportedFormat);
        }

        private static void Put(BinaryWriter writer, string text)
        {
            writer.Write(text != null);
            if (text == null) return;
            writer.Write(text.Length);
            for (int i = 0; i < text.Length; i++) writer.Write((ushort)text[i]);
        }

        //◆ Invariant:    Length-framed raw UTF-16 preserves null, empty and unpaired surrogates without transcoding.
        private static string TakeText(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            int length = TakeCount(reader, cap);
            char[] units = new char[length];
            for (int i = 0; i < length; i++) units[i] = (char)reader.ReadUInt16();
            return new string(units);
        }

        //◆ Invariant:    A declared element count beyond the payload byte cap is damage before allocation.
        private static int TakeCount(BinaryReader reader, int cap)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > cap) throw new InvalidDataException("A framed count exceeds its payload.");
            return count;
        }

        private static int TakeCode(BinaryReader reader, int maximum)
        {
            int code = reader.ReadInt32();
            if (code < 0 || code > maximum) throw new InvalidDataException("A framed code is outside its set.");
            return code;
        }

        private static void PutTexts(BinaryWriter writer, ImmutableArray<string> values)
        {
            if (values.IsDefault) { writer.Write(-1); return; }
            writer.Write(values.Length);
            for (int i = 0; i < values.Length; i++) Put(writer, values[i]);
        }

        private static ImmutableArray<string> TakeTexts(BinaryReader reader, int cap)
        {
            int count = reader.ReadInt32();
            if (count == -1) return default(ImmutableArray<string>);
            if (count < 0 || count > cap) throw new InvalidDataException("A framed count exceeds its payload.");
            string[] values = new string[count];
            for (int i = 0; i < count; i++) values[i] = TakeText(reader, cap);
            return ImmutableArray.Create(values);
        }

        private static void PutSpan(BinaryWriter writer, TimeSpan value) { writer.Write(value.Ticks); }

        private static void PutSpan(BinaryWriter writer, TimeSpan? value)
        {
            writer.Write(value.HasValue);
            if (value.HasValue) writer.Write(value.Value.Ticks);
        }

        private static TimeSpan? TakeOptionalSpan(BinaryReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            return new TimeSpan(reader.ReadInt64());
        }

        private static void PutMoment(BinaryWriter writer, DateTimeOffset value)
        {
            writer.Write(value.Ticks);
            writer.Write(value.Offset.Ticks);
        }

        //◆ Precondition: Reject an unrepresentable time and offset pair before constructing it.
        private static DateTimeOffset TakeMoment(BinaryReader reader)
        {
            long ticks = reader.ReadInt64();
            long offsetTicks = reader.ReadInt64();
            bool legal = offsetTicks % TimeSpan.TicksPerMinute == 0
                && offsetTicks >= -MaximumOffsetTicks && offsetTicks <= MaximumOffsetTicks
                && ticks >= 0 && ticks <= MaximumDateTicks
                && ticks - offsetTicks >= 0 && ticks - offsetTicks <= MaximumDateTicks;
            if (!legal) throw new InvalidDataException("A framed moment is outside the representable range.");
            return new DateTimeOffset(ticks, new TimeSpan(offsetTicks));
        }

        private static void PutTime(BinaryWriter writer, ObservationTime value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.ClockDomain);
            writer.Write(value.SourceKnown);
            writer.Write(value.SourceTick);
            writer.Write(value.ReceiptTick);
            writer.Write((int)value.UtcDisposition);
            PutMoment(writer, value.UtcBefore);
            PutMoment(writer, value.UtcAfter);
            writer.Write((int)value.Shape);
            PutSpan(writer, value.Precision);
        }

        private static ObservationTime TakeTime(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string clockDomain = TakeText(reader, cap);
            bool sourceKnown = reader.ReadBoolean();
            long sourceTick = reader.ReadInt64();
            long receiptTick = reader.ReadInt64();
            var utcDisposition = (Disposition)TakeCode(reader, 2);
            DateTimeOffset before = TakeMoment(reader);
            DateTimeOffset after = TakeMoment(reader);
            var shape = (TimeShape)TakeCode(reader, 1);
            return new ObservationTime(clockDomain, sourceKnown, sourceTick, receiptTick, utcDisposition, before,
                after, shape, new TimeSpan(reader.ReadInt64()));
        }

        private static void PutParticipant(BinaryWriter writer, ParticipantIdentity value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.Pid);
            PutMoment(writer, value.StartTime);
            Put(writer, value.Role);
        }

        private static ParticipantIdentity TakeParticipant(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            int pid = reader.ReadInt32();
            DateTimeOffset startTime = TakeMoment(reader);
            return new ParticipantIdentity(pid, startTime, TakeText(reader, cap));
        }

        private static void PutSession(BinaryWriter writer, ObservedSession value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.SessionId);
            writer.Write(value.Occurrence);
        }

        private static ObservedSession TakeSession(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string sessionId = TakeText(reader, cap);
            return new ObservedSession(sessionId, reader.ReadInt32());
        }

        private static void PutBinding(BinaryWriter writer, ExecutionBinding value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.Root != null);
            if (value.Root != null) Put(writer, value.Root.Identity);
            Put(writer, value.ExecutionId);
            Put(writer, value.ActivationId);
        }

        private static ExecutionBinding TakeBinding(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            StorageRoot root = reader.ReadBoolean() ? new StorageRoot(TakeText(reader, cap)) : null;
            string executionId = TakeText(reader, cap);
            return new ExecutionBinding(root, executionId, TakeText(reader, cap));
        }

        //◆ Invariant:    New authored command payloads use the current format. A retained stream cannot accept a field
        //◆               or code absent from its stated layout.
        private static void PutSelection(BinaryWriter writer, BrowserReadSelection value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write((int)value.Kind);
            Put(writer, value.KeyColumn);
            Put(writer, value.RowKey);
            PutTexts(writer, value.Columns);
            Put(writer, value.AttributeName);
            //◆ Invariant:    Only table rows carry the key element text.
            if (value.Kind == BrowserReadKind.TableRow) Put(writer, value.KeyElement);
            else if (value.KeyElement != null)
                throw new InvalidDataException("A recorded key element names no table row.");
            //◆ Invariant:    Only text probes carry the two probe texts.
            if (!Probe(value.Kind)) return;
            if (value.ProbeValue == null || value.ProbeText == null)
                throw new InvalidDataException("A recorded text probe states only one side.");
            Put(writer, value.ProbeValue);
            Put(writer, value.ProbeText);
        }

        //◆ Invariant:    Read selection is decoded by the stated version. V3 and V4 carry no AttributeName. V5 adds
        //◆               Attribute and its name. V6 and later add probe texts and the widened kind range. V8 adds
        //◆               the disabled-state code and a table row's key element.
        private static BrowserReadSelection TakeSelection(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            var kind = (BrowserReadKind)TakeCode(reader, format == RecordFormat.V3 || format == RecordFormat.V4
                ? (int)BrowserReadKind.TableRow
                : format == RecordFormat.V5 ? (int)BrowserReadKind.ChildElementCount
                : format == RecordFormat.V8 ? (int)BrowserReadKind.DisabledState
                : (int)BrowserReadKind.SelectorMatchCount);
            string keyColumn = TakeText(reader, cap);
            string rowKey = TakeText(reader, cap);
            ImmutableArray<string> columns = TakeTexts(reader, cap);
            string attributeName = format == RecordFormat.V3 || format == RecordFormat.V4
                ? null : TakeText(reader, cap);
            string keyElement = format == RecordFormat.V8 && kind == BrowserReadKind.TableRow
                ? TakeText(reader, cap) : null;
            if (format == RecordFormat.V3 || format == RecordFormat.V4 || format == RecordFormat.V5 || !Probe(kind))
                return new BrowserReadSelection(kind, keyColumn, rowKey, columns, attributeName,
                    keyElement: keyElement);
            //◆ Precondition: A decoded text probe needs both sides of its predicate.
            string probeValue = TakeText(reader, cap);
            string probeText = TakeText(reader, cap);
            if (probeValue == null || probeText == null)
                throw new InvalidDataException("A framed text probe states only one side.");
            return new BrowserReadSelection(kind, keyColumn, rowKey, columns, attributeName, probeValue,
                probeText);
        }

        private static bool Probe(BrowserReadKind kind)
        {
            return kind == BrowserReadKind.TextProbeFull || kind == BrowserReadKind.TextProbePartial;
        }

        private static void PutMeaning(BinaryWriter writer, ProtectedCommandMeaning value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.AuthoredId);
            writer.Write(value.Row);
            writer.Write((int)value.Intent);
            Put(writer, value.OriginalCommand);
            Put(writer, value.OriginalTarget);
            Put(writer, value.Group);
            Put(writer, value.SessionId);
            Put(writer, value.ProtectedInputDigest);
            writer.Write((int)value.WaitIntent);
            Put(writer, value.Page);
            PutTexts(writer, value.OriginalFields);
            Put(writer, value.CollectionRowKey);
            PutSpan(writer, value.EffectiveTimeout);
            Put(writer, value.TimeoutSource);
            PutSelection(writer, value.ReadSelection);
            writer.Write(value.SingleObservation);
            writer.Write((int)value.Match);
            writer.Write(value.Negated);
            PutPatternFlags(writer, value.ExpectedPatternFlags);
            PutDeclaredRequest(writer, value.Intent, value.ExpectedRequest);
        }

        //◆ Invariant:    Only an activation carries the declared-request presence byte and, when present, method,
        //◆               origin, path, status and close ticks. A declaration on any other intent is refused.
        private static void PutDeclaredRequest(BinaryWriter writer, CommandIntent intent, ExpectedRequest value)
        {
            if (intent != CommandIntent.ActivateTarget)
            {
                if (value != null)
                    throw new InvalidDataException("A recorded request declaration rides no activation.");
                return;
            }
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Method);
            Put(writer, value.Origin);
            Put(writer, value.Path);
            writer.Write(value.Status);
            PutSpan(writer, value.CloseAfter);
        }

        //◆ Invariant:    Read the presence byte only after a V8 activation; field validity stays with the rules owner.
        private static ExpectedRequest TakeDeclaredRequest(BinaryReader reader, int cap, CommandIntent intent)
        {
            if (intent != CommandIntent.ActivateTarget || !TakeFlag(reader)) return null;
            string method = TakeText(reader, cap);
            string origin = TakeText(reader, cap);
            string path = TakeText(reader, cap);
            int status = reader.ReadInt32();
            return new ExpectedRequest(method, origin, path, status, new TimeSpan(reader.ReadInt64()));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the optional pattern vector its own presence byte and length.
        //◇   Because:    The recorded raw cells include fields besides expected values, so they cannot supply the
        //◇               vector length. One canonical byte represents each flag.
        private static void PutPatternFlags(BinaryWriter writer, ImmutableArray<bool> flags)
        {
            if (flags.IsDefault) { writer.Write(false); return; }
            if (flags.Length == 0)
                throw new InvalidDataException("A recorded pattern vector states no position at all.");
            writer.Write(true);
            writer.Write(flags.Length);
            for (int at = 0; at < flags.Length; at++) writer.Write(flags[at]);
        }

        //◆ Invariant:    The vector's length is independently bounded. Malformed framing is rejected, while well-framed
        //◆               values retain the rule owner's separate validation.
        private static ImmutableArray<bool> TakePatternFlags(BinaryReader reader, int cap)
        {
            if (!TakeFlag(reader)) return default(ImmutableArray<bool>);
            int count = reader.ReadInt32();
            if (count <= 0 || count > cap)
                throw new InvalidDataException("A framed pattern vector states an impossible length.");
            bool[] flags = new bool[count];
            for (int at = 0; at < count; at++) flags[at] = TakeFlag(reader);
            return ImmutableArray.Create(flags);
        }

        //◆ Invariant:    A pattern flag or its presence byte is canonical only at zero or one. A nonzero byte is not
        //◆               automatically true.
        private static bool TakeFlag(BinaryReader reader)
        {
            byte value = reader.ReadByte();
            if (value > 1) throw new InvalidDataException("A framed flag byte is neither false nor true.");
            return value == 1;
        }

        //◆ Invariant:    V3 and V4 accept intents through WaitCondition and derive the old comparison defaults. V5
        //◆               reaches SetVerificationPoint, V6 and V7 reach ReplaceText, and V8 reaches CheckHttpStatus. V7
        //◆               and V8 read a pattern vector. V8 reads an activation's declared-request presence byte.
        private static ProtectedCommandMeaning TakeMeaning(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            string authoredId = TakeText(reader, cap);
            int row = reader.ReadInt32();
            var intent = (CommandIntent)TakeCode(reader, format == RecordFormat.V3 || format == RecordFormat.V4
                ? (int)CommandIntent.WaitCondition : format == RecordFormat.V5 ? (int)CommandIntent.SetVerificationPoint
                : format == RecordFormat.V8 ? (int)CommandIntent.CheckHttpStatus : (int)CommandIntent.ReplaceText);
            string originalCommand = TakeText(reader, cap);
            string originalTarget = TakeText(reader, cap);
            string group = TakeText(reader, cap);
            string sessionId = TakeText(reader, cap);
            string protectedInputDigest = TakeText(reader, cap);
            var waitIntent = (WaitIntent)TakeCode(reader, 2);
            string page = TakeText(reader, cap);
            ImmutableArray<string> originalFields = TakeTexts(reader, cap);
            string collectionRowKey = TakeText(reader, cap);
            var effectiveTimeout = new TimeSpan(reader.ReadInt64());
            string timeoutSource = TakeText(reader, cap);
            BrowserReadSelection selection = TakeSelection(reader, cap, format);
            if (format == RecordFormat.V3 || format == RecordFormat.V4)
                return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group,
                    sessionId, protectedInputDigest, waitIntent, page, originalFields, collectionRowKey,
                    effectiveTimeout, timeoutSource, selection);
            bool singleObservation = reader.ReadBoolean();
            var match = (MatchRule)TakeCode(reader, (int)MatchRule.EqualsAsciiIgnoreCase);
            bool negated = reader.ReadBoolean();
            //◆ Invariant:    V6 and earlier read as all-literal from their own layout. A newer field cannot be sought
            //◆               in older bytes.
            ImmutableArray<bool> patternFlags = format == RecordFormat.V5 || format == RecordFormat.V6
                ? default(ImmutableArray<bool>) : TakePatternFlags(reader, cap);
            ExpectedRequest declared = format == RecordFormat.V8 ? TakeDeclaredRequest(reader, cap, intent) : null;
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group,
                sessionId, protectedInputDigest, waitIntent, page, originalFields, collectionRowKey, effectiveTimeout,
                timeoutSource, selection, singleObservation, match, negated, patternFlags, declared);
        }

        private static void PutReference(BinaryWriter writer, CommandReference value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.ExecutionId);
            Put(writer, value.AdmissionId);
            writer.Write(value.Sequence);
        }

        private static CommandReference TakeReference(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string executionId = TakeText(reader, cap);
            string admissionId = TakeText(reader, cap);
            return new CommandReference(executionId, admissionId, reader.ReadInt64());
        }

        private static void PutAdmission(BinaryWriter writer, CommandAdmission value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutReference(writer, value.Reference);
            PutMeaning(writer, value.Meaning);
            writer.Write((int)value.Classification);
            PutTime(writer, value.Started);
            writer.Write(value.Revision);
        }

        private static CommandAdmission TakeAdmission(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            CommandReference reference = TakeReference(reader, cap);
            ProtectedCommandMeaning meaning = TakeMeaning(reader, cap, format);
            var classification = (EffectiveClassification)TakeCode(reader, 2);
            ObservationTime started = TakeTime(reader, cap);
            return new CommandAdmission(reference, meaning, classification, started, reader.ReadInt64());
        }

        private static void PutIssuance(BinaryWriter writer, EffectIssuance value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.AttemptId);
            writer.Write((int)value.Reason);
            Put(writer, value.Justification);
            writer.Write(value.IssuedRevision);
        }

        private static EffectIssuance TakeIssuance(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string attemptId = TakeText(reader, cap);
            var reason = (EffectReason)TakeCode(reader, 2);
            string justification = TakeText(reader, cap);
            return new EffectIssuance(attemptId, reason, justification, reader.ReadInt64());
        }

        private static void PutCell(BinaryWriter writer, ComparisonCell value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.Row);
            Put(writer, value.Column);
            Put(writer, value.ProtectedExpected);
            writer.Write((int)value.Observation);
            Put(writer, value.ProtectedObserved);
            Put(writer, value.Matcher);
            writer.Write(value.Matched);
        }

        private static ComparisonCell TakeCell(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            int row = reader.ReadInt32();
            string column = TakeText(reader, cap);
            string expected = TakeText(reader, cap);
            var observation = (Disposition)TakeCode(reader, 2);
            string observed = TakeText(reader, cap);
            string matcher = TakeText(reader, cap);
            return new ComparisonCell(row, column, expected, observation, observed, matcher, reader.ReadBoolean());
        }

        private static void PutDetail(BinaryWriter writer, CommandDetail value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            Put(writer, value.ParentIdentity);
            Put(writer, value.Stage);
            writer.Write((int)value.Observation);
            PutTime(writer, value.Observed);
            if (value.Cells.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Cells.Length);
                for (int i = 0; i < value.Cells.Length; i++) PutCell(writer, value.Cells[i]);
            }
        }

        private static CommandDetail TakeDetail(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            string parentIdentity = TakeText(reader, cap);
            string stage = TakeText(reader, cap);
            var observation = (Disposition)TakeCode(reader, 2);
            ObservationTime observed = TakeTime(reader, cap);
            int count = reader.ReadInt32();
            if (count == -1)
                return new CommandDetail(identity, parentIdentity, stage, observation, observed,
                    default(ImmutableArray<ComparisonCell>));
            if (count < 0 || count > cap) throw new InvalidDataException("A framed count exceeds its payload.");
            ComparisonCell[] cells = new ComparisonCell[count];
            for (int i = 0; i < count; i++) cells[i] = TakeCell(reader, cap);
            return new CommandDetail(identity, parentIdentity, stage, observation, observed,
                ImmutableArray.Create(cells));
        }

        private static void PutDiagnostic(BinaryWriter writer, ResultDiagnostic value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Kind);
            Put(writer, value.Message);
            writer.Write(value.OmittedBytes);
            PutTime(writer, value.Observed);
        }

        private static ResultDiagnostic TakeDiagnostic(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string kind = TakeText(reader, cap);
            string message = TakeText(reader, cap);
            int omittedBytes = reader.ReadInt32();
            return new ResultDiagnostic(kind, message, omittedBytes, TakeTime(reader, cap));
        }

        private static void PutPoll(BinaryWriter writer, ResultPoll value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.Index);
            writer.Write(value.Satisfied);
            PutTime(writer, value.Observed);
        }

        private static ResultPoll TakePoll(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            int index = reader.ReadInt32();
            bool satisfied = reader.ReadBoolean();
            return new ResultPoll(index, satisfied, TakeTime(reader, cap));
        }

        private static void PutObservations(BinaryWriter writer, CommandObservations value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.ProviderCode);
            if (value.Details.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Details.Length);
                for (int i = 0; i < value.Details.Length; i++) PutDetail(writer, value.Details[i]);
            }
            if (value.Diagnostics.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Diagnostics.Length);
                for (int i = 0; i < value.Diagnostics.Length; i++) PutDiagnostic(writer, value.Diagnostics[i]);
            }
            writer.Write((int)value.DiagnosticsCollection);
            if (value.Polls.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Polls.Length);
                for (int i = 0; i < value.Polls.Length; i++) PutPoll(writer, value.Polls[i]);
            }
            PutSession(writer, value.Session);
            PutTime(writer, value.EffectStarted);
            writer.Write(value.EffectObserved);
            writer.Write(value.CompletionObserved);
            PutSpan(writer, value.Elapsed);
            PutTime(writer, value.Observed);
        }

        private static CommandObservations TakeObservations(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string providerCode = TakeText(reader, cap);
            int detailCount = reader.ReadInt32();
            ImmutableArray<CommandDetail> details;
            if (detailCount == -1) details = default(ImmutableArray<CommandDetail>);
            else
            {
                if (detailCount < 0 || detailCount > cap)
                    throw new InvalidDataException("A framed count exceeds its payload.");
                CommandDetail[] values = new CommandDetail[detailCount];
                for (int i = 0; i < detailCount; i++) values[i] = TakeDetail(reader, cap);
                details = ImmutableArray.Create(values);
            }
            int diagnosticCount = reader.ReadInt32();
            ImmutableArray<ResultDiagnostic> diagnostics;
            if (diagnosticCount == -1) diagnostics = default(ImmutableArray<ResultDiagnostic>);
            else
            {
                if (diagnosticCount < 0 || diagnosticCount > cap)
                    throw new InvalidDataException("A framed count exceeds its payload.");
                ResultDiagnostic[] values = new ResultDiagnostic[diagnosticCount];
                for (int i = 0; i < diagnosticCount; i++) values[i] = TakeDiagnostic(reader, cap);
                diagnostics = ImmutableArray.Create(values);
            }
            var collection = (DiagnosticsCollection)TakeCode(reader, 3);
            int pollCount = reader.ReadInt32();
            ImmutableArray<ResultPoll> polls;
            if (pollCount == -1) polls = default(ImmutableArray<ResultPoll>);
            else
            {
                if (pollCount < 0 || pollCount > cap)
                    throw new InvalidDataException("A framed count exceeds its payload.");
                ResultPoll[] values = new ResultPoll[pollCount];
                for (int i = 0; i < pollCount; i++) values[i] = TakePoll(reader, cap);
                polls = ImmutableArray.Create(values);
            }
            ObservedSession session = TakeSession(reader, cap);
            ObservationTime effectStarted = TakeTime(reader, cap);
            bool effectObserved = reader.ReadBoolean();
            bool completionObserved = reader.ReadBoolean();
            TimeSpan? elapsed = TakeOptionalSpan(reader);
            return new CommandObservations(providerCode, details, diagnostics, collection, polls, session,
                effectStarted, effectObserved, completionObserved, elapsed, TakeTime(reader, cap));
        }

        private static void PutResult(BinaryWriter writer, ObjectiveResult value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write((int)value.Kind);
            PutObservations(writer, value.Observations);
        }

        private static ObjectiveResult TakeResult(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            var kind = (ObjectiveResultKind)TakeCode(reader, 3);
            return new ObjectiveResult(kind, TakeObservations(reader, cap));
        }

        private static void PutFact(BinaryWriter writer, CommandFact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutAdmission(writer, value.Admission);
            writer.Write((int)value.Stage);
            PutIssuance(writer, value.Issuance);
            PutResult(writer, value.Result);
            writer.Write((int)value.Uncertainty);
            PutObservations(writer, value.Observations);
            writer.Write((int)value.Continuation);
            writer.Write(value.SoftFailureCount);
            writer.Write(value.Revision);
        }

        private static CommandFact TakeFact(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            CommandAdmission admission = TakeAdmission(reader, cap, format);
            var stage = (CommandStage)TakeCode(reader, 3);
            EffectIssuance issuance = TakeIssuance(reader, cap);
            ObjectiveResult result = TakeResult(reader, cap);
            var uncertainty = (UncertaintyKind)TakeCode(reader, 3);
            CommandObservations observations = TakeObservations(reader, cap);
            var continuation = (ContinuationKind)TakeCode(reader, 1);
            int softFailureCount = reader.ReadInt32();
            return new CommandFact(admission, stage, issuance, result, uncertainty, observations, continuation,
                softFailureCount, reader.ReadInt64());
        }

        private static void PutBasis(BinaryWriter writer, TerminalBasis value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write((int)value.Kind);
            Put(writer, value.FactId);
        }

        private static TerminalBasis TakeBasis(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            var kind = (BasisKind)TakeCode(reader, 1);
            return new TerminalBasis(kind, TakeText(reader, cap));
        }

        private static void PutTerminal(BinaryWriter writer, TerminalSnapshot value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            writer.Write((int)value.Outcome);
            writer.Write(value.AdmittedThroughSequence);
            writer.Write(value.Revision);
            PutTime(writer, value.Observed);
            PutBasis(writer, value.Basis);
        }

        private static TerminalSnapshot TakeTerminal(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            var outcome = (TerminalOutcome)TakeCode(reader, 2);
            long admittedThroughSequence = reader.ReadInt64();
            long revision = reader.ReadInt64();
            ObservationTime observed = TakeTime(reader, cap);
            return new TerminalSnapshot(identity, outcome, admittedThroughSequence, revision, observed,
                TakeBasis(reader, cap));
        }

        private static void PutClosure(BinaryWriter writer, RecordingClosure value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            PutBasis(writer, value.Terminal);
            PutTime(writer, value.Observed);
        }

        private static RecordingClosure TakeClosure(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            TerminalBasis terminal = TakeBasis(reader, cap);
            return new RecordingClosure(identity, terminal, TakeTime(reader, cap));
        }

        //◆ Invariant:    Preserve typed process birth, observed time, session and own closure. Unknown fields stay
        //◆               unknown.
        private static void PutLifecycle(BinaryWriter writer, LifecycleFact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            writer.Write((int)value.Kind);
            writer.Write((int)value.Boundary);
            writer.Write((int)value.Observation);
            writer.Write((int)value.Effect);
            writer.Write((int)value.Delivery);
            Put(writer, value.ParticipantId);
            PutParticipant(writer, value.Participant);
            PutReference(writer, value.Command);
            PutTime(writer, value.Observed);
            PutTime(writer, value.Source);
            PutTime(writer, value.OwnClosureBegan);
            writer.Write((int)value.ClosureScope);
            PutSession(writer, value.ClosureTarget);
            PutSession(writer, value.Session);
            writer.Write(value.Revision);
        }

        private static LifecycleFact TakeLifecycle(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            var kind = (LifecycleFactKind)TakeCode(reader, format == RecordFormat.V7 || format == RecordFormat.V8
                ? (int)LifecycleFactKind.RunnerLost : (int)LifecycleFactKind.LiveOwnershipEnded);
            var boundary = (BoundaryKind)TakeCode(reader, 6);
            var observation = (BoundaryObservationKind)TakeCode(reader, 7);
            var effect = (ObservedEffect)TakeCode(reader, 3);
            var delivery = (TerminalDeliveryStanding)TakeCode(reader, 2);
            string participantId = TakeText(reader, cap);
            ParticipantIdentity participant = TakeParticipant(reader, cap);
            CommandReference command = TakeReference(reader, cap);
            ObservationTime observed = TakeTime(reader, cap);
            ObservationTime source = TakeTime(reader, cap);
            ObservationTime ownClosureBegan = TakeTime(reader, cap);
            var closureScope = (OwnClosureScope)TakeCode(reader, 2);
            ObservedSession closureTarget = TakeSession(reader, cap);
            ObservedSession session = TakeSession(reader, cap);
            return new LifecycleFact(identity, kind, boundary, observation, effect, delivery, participantId,
                participant, command, observed, source, ownClosureBegan, closureScope, closureTarget, session,
                reader.ReadInt64());
        }

        //◆ Invariant:    Session diagnostics has no command. Its observer-wide scalars and current acting gauge travel
        //◆               with this exact reading.
        private static void PutUnassigned(BinaryWriter writer, UnassignedDiagnostics value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(UnassignedSchemaTag);
            Put(writer, value.Identity);
            PutSession(writer, value.Session);
            if (value.Diagnostics.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Diagnostics.Length);
                for (int i = 0; i < value.Diagnostics.Length; i++) PutDiagnostic(writer, value.Diagnostics[i]);
            }
            writer.Write((int)value.Collection);
            writer.Write(value.Received);
            writer.Write(value.Dropped);
            writer.Write(value.DroppedBytes);
            writer.Write(value.CountsExact);
            writer.Write(value.CallbacksActing);
            PutTime(writer, value.Observed);
        }

        private static UnassignedDiagnostics TakeUnassigned(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            if (reader.ReadByte() != UnassignedSchemaTag)
                throw new InvalidDataException("A SessionDiagnostics frame does not carry this cut's schema tag.");
            string identity = TakeText(reader, cap);
            ObservedSession session = TakeSession(reader, cap);
            int count = reader.ReadInt32();
            ImmutableArray<ResultDiagnostic> diagnostics;
            if (count == -1) diagnostics = default(ImmutableArray<ResultDiagnostic>);
            else
            {
                if (count < 0 || count > cap) throw new InvalidDataException("A framed count exceeds its payload.");
                ResultDiagnostic[] values = new ResultDiagnostic[count];
                for (int i = 0; i < count; i++) values[i] = TakeDiagnostic(reader, cap);
                diagnostics = ImmutableArray.Create(values);
            }
            var collection = (DiagnosticsCollection)TakeCode(reader, 3);
            long received = reader.ReadInt64();
            long dropped = reader.ReadInt64();
            long droppedBytes = reader.ReadInt64();
            bool countsExact = reader.ReadBoolean();
            int callbacksActing = reader.ReadInt32();
            if (received < 0 || dropped < 0 || droppedBytes < 0 || callbacksActing < 0)
                throw new InvalidDataException("A SessionDiagnostics frame carries a negative coverage counter.");
            return new UnassignedDiagnostics(identity, session, diagnostics, collection, received, dropped,
                droppedBytes, countsExact, callbacksActing, TakeTime(reader, cap));
        }

        //◆ Invariant:    Handoff carries the bound Evidence prefix or its actual absence fault. It proposes no outcome.
        private static void PutHandoff(BinaryWriter writer, HandoffFact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            PutBasis(writer, value.Terminal);
            writer.Write((int)value.ForegroundCleanup);
            writer.Write((int)value.Delivery);
            PutCaptureClosure(writer, value.Capture);
            PutPrefix(writer, value.Evidence);
            writer.Write((int)value.EvidenceFault);
            PutParticipant(writer, value.Host);
            PutTime(writer, value.Observed);
        }

        private static HandoffFact TakeHandoff(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            TerminalBasis terminal = TakeBasis(reader, cap);
            var foregroundCleanup = (ObservedEffect)TakeCode(reader, 3);
            var delivery = (TerminalDeliveryStanding)TakeCode(reader, 2);
            CaptureClosure capture = TakeCaptureClosure(reader, cap);
            RecordPrefix evidence = TakePrefix(reader, cap);
            var evidenceFault = (RecordFault)TakeCode(reader, 11);
            ParticipantIdentity host = TakeParticipant(reader, cap);
            return new HandoffFact(identity, terminal, foregroundCleanup, delivery, capture, evidence, evidenceFault,
                host, TakeTime(reader, cap));
        }

        //◆ Invariant:    Finalized names its Evidence and accepted terminal basis. Its own post-append Commands extent
        //◆               is derived by the reader, with no circular digest field.
        private static void PutFinalized(BinaryWriter writer, FinalizedFact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            PutBasis(writer, value.Terminal);
            PutPrefix(writer, value.Evidence);
            writer.Write((int)value.Completeness);
            writer.Write((int)value.RemainingCleanup);
            PutTime(writer, value.Observed);
        }

        private static FinalizedFact TakeFinalized(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            TerminalBasis terminal = TakeBasis(reader, cap);
            RecordPrefix evidence = TakePrefix(reader, cap);
            var completeness = (EvidenceCompleteness)TakeCode(reader, 2);
            var remainingCleanup = (ObservedEffect)TakeCode(reader, 3);
            return new FinalizedFact(identity, terminal, evidence, completeness, remainingCleanup,
                TakeTime(reader, cap));
        }

        //◆ Invariant:    Publication carries both stated source prefixes, including lawful null Evidence.
        private static void PutPublication(BinaryWriter writer, PublicationFact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            PutPrefix(writer, value.Commands);
            PutPrefix(writer, value.Evidence);
            writer.Write((int)value.Scope);
            Put(writer, value.Destination);
            writer.Write((int)value.Standing);
            Put(writer, value.Reason);
            PutTime(writer, value.Observed);
        }

        private static PublicationFact TakePublication(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            RecordPrefix commands = TakePrefix(reader, cap);
            RecordPrefix evidence = TakePrefix(reader, cap);
            var scope = (PublicationScope)TakeCode(reader, 1);
            string destination = TakeText(reader, cap);
            var standing = (PublicationStanding)TakeCode(reader, 3);
            string reason = TakeText(reader, cap);
            return new PublicationFact(identity, commands, evidence, scope, destination, standing, reason,
                TakeTime(reader, cap));
        }

        private static void PutCaptureClosure(BinaryWriter writer, CaptureClosure value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            writer.Write(value.AdmissionMark.HasValue);
            if (value.AdmissionMark.HasValue) writer.Write(value.AdmissionMark.Value);
            PutTime(writer, value.SourceCutoff);
            writer.Write((int)value.Reason);
            PutTexts(writer, value.WindowIds);
            PutTexts(writer, value.StillIds);
            PutTexts(writer, value.GapIds);
        }

        private static CaptureClosure TakeCaptureClosure(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            long? admissionMark = reader.ReadBoolean() ? (long?)reader.ReadInt64() : null;
            ObservationTime sourceCutoff = TakeTime(reader, cap);
            var reason = (CaptureClosureReason)TakeCode(reader, 3);
            ImmutableArray<string> windowIds = TakeTexts(reader, cap);
            ImmutableArray<string> stillIds = TakeTexts(reader, cap);
            return new CaptureClosure(identity, admissionMark, sourceCutoff, reason, windowIds, stillIds,
                TakeTexts(reader, cap));
        }

        //◆ Invariant:    A measurement keeps its disposition and supplied number together without inventing a value.
        private static void PutMeasuredNumber(BinaryWriter writer, Measured<double> value)
        {
            writer.Write((int)value.Disposition);
            writer.Write(value.Value);
        }

        private static Measured<double> TakeMeasuredNumber(BinaryReader reader)
        {
            var disposition = (Disposition)TakeCode(reader, 2);
            return new Measured<double>(disposition, reader.ReadDouble());
        }

        private static void PutMeasuredCount(BinaryWriter writer, Measured<long> value)
        {
            writer.Write((int)value.Disposition);
            writer.Write(value.Value);
        }

        private static Measured<long> TakeMeasuredCount(BinaryReader reader)
        {
            var disposition = (Disposition)TakeCode(reader, 2);
            return new Measured<long>(disposition, reader.ReadInt64());
        }

        private static void PutMeasuredSpan(BinaryWriter writer, Measured<TimeSpan> value)
        {
            writer.Write((int)value.Disposition);
            writer.Write(value.Value.Ticks);
        }

        private static Measured<TimeSpan> TakeMeasuredSpan(BinaryReader reader)
        {
            var disposition = (Disposition)TakeCode(reader, 2);
            return new Measured<TimeSpan>(disposition, new TimeSpan(reader.ReadInt64()));
        }

        private static void PutProcess(BinaryWriter writer, ProcessResources value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutParticipant(writer, value.Process);
            PutMeasuredNumber(writer, value.CpuPercentOfMachine);
            PutMeasuredSpan(writer, value.ProcessorTime);
            PutMeasuredCount(writer, value.PrivateBytes);
            PutMeasuredCount(writer, value.IoReadBytes);
            PutMeasuredCount(writer, value.IoWriteBytes);
        }

        private static ProcessResources TakeProcess(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            ParticipantIdentity process = TakeParticipant(reader, cap);
            Measured<double> cpuPercentOfMachine = TakeMeasuredNumber(reader);
            Measured<TimeSpan> processorTime = TakeMeasuredSpan(reader);
            Measured<long> privateBytes = TakeMeasuredCount(reader);
            Measured<long> ioReadBytes = TakeMeasuredCount(reader);
            return new ProcessResources(process, cpuPercentOfMachine, processorTime, privateBytes, ioReadBytes,
                TakeMeasuredCount(reader));
        }

        //◆ Invariant:    Busy and capacity spans are independent observed quantities.
        private static void PutSample(BinaryWriter writer, ResourceSample value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.TickId);
            PutMeasuredNumber(writer, value.CpuPercent);
            PutMeasuredSpan(writer, value.CpuBusyTime);
            PutMeasuredSpan(writer, value.CpuCapacityTime);
            PutMeasuredCount(writer, value.MemoryInUseBytes);
            PutMeasuredCount(writer, value.MemoryAvailableBytes);
            PutMeasuredCount(writer, value.FreeDiskBytes);
            if (value.Own.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Own.Length);
                for (int i = 0; i < value.Own.Length; i++) PutProcess(writer, value.Own[i]);
            }
            PutTime(writer, value.Observed);
        }

        private static ResourceSample TakeSample(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string tickId = TakeText(reader, cap);
            Measured<double> cpuPercent = TakeMeasuredNumber(reader);
            Measured<TimeSpan> cpuBusyTime = TakeMeasuredSpan(reader);
            Measured<TimeSpan> cpuCapacityTime = TakeMeasuredSpan(reader);
            Measured<long> memoryInUseBytes = TakeMeasuredCount(reader);
            Measured<long> memoryAvailableBytes = TakeMeasuredCount(reader);
            Measured<long> freeDiskBytes = TakeMeasuredCount(reader);
            int count = reader.ReadInt32();
            ImmutableArray<ProcessResources> own;
            if (count == -1) own = default(ImmutableArray<ProcessResources>);
            else
            {
                if (count < 0 || count > cap) throw new InvalidDataException("A framed count exceeds its payload.");
                ProcessResources[] values = new ProcessResources[count];
                for (int i = 0; i < count; i++) values[i] = TakeProcess(reader, cap);
                own = ImmutableArray.Create(values);
            }
            return new ResourceSample(tickId, cpuPercent, cpuBusyTime, cpuCapacityTime, memoryInUseBytes,
                memoryAvailableBytes, freeDiskBytes, own, TakeTime(reader, cap));
        }

        private static void PutContent(BinaryWriter writer, ContentBinding value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.Length);
            Put(writer, value.Sha256);
        }

        private static ContentBinding TakeContent(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            long length = reader.ReadInt64();
            return new ContentBinding(length, TakeText(reader, cap));
        }

        private static void PutFrame(BinaryWriter writer, FrameReference value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            Put(writer, value.RelativePath);
            PutContent(writer, value.Content);
            PutSession(writer, value.Session);
            PutTime(writer, value.Source);
            PutTime(writer, value.Represented);
            writer.Write((int)value.Representation);
            writer.Write(value.Sequence);
        }

        private static FrameReference TakeFrame(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            string relativePath = TakeText(reader, cap);
            ContentBinding content = TakeContent(reader, cap);
            ObservedSession session = TakeSession(reader, cap);
            ObservationTime source = TakeTime(reader, cap);
            ObservationTime represented = TakeTime(reader, cap);
            var representation = (FrameRepresentation)TakeCode(reader, 1);
            return new FrameReference(identity, relativePath, content, session, source, represented, representation,
                reader.ReadInt64());
        }

        private static void PutExtent(BinaryWriter writer, MissingExtent value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutTime(writer, value.From);
            PutTime(writer, value.To);
            Put(writer, value.Reason);
        }

        private static MissingExtent TakeExtent(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            ObservationTime from = TakeTime(reader, cap);
            ObservationTime to = TakeTime(reader, cap);
            return new MissingExtent(from, to, TakeText(reader, cap));
        }

        //◆ Invariant:    Window encoding preserves frame order, declared bounds, cause and missing extents. A default
        //◆               missing array remains distinct from an established empty one.
        private static bool PutWindow(BinaryWriter writer, MemoryStream buffer, WindowFact value, long rowBound)
        {
            writer.Write(value != null);
            if (value == null) return true;
            Put(writer, value.WindowId);
            PutReference(writer, value.Command);
            writer.Write((int)value.TriggerClass);
            PutObligation(writer, value.Obligation);
            Put(writer, value.ProfileDigest);
            PutTime(writer, value.From);
            PutTime(writer, value.To);
            writer.Write(value.Clamped);
            PutTime(writer, value.Mark);
            if (value.Frames.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Frames.Length);
                for (int i = 0; i < value.Frames.Length; i++)
                {
                    PutFrame(writer, value.Frames[i]);
                    writer.Flush();
                    if (buffer.Length + RecordFraming.OverheadBytes > rowBound) return false;
                }
            }
            if (value.Missing.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Missing.Length);
                for (int i = 0; i < value.Missing.Length; i++)
                {
                    PutExtent(writer, value.Missing[i]);
                    writer.Flush();
                    if (buffer.Length + RecordFraming.OverheadBytes > rowBound) return false;
                }
            }
            Put(writer, value.LifecycleFactIdentity);
            return true;
        }

        private static WindowFact TakeWindow(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string windowId = TakeText(reader, cap);
            CommandReference command = TakeReference(reader, cap);
            var triggerClass = (TriggerClass)TakeCode(reader, 5);
            EvidenceObligation obligation = TakeObligation(reader);
            string profileDigest = TakeText(reader, cap);
            ObservationTime from = TakeTime(reader, cap);
            ObservationTime to = TakeTime(reader, cap);
            bool clamped = reader.ReadBoolean();
            ObservationTime mark = TakeTime(reader, cap);
            int frameCount = reader.ReadInt32();
            ImmutableArray<FrameReference> frames;
            if (frameCount == -1) frames = default(ImmutableArray<FrameReference>);
            else
            {
                if (frameCount < 0 || frameCount > cap)
                    throw new InvalidDataException("A framed count exceeds its payload.");
                FrameReference[] values = new FrameReference[frameCount];
                for (int i = 0; i < frameCount; i++) values[i] = TakeFrame(reader, cap);
                frames = ImmutableArray.Create(values);
            }
            int missingCount = reader.ReadInt32();
            ImmutableArray<MissingExtent> missing;
            if (missingCount == -1) missing = default(ImmutableArray<MissingExtent>);
            else
            {
                if (missingCount < 0 || missingCount > cap)
                    throw new InvalidDataException("A framed count exceeds its payload.");
                MissingExtent[] extents = new MissingExtent[missingCount];
                for (int i = 0; i < missingCount; i++) extents[i] = TakeExtent(reader, cap);
                missing = ImmutableArray.Create(extents);
            }
            return new WindowFact(windowId, command, triggerClass, obligation, profileDigest, from, to, clamped, mark,
                frames, missing, TakeText(reader, cap));
        }

        private static void PutStill(BinaryWriter writer, StillFact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.StillId);
            PutReference(writer, value.Command);
            PutObligation(writer, value.Obligation);
            PutFrame(writer, value.Frame);
        }

        private static StillFact TakeStill(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string stillId = TakeText(reader, cap);
            CommandReference command = TakeReference(reader, cap);
            EvidenceObligation obligation = TakeObligation(reader);
            return new StillFact(stillId, command, obligation, TakeFrame(reader, cap));
        }

        //◆ BoundInference:
        //◆   From:       Completed or Irrecoverable progress.
        //◆   Warrants:   The job is settled. Pending and Processing remain nonterminal.
        private static bool Terminal(JobStanding standing)
        {
            return standing == JobStanding.Completed || standing == JobStanding.Irrecoverable;
        }

        //◆ Invariant:    The progress key uses one terminal slot per job, separate from nonterminal observations.
        internal static string ProgressIdentity(JobProgress progress)
        {
            return (Terminal(progress.Standing) ? "t" : "n") + progress.JobId;
        }

        private static void PutProgress(BinaryWriter writer, JobProgress value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.JobId);
            Put(writer, value.AttemptId);
            writer.Write((int)value.Standing);
            PutParticipant(writer, value.Worker);
            PutParticipant(writer, value.Encoder);
            Put(writer, value.Reason);
            PutArtifact(writer, value.Output);
            PutTime(writer, value.Observed);
        }

        private static JobProgress TakeProgress(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string jobId = TakeText(reader, cap);
            string attemptId = TakeText(reader, cap);
            var standing = (JobStanding)TakeCode(reader, 3);
            ParticipantIdentity worker = TakeParticipant(reader, cap);
            ParticipantIdentity encoder = TakeParticipant(reader, cap);
            string reason = TakeText(reader, cap);
            QualifiedArtifact output = TakeArtifact(reader, cap);
            return new JobProgress(jobId, attemptId, standing, worker, encoder, reason, output,
                TakeTime(reader, cap));
        }

        private static void PutArtifact(BinaryWriter writer, QualifiedArtifact value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.ArtifactId);
            Put(writer, value.JobId);
            PutReference(writer, value.Command);
            Put(writer, value.Representation);
            Put(writer, value.QualificationRule);
            Put(writer, value.RelativePath);
            PutContent(writer, value.Content);
            Put(writer, value.SourceDigest);
            PutTime(writer, value.Observed);
        }

        private static QualifiedArtifact TakeArtifact(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string artifactId = TakeText(reader, cap);
            string jobId = TakeText(reader, cap);
            CommandReference command = TakeReference(reader, cap);
            string representation = TakeText(reader, cap);
            string qualificationRule = TakeText(reader, cap);
            string relativePath = TakeText(reader, cap);
            ContentBinding content = TakeContent(reader, cap);
            string sourceDigest = TakeText(reader, cap);
            return new QualifiedArtifact(artifactId, jobId, command, representation, qualificationRule,
                relativePath, content, sourceDigest, TakeTime(reader, cap));
        }

        private static void PutAbsence(BinaryWriter writer, InputAbsence value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.FrameId);
            Put(writer, value.RelativePath);
            Put(writer, value.CompletedJobId);
            writer.Write((int)value.Absence);
            Put(writer, value.Reason);
            PutTime(writer, value.Observed);
        }

        private static InputAbsence TakeAbsence(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string frameId = TakeText(reader, cap);
            string relativePath = TakeText(reader, cap);
            string completedJobId = TakeText(reader, cap);
            var absence = (Disposition)TakeCode(reader, 2);
            string reason = TakeText(reader, cap);
            return new InputAbsence(frameId, relativePath, completedJobId, absence, reason, TakeTime(reader, cap));
        }

        private static void PutJob(BinaryWriter writer, VideoJob value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.JobId);
            Put(writer, value.ProfileDigest);
            Put(writer, value.ClockDomain);
            writer.Write(value.FirstTick);
            writer.Write(value.LastTick);
            PutTexts(writer, value.WindowIds);
        }

        private static VideoJob TakeJob(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string jobId = TakeText(reader, cap);
            string profileDigest = TakeText(reader, cap);
            string clockDomain = TakeText(reader, cap);
            long firstTick = reader.ReadInt64();
            long lastTick = reader.ReadInt64();
            return new VideoJob(jobId, profileDigest, clockDomain, firstTick, lastTick, TakeTexts(reader, cap));
        }

        //◆ Invariant:    Preserve typed gap kind, original reason, extent and obligation. V3 carries no typed origin.
        //◆               Later versions preserve a stated or unestablished origin without parsing the raw source text.
        private static void PutGap(BinaryWriter writer, GapFact value, RecordFormat format)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Identity);
            Put(writer, value.Source);
            writer.Write((int)value.Kind);
            Put(writer, value.Reason);
            PutReference(writer, value.Command);
            Put(writer, value.WindowId);
            PutExtent(writer, value.Extent);
            PutObligation(writer, value.Obligation);
            PutTime(writer, value.Observed);
            if (format == RecordFormat.V3) return;
            writer.Write(value.Origin.HasValue);
            if (value.Origin.HasValue) writer.Write((int)value.Origin.Value);
        }

        //◆ Invariant:    V4 and later require the origin presence field. A missing field or unknown source code is
        //◆               damage.
        private static GapFact TakeGap(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            string source = TakeText(reader, cap);
            var kind = (GapKind)TakeCode(reader, 4);
            string reason = TakeText(reader, cap);
            CommandReference command = TakeReference(reader, cap);
            string windowId = TakeText(reader, cap);
            MissingExtent extent = TakeExtent(reader, cap);
            EvidenceObligation obligation = TakeObligation(reader);
            ObservationTime observed = TakeTime(reader, cap);
            EvidenceSourceKind? origin = null;
            if (format != RecordFormat.V3 && reader.ReadBoolean())
                origin = (EvidenceSourceKind)TakeCode(reader, (int)EvidenceSourceKind.FailureVideo);
            return new GapFact(identity, source, origin, kind, reason, command, windowId, extent, obligation,
                observed);
        }

        private static void PutPrefix(BinaryWriter writer, RecordPrefix value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutBinding(writer, value.Binding);
            writer.Write((int)value.Stream);
            Put(writer, value.SourceId);
            writer.Write(value.End);
            writer.Write(value.LastSequence);
            Put(writer, value.ChainDigest);
        }

        private static RecordPrefix TakePrefix(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            ExecutionBinding binding = TakeBinding(reader, cap);
            var stream = (RecordStream)TakeCode(reader, 1);
            string sourceId = TakeText(reader, cap);
            long end = reader.ReadInt64();
            long lastSequence = reader.ReadInt64();
            return new RecordPrefix(binding, stream, sourceId, end, lastSequence, TakeText(reader, cap));
        }

        private static void PutExternal(BinaryWriter writer, ExternalReferences value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.Run);
            Put(writer, value.Test);
            Put(writer, value.Attempt);
        }

        private static ExternalReferences TakeExternal(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string run = TakeText(reader, cap);
            string test = TakeText(reader, cap);
            return new ExternalReferences(run, test, TakeText(reader, cap));
        }

        private static void PutLifecycleSettings(BinaryWriter writer, LifecycleSettings value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutSpan(writer, value.ExecutionDuration);
            writer.Write(value.DurationOverridden);
            writer.Write(value.SoftFailureMaximum);
            writer.Write(value.SoftFailureOverridden);
        }

        private static LifecycleSettings TakeLifecycleSettings(BinaryReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            var duration = new TimeSpan(reader.ReadInt64());
            bool durationOverridden = reader.ReadBoolean();
            int softFailureMaximum = reader.ReadInt32();
            return new LifecycleSettings(duration, durationOverridden, softFailureMaximum, reader.ReadBoolean());
        }

        private static void PutObligation(BinaryWriter writer, EvidenceObligation value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write((int)value.Source);
            writer.Write((int)value.Requirement);
            writer.Write(value.TriggerClass.HasValue);
            if (value.TriggerClass.HasValue) writer.Write((int)value.TriggerClass.Value);
        }

        private static EvidenceObligation TakeObligation(BinaryReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            var source = (EvidenceSourceKind)TakeCode(reader, 5);
            var requirement = (EvidenceRequirement)TakeCode(reader, 1);
            if (!reader.ReadBoolean()) return new EvidenceObligation(source, requirement, null);
            return new EvidenceObligation(source, requirement, (TriggerClass)TakeCode(reader, 5));
        }

        private static void PutCapture(BinaryWriter writer, CaptureTerms value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutSpan(writer, value.FrameCadence);
            writer.Write(value.FrameWidth);
            writer.Write(value.FrameHeight);
            writer.Write(value.JpegQuality);
            writer.Write(value.MaxJpegBytes);
            PutSpan(writer, value.LeadIn);
            PutSpan(writer, value.ActiveProtectionMaximum);
            writer.Write(value.MaxFramesPerWindow);
            writer.Write(value.MaxWindows);
            writer.Write(value.MaxExecutionFrames);
            writer.Write(value.EvidenceByteBound);
            writer.Write(value.RequiredReserveBytes);
            PutSpan(writer, value.SampleCadence);
            writer.Write(value.MaxOwedRecords);
        }

        private static CaptureTerms TakeCapture(BinaryReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            var frameCadence = new TimeSpan(reader.ReadInt64());
            int frameWidth = reader.ReadInt32();
            int frameHeight = reader.ReadInt32();
            int jpegQuality = reader.ReadInt32();
            long maxJpegBytes = reader.ReadInt64();
            var leadIn = new TimeSpan(reader.ReadInt64());
            var activeProtectionMaximum = new TimeSpan(reader.ReadInt64());
            int maxFramesPerWindow = reader.ReadInt32();
            int maxWindows = reader.ReadInt32();
            int maxExecutionFrames = reader.ReadInt32();
            long evidenceByteBound = reader.ReadInt64();
            long requiredReserveBytes = reader.ReadInt64();
            var sampleCadence = new TimeSpan(reader.ReadInt64());
            return new CaptureTerms(frameCadence, frameWidth, frameHeight, jpegQuality, maxJpegBytes, leadIn,
                activeProtectionMaximum, maxFramesPerWindow, maxWindows, maxExecutionFrames, evidenceByteBound,
                requiredReserveBytes, sampleCadence, reader.ReadInt32());
        }

        private static void PutVideo(BinaryWriter writer, VideoSpecification value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.Width);
            writer.Write(value.Height);
            writer.Write(value.FramesPerSecond);
            writer.Write(value.TargetBitsPerSecond);
            writer.Write(value.MaxVideoBytes);
        }

        private static VideoSpecification TakeVideo(BinaryReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            int width = reader.ReadInt32();
            int height = reader.ReadInt32();
            int framesPerSecond = reader.ReadInt32();
            int targetBitsPerSecond = reader.ReadInt32();
            return new VideoSpecification(width, height, framesPerSecond, targetBitsPerSecond, reader.ReadInt64());
        }

        private static void PutAdmissionTerms(BinaryWriter writer, AdmissionTerms value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.StartBelowCpuPercent);
            writer.Write(value.PauseAtCpuPercent);
            Put(writer, value.ExclusionScope);
            PutSpan(writer, value.WorkerIdleBound);
        }

        private static AdmissionTerms TakeAdmissionTerms(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            int startBelowCpuPercent = reader.ReadInt32();
            int pauseAtCpuPercent = reader.ReadInt32();
            string exclusionScope = TakeText(reader, cap);
            return new AdmissionTerms(startBelowCpuPercent, pauseAtCpuPercent, exclusionScope,
                new TimeSpan(reader.ReadInt64()));
        }

        private static void PutTerms(BinaryWriter writer, PolicyTerms value)
        {
            writer.Write(value != null);
            if (value == null) return;
            Put(writer, value.SchemaVersion);
            if (value.Obligations.IsDefault) { writer.Write(-1); }
            else
            {
                writer.Write(value.Obligations.Length);
                for (int i = 0; i < value.Obligations.Length; i++) PutObligation(writer, value.Obligations[i]);
            }
            PutCapture(writer, value.Capture);
            PutVideo(writer, value.Video);
            PutAdmissionTerms(writer, value.Admission);
        }

        private static PolicyTerms TakeTerms(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string schemaVersion = TakeText(reader, cap);
            int count = reader.ReadInt32();
            ImmutableArray<EvidenceObligation> obligations;
            if (count == -1) obligations = default(ImmutableArray<EvidenceObligation>);
            else
            {
                if (count < 0 || count > cap) throw new InvalidDataException("A framed count exceeds its payload.");
                EvidenceObligation[] values = new EvidenceObligation[count];
                for (int i = 0; i < count; i++) values[i] = TakeObligation(reader);
                obligations = ImmutableArray.Create(values);
            }
            CaptureTerms capture = TakeCapture(reader);
            VideoSpecification video = TakeVideo(reader);
            return new PolicyTerms(schemaVersion, obligations, capture, video, TakeAdmissionTerms(reader, cap));
        }

        private static void PutPolicy(BinaryWriter writer, FrozenPolicyResolution value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write((int)value.Kind);
            Put(writer, value.Digest);
            PutTerms(writer, value.Terms);
            writer.Write((int)value.InvalidReason);
        }

        private static FrozenPolicyResolution TakePolicy(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            var kind = (FrozenPolicyKind)TakeCode(reader, 4);
            string digest = TakeText(reader, cap);
            PolicyTerms terms = TakeTerms(reader, cap);
            return new FrozenPolicyResolution(kind, digest, terms, (InvalidSettingsReason)TakeCode(reader, 2));
        }

        private static void PutDeadline(BinaryWriter writer, DeadlineCoordinates value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write(value.ArmedMonotonicTick);
            Put(writer, value.ClockDomain);
            PutSpan(writer, value.Duration);
        }

        private static DeadlineCoordinates TakeDeadline(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            long armedMonotonicTick = reader.ReadInt64();
            string clockDomain = TakeText(reader, cap);
            return new DeadlineCoordinates(armedMonotonicTick, clockDomain, new TimeSpan(reader.ReadInt64()));
        }

        private static void PutActivation(BinaryWriter writer, ActivationSnapshot value)
        {
            writer.Write(value != null);
            if (value == null) return;
            PutBinding(writer, value.Binding);
            Put(writer, value.InvocationId);
            PutExternal(writer, value.ExternalReferences);
            PutLifecycleSettings(writer, value.Settings);
            PutPolicy(writer, value.Policy);
            PutDeadline(writer, value.Deadline);
            PutParticipant(writer, value.Host);
            PutParticipant(writer, value.Runner);
            PutTime(writer, value.Activated);
            writer.Write(value.Revision);
            Put(writer, value.MeaningDigest);
            CaptureTerms capture = value.Policy?.Terms?.Capture;
            if (capture != null && capture.FailureTail > TimeSpan.Zero) PutSpan(writer, capture.FailureTail);
        }

        private static ActivationSnapshot TakeActivation(MemoryStream buffer, BinaryReader reader, int cap,
            RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            ExecutionBinding binding = TakeBinding(reader, cap);
            string invocationId = TakeText(reader, cap);
            ExternalReferences external = TakeExternal(reader, cap);
            LifecycleSettings settings = TakeLifecycleSettings(reader);
            FrozenPolicyResolution policy = TakePolicy(reader, cap);
            DeadlineCoordinates deadline = TakeDeadline(reader, cap);
            ParticipantIdentity host = TakeParticipant(reader, cap);
            ParticipantIdentity runner = TakeParticipant(reader, cap);
            ObservationTime activated = TakeTime(reader, cap);
            long revision = reader.ReadInt64();
            string meaning = TakeText(reader, cap);
            long trailerBytes = buffer.Length - buffer.Position;
            if (trailerBytes != 0) policy = TakeFailureTail(reader, format, policy, trailerBytes);
            return new ActivationSnapshot(binding, invocationId, external, settings, policy, deadline, host, runner,
                activated, revision, meaning);
        }

        //◆ Invariant:    Only positive V7 and V8 tails add a trailer to the framed Activation. Omitted and zero
        //◆               settings preserve the original payload bytes.
        private static FrozenPolicyResolution TakeFailureTail(BinaryReader reader, RecordFormat format,
            FrozenPolicyResolution policy, long trailerBytes)
        {
            PolicyTerms terms = policy?.Terms;
            CaptureTerms capture = terms?.Capture;
            if ((format != RecordFormat.V7 && format != RecordFormat.V8) || capture == null
                || trailerBytes != sizeof(long))
                throw new InvalidDataException("The activation's failure tail trailer is invalid.");
            long ticks = reader.ReadInt64();
            if (ticks <= 0 || ticks % TimeSpan.TicksPerMillisecond != 0
                || ticks / TimeSpan.TicksPerMillisecond > CaptureTerms.MaximumFailureTailMilliseconds)
                throw new InvalidDataException("The activation's failure tail is outside the settings bound.");
            var frozen = new CaptureTerms(capture.FrameCadence, capture.FrameWidth, capture.FrameHeight,
                capture.JpegQuality, capture.MaxJpegBytes, capture.LeadIn, capture.ActiveProtectionMaximum,
                capture.MaxFramesPerWindow, capture.MaxWindows, capture.MaxExecutionFrames, capture.EvidenceByteBound,
                capture.RequiredReserveBytes, capture.SampleCadence, capture.MaxOwedRecords, new TimeSpan(ticks));
            return new FrozenPolicyResolution(policy.Kind, policy.Digest,
                new PolicyTerms(terms.SchemaVersion, terms.Obligations, frozen, terms.Video, terms.Admission),
                policy.InvalidReason);
        }
    }
}
