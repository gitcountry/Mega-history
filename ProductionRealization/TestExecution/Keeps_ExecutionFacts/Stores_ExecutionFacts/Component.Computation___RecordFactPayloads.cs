//◆ Encode and decode the canonical payload of each record fact this unit preserves, losslessly and deterministically.
//◆ Best-known arts: canonical length-framed encoding; exact field boundaries; lossless raw UTF-16 code units.
//◇ Minimal sufficiency: explicit per-field writes replace a serialization framework, schema registry or reflection.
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
    //◇ Both directions live in one type because a scoped memory carrier may only be handed to a private member of
    //◇ its own type; splitting the field writers across files would mean a second format implementation.
    internal static class RecordFactPayloads
    {
        //◆ The head frame of each stream carries this code; a command fact carries its CommandFactKind plus one, so
        //◆  zero can never be read as a fact kind. A code this cut does not implement decodes as not valid rather
        //◆  than as an invented fact.
        internal const int StreamHeadCode = 0;
        //◆ The exact version text of each RecordFormat, as stated in a stream's own authenticated head, and the
        //◆  format a new head is written with. Compatibility is RecordFormat's rule; these are only its wire names.
        private const string FormatFamily = "mega-record-frames/v";
        internal const string FormatId = FormatFamily + "7";
        internal const string RetainedFormatId = FormatFamily + "6";
        internal const string PriorRetainedFormatId = FormatFamily + "5";
        internal const string EarlierRetainedFormatId = FormatFamily + "4";
        internal const string EarliestFormatId = FormatFamily + "3";
        internal const RecordFormat WriteFormat = RecordFormat.V7;
        //◆ Evidence families carry their own code band, so a Commands payload can never decode as an Evidence fact
        //◆  nor the reverse, even though the two streams share one frame format and one digest chain rule.
        private const int EvidenceCodeBase = 1000;
        //◆ Marks this exact SessionDiagnostics shape. The prior shape's next byte there was Identity's own
        //◆  presence flag (0 or 1), never 2, so an older frame fails this check outright, not by chance.
        private const byte UnassignedSchemaTag = 2;

        //◇ DateTime's own range and the platform's offset rule, as constants: reading DateTime.MaxValue would run
        //◇ another type's static initializer, which a pure body does not do.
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
                    //◆ Fail closed on the stated version before any later field is read: a head this cut does not
                    //◆  own is not established, and nothing beyond it is interpreted.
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

        //◆ Every fact payload opens with the same fixed preamble: its kind code, its row identity and the terminal it
        //◆  proposes. A reader can therefore learn what a row is, and which terminal it elected, without decoding the
        //◆  body, so recovering a long stream never materialises its result and diagnostic payloads.
        //◇ The identity repeats one field the body also carries. That is the row's key, and the cost of one short
        //◇ string per row is what keeps a whole-stream replay off the fact bodies.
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

        //◆ An Evidence row opens with its own two-field preamble: the family's banded code and the identity it is
        //◆  keyed by. No terminal is written, because no Evidence family this cut records proposes one.
        //◆ No terminal is written in the preamble: a finalized fact names the basis that already decided the
        //◆  execution's terminal and proposes none of its own, so finalizing cannot move an accepted outcome.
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

        //◆ A publication fact proposes no terminal either: where a copy of this record stands says nothing about
        //◆  what the execution itself did.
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

        //◆ A gap row in the shape of the stream it is appended to, which is the only family that differs.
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

        //◆ A window's canonical payload, or a default array when this frame set cannot fit one row: encoding stops
        //◆  near the bound instead of building the whole payload only to have the append refuse it, so the caller's
        //◆  frame count does not decide how far encoding runs. The caller answers the refusal with its own capacity
        //◆  status. The bound governs the encoded row; the buffer's own capacity growth is not claimed to match it.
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

        //◆ Observed activity with no command owner, reusing the exact same Put/Take pair the Commands-side
        //◆  diagnostic fact already uses: only the preamble's own band and key space differ.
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

        //◆ The capture closure binds the exact window, still and gap sets its producer supplied, in the order
        //◆  supplied. Nothing is added, removed, sorted or deduplicated: the union is the capture owner's.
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

        //◆ Read only an Evidence row's preamble, so replaying a long Evidence stream keys each row without
        //◆  materialising its measured body.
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

        //◆ Decode one Evidence payload at its frame's sequence. Valid is false for a head frame, a Commands payload,
        //◆  an Evidence family this cut does not write, or any payload the format does not establish, so undecodable
        //◆  bytes are reported as damage and never become an empty healthy Evidence fact.
        //◆ format is what this stream's own authenticated head stated, which the caller has already read.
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
                        //◆ The frame identity a replay keys by must say what this body says: a terminal body under a
                        //◆  nonterminal marker, or either under a foreign job, is malformed and cannot read healthy.
                        if (progress != null && !string.Equals(stated, ProgressIdentity(progress)))
                            return new RecordedEvidenceDecode(false, null);
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, progress, null, null, null));
                    }
                    if (kind == EvidenceFactKind.QualifiedArtifact)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, null, TakeArtifact(reader, cap), null, null));
                    if (kind == EvidenceFactKind.InputAbsence)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, null, null, TakeAbsence(reader, cap), null));
                    if (kind == EvidenceFactKind.ResourceSample)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null,
                            TakeSample(reader, cap), null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.Window)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null,
                            TakeWindow(reader, cap), null, null, null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.Still)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null,
                            TakeStill(reader, cap), null, null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.CaptureClosed)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind,
                            TakeCaptureClosure(reader, cap), null, null, null, null, null, null, null, null, null));
                    if (kind == EvidenceFactKind.Job)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            TakeJob(reader, cap), null, null, null, null));
                    if (kind == EvidenceFactKind.SessionDiagnostics)
                        return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null, null,
                            null, null, null, null, null, TakeUnassigned(reader, cap)));
                    return DecodedEvidence(new RecordedEvidence(sequence, kind, null, null, null, null,
                        TakeGap(reader, cap, format), null, null, null, null, null));
                }
            }
            catch (InvalidDataException) { return new RecordedEvidenceDecode(false, null); }
            catch (IOException) { return new RecordedEvidenceDecode(false, null); }
        }

        //◆ The Evidence families this cut actually appends. Every other family belongs to an owed producer, so its
        //◆  code decodes as not valid rather than as an invented window, still, job or artifact.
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

        //◆ Read only the preamble: what kind of row this is, the identity it is keyed by and the terminal it proposed.
        //◆  Valid is false for a head frame, a kind this cut does not write, or a missing identity.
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

        //◆ The fact kinds this cut actually writes to Commands; any other code belongs to an owed feature and is never
        //◆  decoded into an invented fact.
        private static bool Written(int code)
        {
            return code == (int)CommandFactKind.Activation + 1 || code == (int)CommandFactKind.Admission + 1
                || code == (int)CommandFactKind.Issuance + 1 || code == (int)CommandFactKind.Result + 1
                || code == (int)CommandFactKind.Uncertainty + 1 || code == (int)CommandFactKind.Lifecycle + 1
                || code == (int)CommandFactKind.RecordingClosed + 1 || code == (int)CommandFactKind.Handoff + 1
                || code == (int)CommandFactKind.Finalized + 1 || code == (int)CommandFactKind.Publication + 1;
        }

        //◆ The command-keyed kinds: their row identity is an AdmissionId and their body is one CommandFact.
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

        //◆ Decode one Commands payload at its frame's sequence. Valid is false for a head frame, a fact kind this cut
        //◆  does not write, or any payload the format does not establish; no field is defaulted into a fact.
        //◆ format is what this stream's own authenticated head stated, which the caller has already read; it
        //◆  decides the command meaning's and its read selection's own layout and codes.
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
                        return Decoded(new RecordedCommand(sequence, kind, TakeActivation(reader, cap), null, null,
                            terminal, null, null, null, null, null, null));
                    if (kind == CommandFactKind.RecordingClosed)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal,
                            TakeClosure(reader, cap), null, null, null, null, null));
                    if (kind == CommandFactKind.Lifecycle)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, TakeLifecycle(reader, cap),
                            terminal, null, null, null, null, null, null));
                    if (kind == CommandFactKind.Handoff)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal, null,
                            TakeHandoff(reader, cap), null, null, null, null));
                    if (kind == CommandFactKind.Finalized)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal, null,
                            null, null, TakeFinalized(reader, cap), null, null));
                    if (kind == CommandFactKind.Publication)
                        return Decoded(new RecordedCommand(sequence, kind, null, null, null, terminal, null,
                            null, null, null, TakePublication(reader, cap), null));
                    return Decoded(new RecordedCommand(sequence, kind, null, TakeFact(reader, cap, format), null, terminal,
                        null, null, null, null, null, null));
                }
            }
            catch (InvalidDataException) { return new RecordedCommandDecode(false, null); }
            catch (IOException) { return new RecordedCommandDecode(false, null); }
        }

        //◆ A decoded fact is valid only when the parts its own kind requires are present, so a caller may form its
        //◆  convergence key and read its subject without a null check per field. Absent required parts are damage.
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
            //◆ A finalized row names the basis that decided this execution's terminal, so that basis is required.
            //◇ Its Evidence prefix is NOT: an execution that recorded no Evidence has none to bind, and finalizes
            //◇ with its completeness saying so. Requiring one here would make that lawful row decode as damage, and
            //◇ writing an empty one instead would be a false claim that an Evidence source exists.
            if (fact.Kind == CommandFactKind.Finalized)
                return new RecordedCommandDecode(fact.Finalized != null && fact.Finalized.Identity != null
                    && fact.Finalized.Terminal != null, fact);
            //◆ A publication row names where this record stands, so its own destination scope and the Commands
            //◆  extent it published are required. A null Evidence prefix stays lawful: an execution that recorded
            //◆  no Evidence publishes a Commands-only pair, and inventing an empty one would be a false claim.
            if (fact.Kind == CommandFactKind.Publication)
                return new RecordedCommandDecode(fact.Publication != null && fact.Publication.Identity != null
                    && fact.Publication.Commands != null, fact);
            bool admitted = fact.Command != null && fact.Command.Admission != null
                && fact.Command.Admission.Reference != null
                && fact.Command.Admission.Reference.AdmissionId != null;
            if (!admitted) return new RecordedCommandDecode(false, fact);
            if (fact.Kind == CommandFactKind.Admission) return new RecordedCommandDecode(true, fact);
            //◆ An issuance row exists only because an effect issuance was recorded, so its issuance and attempt must
            //◆  be there. A result or uncertainty row may legitimately carry none: a read-only verification, a pure
            //◆  settings command and a definite pre-dispatch unknown all complete or stay unknown without one.
            if (fact.Kind == CommandFactKind.Result || fact.Kind == CommandFactKind.Uncertainty)
                return new RecordedCommandDecode(true, fact);
            return new RecordedCommandDecode(
                fact.Command.Issuance != null && fact.Command.Issuance.AttemptId != null, fact);
        }

        //◆ The format a stated version establishes, or null for one this cut does not; each id is matched whole
        //◆  and ordinally.
        private static RecordFormat? Established(string stated)
        {
            if (string.Equals(stated, FormatId, StringComparison.Ordinal)) return RecordFormat.V7;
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

        //◆ Raw UTF-16 code units, length framed: an unpaired surrogate, a null and an empty string stay distinct and
        //◆  no encoding substitutes a replacement character.
        private static string TakeText(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            int length = TakeCount(reader, cap);
            char[] units = new char[length];
            for (int i = 0; i < length; i++) units[i] = (char)reader.ReadUInt16();
            return new string(units);
        }

        //◆ Every framed element costs at least one payload byte, so a count beyond the payload length is damage and
        //◆  is refused before any array is allocated.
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

        //◆ Refuse a coordinate pair the platform cannot represent before constructing it, so damaged bytes decode as
        //◆  invalid rather than throwing out of this codec.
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

        //◆ Written in the one layout this cut writes, which is WriteFormat's: a command fact is built only by a
        //◆  live course, and a live open is already refused on a stream stating any other format, so no older
        //◆  layout is ever asked to hold a field or a code it has no place for.
        private static void PutSelection(BinaryWriter writer, BrowserReadSelection value)
        {
            writer.Write(value != null);
            if (value == null) return;
            writer.Write((int)value.Kind);
            Put(writer, value.KeyColumn);
            Put(writer, value.RowKey);
            PutTexts(writer, value.Columns);
            Put(writer, value.AttributeName);
            //◆ The two probe texts are written only where this selection's own kind asks the predicate, so a row
            //◆  of any older kind carries not one added byte and the kind already read states their presence. A
            //◆  probe missing a side is no predicate, so it is refused rather than recorded as half of one.
            if (!Probe(value.Kind)) return;
            if (value.ProbeValue == null || value.ProbeText == null)
                throw new InvalidDataException("A recorded text probe states only one side.");
            Put(writer, value.ProbeValue);
            Put(writer, value.ProbeText);
        }

        //◆ The read kinds, the attribute-name field and the two probe texts a stream's own stated format
        //◆  establishes: V3 and V4 reach TableRow and hold no attribute name at all, V5 reaches
        //◆  ChildElementCount and holds the name but neither probe nor count, and V6 and V7 reach the two probe
        //◆  kinds and the selector count, holding the probe texts. Each format's retained bytes are therefore
        //◆  read exactly as they were written, a code
        //◆  above its own set is damage rather than a new kind, and a probe text is never sought where the
        //◆  format or the row's own kind says there is none.
        //◇ Each of the three conditions below names the RETAINED formats and lets every other fall through to
        //◇  the current set, rather than naming the current ones: a format added later then reads with this
        //◇  unit's own newest bound, which is the only one its rows can have been written under. Naming the
        //◇  current formats instead would hand the NEWEST stream the OLDEST bound and read a counted or probing
        //◇  row as damage -- silently, since it compiles either way.
        private static BrowserReadSelection TakeSelection(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            var kind = (BrowserReadKind)TakeCode(reader, format == RecordFormat.V3 || format == RecordFormat.V4
                ? (int)BrowserReadKind.TableRow
                : format == RecordFormat.V5 ? (int)BrowserReadKind.ChildElementCount
                : (int)BrowserReadKind.SelectorMatchCount);
            string keyColumn = TakeText(reader, cap);
            string rowKey = TakeText(reader, cap);
            ImmutableArray<string> columns = TakeTexts(reader, cap);
            string attributeName = format == RecordFormat.V3 || format == RecordFormat.V4
                ? null : TakeText(reader, cap);
            if (format == RecordFormat.V3 || format == RecordFormat.V4 || format == RecordFormat.V5 || !Probe(kind))
                return new BrowserReadSelection(kind, keyColumn, rowKey, columns, attributeName);
            //◆ A probe row states both sides, so an absent one here is damage rather than a half predicate: the
            //◆  writer refuses to write one, and reading one back would be reading some other row's bytes.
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
        }

        //◆ One presence flag and, when present, this vector's own length then that many canonical flag bytes.
        //◆  The length is serialized here because a recorded meaning has nothing to derive it from: it keeps the
        //◆  authored raw cells, which hold the command, the target and every other field beside the expected
        //◆  values, and it keeps no expected-values array at all. A real scalar verification records several raw
        //◆  cells and exactly one flag, so no count on this row can stand in for the vector's own. That makes
        //◆  the length the only truthful representation here, and it is not redundant with anything.
        //◇ The wire is different and keeps its own shape: an Execute frame carries the expected values
        //◇  themselves, so there the count IS derivable and serializing one would be redundant.
        //◇ A present vector of no entries is refused rather than written, exactly as a half probe is above: its
        //◇  own reader calls that shape damage, so writing one would commit a row this unit could not read back.
        private static void PutPatternFlags(BinaryWriter writer, ImmutableArray<bool> flags)
        {
            if (flags.IsDefault) { writer.Write(false); return; }
            if (flags.Length == 0)
                throw new InvalidDataException("A recorded pattern vector states no position at all.");
            writer.Write(true);
            writer.Write(flags.Length);
            for (int at = 0; at < flags.Length; at++) writer.Write(flags[at]);
        }

        //◆ The exact mirror, bounded by the same payload cap every other framed count is: a negative or
        //◆  oversized length is damage, a truncated tail is damage, a byte that is neither 0 nor 1 is damage,
        //◆  and a PRESENT vector of no flags is damage too, because a present vector always states at least one
        //◆  position. That last one matters beyond tidiness: this layout's presence byte is what tells a V7 row
        //◆  from the retained row it extends, so admitting an empty one would make an older row's next field
        //◆  readable as a vector stating nothing.
        //◇ A shape the rules owner will REFUSE is a different thing and is kept, not rejected: an admission is
        //◇  written before that rule runs, so a vector with no true entry, or one whose length does not match
        //◇  the row's expected values, reads back here exactly as it was asked for -- as a refused timeout's
        //◇  requested number does. Only a vector no writer could have produced is damage.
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

        //◆ One flag byte, exactly 0 or 1. BinaryReader.ReadBoolean admits ANY nonzero byte as true, so a damaged
        //◆  byte would read back as a plausible different vector rather than as damage. V7's own field states
        //◆  canonical bytes, so it is the one that enforces them, here, where the claim is made.
        //◇ The readers of the formats already in retained streams keep ReadBoolean unchanged: those bytes were
        //◇  written under that rule and tightening it now would reject streams that are not damaged.
        private static bool TakeFlag(BinaryReader reader)
        {
            byte value = reader.ReadByte();
            if (value > 1) throw new InvalidDataException("A framed flag byte is neither false nor true.");
            return value == 1;
        }

        //◆ The intents, the single-observation rule, the comparison and the pattern vector a stream's own stated
        //◆  format establishes: V3 and V4 reach WaitCondition and carry none of them, so a retained row derives
        //◆  exactly the defaults it was written under -- ordinary ordinal equality, not negated, not single, all
        //◆  literal -- and an appended code there is damage rather than a reinterpreted older row. V5, V6 and V7
        //◆  carry the first three; V5 reaches SetVerificationPoint while V6 and V7 reach ReplaceText; and only V7
        //◆  carries the pattern vector. No older byte is re-read as a newer field, and nothing is migrated.
        private static ProtectedCommandMeaning TakeMeaning(BinaryReader reader, int cap, RecordFormat format)
        {
            if (!reader.ReadBoolean()) return null;
            string authoredId = TakeText(reader, cap);
            int row = reader.ReadInt32();
            var intent = (CommandIntent)TakeCode(reader, format == RecordFormat.V3 || format == RecordFormat.V4
                ? (int)CommandIntent.WaitCondition : format == RecordFormat.V5 ? (int)CommandIntent.SetVerificationPoint : (int)CommandIntent.ReplaceText);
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
            //◆ The pattern vector is V7's own addition: one presence flag and, when present, its own length
            //◆  then that many flags. A V6 or earlier row states none, so it reads back all-literal from its own
            //◆  bytes and nothing of a newer field is sought in it.
            //◇ Named as the retained formats that LACK it, for the same reason the selection's bounds are: a
            //◇  format added later carries this unit's current fields, and asking for V7 by name would quietly
            //◇  read a newer row's vector as the bytes of whatever follows it.
            ImmutableArray<bool> patternFlags = format == RecordFormat.V5 || format == RecordFormat.V6
                ? default(ImmutableArray<bool>) : TakePatternFlags(reader, cap);
            return new ProtectedCommandMeaning(authoredId, row, intent, originalCommand, originalTarget, group,
                sessionId, protectedInputDigest, waitIntent, page, originalFields, collectionRowKey, effectiveTimeout,
                timeoutSource, selection, singleObservation, match, negated, patternFlags);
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

        //◆ Every observed time, typed process birth, session and own-closure field is written as given: an unknown
        //◆  participant, an absent source time or a None boundary observation stays exactly that.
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

        private static LifecycleFact TakeLifecycle(BinaryReader reader, int cap)
        {
            if (!reader.ReadBoolean()) return null;
            string identity = TakeText(reader, cap);
            var kind = (LifecycleFactKind)TakeCode(reader, 7);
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

        //◆ Diagnostics with no command owner: the format carries no command reference, so none can be invented.
        //◆ Grammar: present flag, schema tag, Identity, Session, Diagnostics, Collection, Received, Dropped,
        //◆  DroppedBytes, CountsExact, CallbacksActing, Observed. The tag refuses a pre-tag frame outright
        //◆  (see UnassignedSchemaTag); Received/Dropped/DroppedBytes/CallbacksActing refuse negative on read,
        //◆  matching the same refusal this unit's write side already applies before appending. No migration
        //◆  from an untagged frame is promised.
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

        //◆ The handoff carries the Evidence prefix it bound and the Evidence fault that explains an absent one. It
        //◆  never carries a Commands prefix, so no row's identity can depend on its own bytes.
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

        //◆ The finalized fact's own six fields, in order, from the same helpers every other family uses. No Commands
        //◆  prefix is written: the extent this row itself produces is the answer's, so putting one here would make
        //◆  the row state a digest of bytes that include the row.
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

        //◆ The publication fact's own eight fields, in order. Both prefixes are written, because a publication
        //◆  names exactly which extents it published; the raw reason text is kept as the publisher gave it.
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

        //◆ A measured quantity is its disposition and the number the observer actually supplied, written as the pair
        //◆  it is. The number is never replaced when the disposition says Absent or Unavailable, so nothing in this
        //◆  format turns a missing reading into a zero, and a reader learns from the disposition alone whether the
        //◆  number means anything.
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

        //◆ One own process's measured resources, keyed by that process's exact identity: its own pid and birth
        //◆  moment are written as given, so a recycled pid can never be read as the same participant.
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

        //◆ One observed resource tick: the machine's own busy and capacity spans are kept as the two quantities they
        //◆  are, never collapsed into the percentage beside them, and each own process keeps its own row.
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

        //◆ One promised frame exactly as its producer bound it: the caller's own relative path and content binding,
        //◆  the session it came from, both of its observed times, whether those bytes were observed or held, and its
        //◆  own sequence. The path is a declared contained relative path whose bytes the caller has already flushed;
        //◆  nothing here opens, decodes or verifies the media, and no path is normalised or registered.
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

        //◆ The window promise exactly as its producer bound it: its trigger class, obligation, profile digest, its
        //◆  own from, to and mark times, whether it was clamped, the frames it promises in the producer's order and
        //◆  the extents it declares missing. The frame set is serialized as supplied: no union is recalculated, no
        //◆  duplicate is removed and no second frame catalogue is formed, because merge belongs to the capture owner.
        //◆ Writing stops as soon as the encoded payload passes the row bound, so refusing a frame set too large for
        //◆  one row does not require encoding the whole supplied set. False means exactly that.
        //◇ This bounds the encoded row, not the heap: the check runs after each frame, so one more frame's fields are
        //◇ already written, and the buffer's own capacity growth is the platform's. No absolute allocation ceiling is
        //◇ claimed here, only that encoding stops near the bound instead of running to the caller's frame count.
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
            //◆ The lifecycle cause this window names, last because it is the field v2 added. Null is written as
            //◆  absent and read back absent, so an unestablished cause stays unestablished.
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

        //◆ One promised still: its own identity, the command it belongs to, its obligation and the one frame it
        //◆  promises, all as supplied.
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

        //◆ Completed and Irrecoverable settle a job; Pending and Processing observe one still running.
        private static bool Terminal(JobStanding standing)
        {
            return standing == JobStanding.Completed || standing == JobStanding.Irrecoverable;
        }

        //◆ A progress row's own frame identity: 't' for the one terminal slot of a job, 'n' for a nonterminal
        //◆  observation, then the raw JobId unsplit. A replay reads the class from this marker without decoding any
        //◆  body, and the id itself is never parsed, so its punctuation and non-ASCII survive untouched.
        internal static string ProgressIdentity(JobProgress progress)
        {
            return (Terminal(progress.Standing) ? "t" : "n") + progress.JobId;
        }

        //◆ One observation of a job's own work, verbatim: the attempt it belongs to, its standing, the worker and
        //◆  encoder birth identities as reported, the reason, the producer's reported output and the observation
        //◆  time. An unknown part stays unknown.
        //◇ Output is the producer's own report. Nothing here decodes or verifies the bytes it names.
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

        //◆ The producer's qualified output as reported once: its own identity, the job it belongs to when it has
        //◆  one, the command, representation and qualification rule it was judged under, its contained relative path
        //◆  and content binding, the source digest and the observation time.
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

        //◆ What a worker observed about one input frame: its path, the completed job whose output stands in for it,
        //◆  whether it is gone, still present or unreadable, the raw reason and when it was observed.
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

        //◆ The job definition's six fields verbatim: its canonical identity, the profile digest and clock domain it
        //◆  was formed under, its first and last tick, and the canonical window identities it unions, in the order
        //◆  supplied. The window set keeps a default array distinct from an empty one, so neither becomes the other.
        //◇ The merge that produced these values belongs to IWindowUnion. Nothing here regroups the windows,
        //◇ recomputes the union or forms a second identity.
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

        //◆ A degradation exactly as its producer observed it: its own typed kind, raw reason, missing extent and the
        //◆  obligation it bears against. The command reference it may name is stored as supplied and is never
        //◆  rewritten, attributed or completed here.
        //◆ V4 and later end with the origin's presence flag and, only when present, its closed code: an explicitly
        //◆  unestablished origin is a written false flag, which is a recorded fact and not an omitted field.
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

        //◆ A V4 or later row MUST carry that presence field: a payload ending before it runs off its own end and is
        //◆  reported as damage, never as an absent origin. A V3 row's origin is unestablished and is never
        //◆  reconstructed from Source, Identity or reason text.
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
        }

        private static ActivationSnapshot TakeActivation(BinaryReader reader, int cap)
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
            return new ActivationSnapshot(binding, invocationId, external, settings, policy, deadline, host, runner,
                activated, revision, TakeText(reader, cap));
        }
    }
}
