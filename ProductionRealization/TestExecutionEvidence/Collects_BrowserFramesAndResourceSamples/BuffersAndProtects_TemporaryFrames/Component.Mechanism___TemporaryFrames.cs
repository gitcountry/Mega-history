//◆ Scope: Write flushed contained JPEG files and remove only proven unpromised temporary files.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class TemporaryFrames : ITemporaryFrames, ITemporaryFrameCleanup
    {
        //◆ Invariant:    Each execution owns one JPEG folder. Stream samples use the admission mark and point
        //◆               captures use the verification row's identity. The same selective cleanup handles both.
        private const string FolderName = "frames";
        private const string NamePrefix = "frame-";
        private const string NameSuffix = ".jpg";
        private const string Digits = "0123456789abcdef";

        private readonly StorageRoot _root;
        private readonly TimeProvider _time;
        //◆ BoundInference:
        //◆   From:       A nonzero native custody count.
        //◆   Warrants:   At least one submission has not returned, so retirement is still Owed.
        private int _acting;
        private int _retired;

        internal TemporaryFrames(StorageRoot root, TimeProvider time)
        {
            _root = root;
            _time = time;
        }

        //◆ Duty:
        //◆   Actor:      The native frame owner.
        //◆   Do:         Check the original cut before submitting. Once open, write the supplied buffer whole without
        //◆               copying, flush durably, then release the handle.
        //◆ BoundInference:
        //◆   From:       The write answer.
        //◆   Warrants:   Written binds exact durable bytes. Unfinished leaves submitted durability unestablished and
        //◆               custody retained. Failed means nothing was submitted.
        public FrameWriteAnswer Write(ExecutionBinding binding,
            FrameOffer frame,
            ObservationTime representedObservation,
            byte[] validatedWriteBuffer,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (frame == null || frame.Sequence < 0)
                return Unwritten(FrameWriteStanding.Failed, "this is not an admitted stream sample");
            string stem = NamePrefix + frame.Sequence.ToString("D12", CultureInfo.InvariantCulture);
            var written = WriteBytes(binding, stem, validatedWriteBuffer, cut, cancellation);
            if (written.Standing != FrameWriteStanding.Written) return written;
            return new FrameWriteAnswer(FrameWriteStanding.Written,
                Reference(frame, representedObservation, validatedWriteBuffer, stem), null);
        }

        public FrameWriteAnswer WriteVerificationImage(ExecutionBinding binding, CommandReference command,
            VerificationStillImage image, byte[] validatedWriteBuffer, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null || command == null || command.Sequence < 0 || !ContainedName(command.AdmissionId)
                || image?.Session == null || image.Observed == null
                || binding.ExecutionId != command.ExecutionId)
                return Unwritten(FrameWriteStanding.Failed, "the verification image names no exact admitted row");
            string stem = FrameReference.VerificationImageIdentity(command);
            var written = WriteBytes(binding, stem, validatedWriteBuffer, cut, cancellation);
            if (written.Standing != FrameWriteStanding.Written) return written;
            var frame = new FrameReference(stem, FrameReference.VerificationImageRelativePath(stem),
                new ContentBinding(validatedWriteBuffer.Length, Digest(validatedWriteBuffer)),
                image.Session, image.Observed,
                image.Observed, FrameRepresentation.Observed, ~command.Sequence);
            return new FrameWriteAnswer(FrameWriteStanding.Written, frame, null);
        }

        private FrameWriteAnswer WriteBytes(ExecutionBinding binding, string stem, byte[] validatedWriteBuffer,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (binding == null || binding.Root == null || validatedWriteBuffer == null
                || !ContainedName(binding.ExecutionId) || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Unwritten(FrameWriteStanding.Failed, "this is not a complete frame request of one execution");
            if (!string.Equals(binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Unwritten(FrameWriteStanding.Failed, "the request names another storage root than the owned one");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Unwritten(FrameWriteStanding.Failed, "nothing was submitted: the cut ended first, " + before);
            string folder = Path.Combine(_root.Identity, binding.ExecutionId.ToLowerInvariant(), FolderName);
            string path = Path.Combine(folder, stem + NameSuffix);
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Raise custody before reading the retirement latch.
            //◇   Because:    Retirement sees work already acting, and work arriving after the latch submits nothing.
            Interlocked.Increment(ref _acting);
            try
            {
                if (Interlocked.CompareExchange(ref _retired, 0, 0) != 0)
                    return Unwritten(FrameWriteStanding.Failed, "this execution's temporary frames are retired");
                try { Directory.CreateDirectory(folder); }
                catch (IOException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                catch (UnauthorizedAccessException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                catch (NotSupportedException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                catch (ArgumentException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                FileStream opened;
                try { opened = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read); }
                catch (IOException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                catch (UnauthorizedAccessException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                catch (NotSupportedException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                catch (ArgumentException failure) { return Unwritten(FrameWriteStanding.Failed, failure.Message); }
                string unfinished = Submit(opened, validatedWriteBuffer);
                if (unfinished != null)
                    return Unwritten(FrameWriteStanding.Unfinished,
                        "the frame's bytes were submitted and their durability is unestablished: " + unfinished);
                return new FrameWriteAnswer(FrameWriteStanding.Written, null, null);
            }
            finally { Interlocked.Decrement(ref _acting); }
        }

        //◆ Duty:
        //◆   Actor:      The native frame owner.
        //◆   Do:         Rebuild the stream name from its sequence or the still path from its contained image name.
        //◆               Match the retained path before removal, under the original cut and before retirement.
        //◆ BoundInference:
        //◆   From:       The removal answer.
        //◆   Warrants:   Retired establishes absence and frees capacity, including a file or folder already gone.
        //◆               Degraded leaves absence and capacity unestablished.
        public CaptureAnswer Remove(ExecutionBinding binding, FrameReference frame, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null || binding.Root == null || frame == null
                || !ContainedName(binding.ExecutionId) || _root == null
                || string.IsNullOrEmpty(_root.Identity))
                return Answer(CaptureStanding.Refused, RecordFault.Invalid,
                    "this is not a frame removal request of one execution");
            if (!string.Equals(binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Answer(CaptureStanding.Refused, RecordFault.ForeignBinding,
                    "the request names another storage root than the owned one");
            bool image = frame.Sequence < 0;
            if (image && !ContainedName(frame.Identity))
                return Answer(CaptureStanding.Refused, RecordFault.Invalid,
                    "the verification image has no contained name");
            string relative = image ? FrameReference.VerificationImageRelativePath(frame.Identity)
                : FolderName + "/" + NamePrefix + frame.Sequence.ToString("D12", CultureInfo.InvariantCulture)
                    + NameSuffix;
            string name = Path.GetFileName(relative);
            if (!string.Equals(frame.RelativePath, relative, StringComparison.OrdinalIgnoreCase))
                return Answer(CaptureStanding.Refused, RecordFault.Invalid,
                    "the frame's own path is not this unit's name for its sequence");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Answer(before == CutEnd.Expired ? CaptureStanding.Expired : CaptureStanding.Cancelled,
                    RecordFault.None, "nothing was submitted: the cut ended first");
            string path = Path.Combine(_root.Identity, binding.ExecutionId.ToLowerInvariant(), FolderName, name);
            Interlocked.Increment(ref _acting);
            try
            {
                if (Interlocked.CompareExchange(ref _retired, 0, 0) != 0)
                    return Answer(CaptureStanding.Refused, RecordFault.Closed,
                        "this execution's temporary frames are retired");
                try { File.Delete(path); }
                catch (DirectoryNotFoundException)
                { return Answer(CaptureStanding.Retired, RecordFault.None, "the frame folder is already gone"); }
                catch (IOException failure)
                { return Answer(CaptureStanding.Degraded, RecordFault.IoFailure, failure.Message); }
                catch (UnauthorizedAccessException failure)
                { return Answer(CaptureStanding.Degraded, RecordFault.IoFailure, failure.Message); }
                return Answer(CaptureStanding.Retired, RecordFault.None, relative);
            }
            finally { Interlocked.Decrement(ref _acting); }
        }

        //◆ Precondition:
        //◆   Requires:   Supply exact promised membership with no acting write.
        //◆   By:         The cleanup caller.
        //◆ Duty:
        //◆   Actor:      The native frame owner.
        //◆   Do:         Delete only matching unpromised frame files beneath the owned execution. Keep both folders and
        //◆               all unrelated artifacts.
        //◆ BoundInference:
        //◆   From:       The cleanup answer.
        //◆   Warrants:   Retired establishes absence of unpromised files in the observed listing. Degraded leaves
        //◆               listing or removal unestablished. Expired or Cancelled can leave a remainder unexamined.
        //◆               Refused rejects the request.
        public CaptureAnswer RemoveUnpromised(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null || _root == null
                || string.IsNullOrEmpty(_root.Identity) || !ContainedName(activation.Binding.ExecutionId))
                return Answer(CaptureStanding.Refused, RecordFault.Invalid,
                    "this is not a cleanup request of one activated execution");
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Answer(CaptureStanding.Refused, RecordFault.ForeignBinding,
                    "the request names another storage root than the owned one");
            if (promised.IsDefault)
                return Answer(CaptureStanding.Refused, RecordFault.Unestablished,
                    "the promised membership is unestablished, so no frame may be removed");
            if (Interlocked.CompareExchange(ref _acting, 0, 0) != 0)
                return Answer(CaptureStanding.Owed, RecordFault.Busy,
                    "a temporary frame write has not returned, so no removal is authorized");
            string folder = Path.Combine(_root.Identity, activation.Binding.ExecutionId.ToLowerInvariant(),
                FolderName);
            string[] files;
            try { files = Directory.GetFiles(folder, NamePrefix + "*" + NameSuffix); }
            catch (DirectoryNotFoundException) { return Absent(folder); }
            catch (IOException failure) { return Answer(CaptureStanding.Degraded, RecordFault.IoFailure, failure.Message); }
            catch (UnauthorizedAccessException failure)
            { return Answer(CaptureStanding.Degraded, RecordFault.IoFailure, failure.Message); }
            int removed = 0;
            int retained = 0;
            int failed = 0;
            string firstFailure = null;
            for (int i = 0; i < files.Length; i++)
            {
                CutEnd end = End(cut, cancellation);
                if (end != CutEnd.None)
                    return Answer(end == CutEnd.Expired ? CaptureStanding.Expired : CaptureStanding.Cancelled,
                        RecordFault.None, Counted(removed, retained, failed) + ", "
                            + (files.Length - i).ToString(CultureInfo.InvariantCulture)
                            + " unexamined at the cut");
                if (Promised(promised, files[i]))
                {
                    retained++;
                    continue;
                }
                try
                {
                    File.Delete(files[i]);
                    removed++;
                }
                catch (IOException failure) { failed++; if (firstFailure == null) firstFailure = failure.Message; }
                catch (UnauthorizedAccessException failure)
                { failed++; if (firstFailure == null) firstFailure = failure.Message; }
            }
            if (failed > 0)
                return Answer(CaptureStanding.Degraded, RecordFault.IoFailure,
                    Counted(removed, retained, failed) + ", first failure: " + firstFailure);
            return Answer(CaptureStanding.Retired, RecordFault.None, Counted(removed, retained, failed));
        }

        public CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation,
            ImmutableArray<FrameReference> promised, MonotonicCut cut, CancellationToken cancellation)
        {
            return RemoveUnpromised(activation, promised, cut, cancellation);
        }

        //◆ Duty:
        //◆   Actor:      The native frame owner.
        //◆   Do:         Latch retirement to close submission. Report Retired only after all owned writes and removals
        //◆               actually return. Otherwise keep custody Owed; the observation cut and token do not join work.
        public CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Exchange(ref _retired, 1);
            if (Interlocked.CompareExchange(ref _acting, 0, 0) != 0)
                return Answer(CaptureStanding.Owed, RecordFault.Busy,
                    "a temporary frame write or removal has not returned");
            return Answer(CaptureStanding.Retired, RecordFault.None, "no temporary frame work is acting");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep established durability when release fails after a successful flush.
        //◇   Because:    Release failure does not undo the exact bytes already bound by that flush.
        private static string Submit(FileStream opened, byte[] bytes)
        {
            string unfinished = null;
            try
            {
                opened.Write(bytes, 0, bytes.Length);
                opened.Flush(true);
            }
            catch (IOException failure) { unfinished = failure.Message; }
            catch (UnauthorizedAccessException failure) { unfinished = failure.Message; }
            finally
            {
                try { opened.Dispose(); }
                catch (IOException) { }
            }
            return unfinished;
        }

        //◆ Invariant:    The reference binds the exact written bytes, retains original image provenance, and uses the
        //◆               caller's once-derived represented point. A held image remains a distinct Held occurrence.
        private static FrameReference Reference(FrameOffer frame, ObservationTime represented, byte[] bytes,
            string stem)
        {
            ObservedSession session = frame.Session == null ? null
                : new ObservedSession(frame.Session.SessionId, frame.Session.Occurrence);
            return new FrameReference(stem, FolderName + "/" + stem + NameSuffix,
                new ContentBinding(bytes.Length, Digest(bytes)), session, frame.Source, represented,
                frame.Kind == FrameOfferKind.HeldFrame ? FrameRepresentation.Held : FrameRepresentation.Observed,
                frame.Sequence);
        }

        private static string Digest(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes, 0, bytes.Length);
            }
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        private static bool Promised(ImmutableArray<FrameReference> promised, string file)
        {
            string relative = FolderName + "/" + Path.GetFileName(file);
            for (int i = 0; i < promised.Length; i++)
            {
                FrameReference frame = promised[i];
                if (frame == null) continue;
                if (string.Equals(frame.RelativePath, relative, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        //◆ BoundInference:
        //◆   From:       A missing frame folder under an established root.
        //◆   Warrants:   Absence is established only while that root is reachable.
        private CaptureAnswer Absent(string folder)
        {
            bool rootPresent;
            try { rootPresent = Directory.Exists(_root.Identity); }
            catch (IOException) { rootPresent = false; }
            catch (UnauthorizedAccessException) { rootPresent = false; }
            if (!rootPresent)
                return Answer(CaptureStanding.Degraded, RecordFault.Unestablished,
                    "the owned storage root could not be observed");
            return Answer(CaptureStanding.Retired, RecordFault.None, "no temporary frame folder at " + folder);
        }

        private static bool ContainedName(string executionId)
        {
            if (string.IsNullOrEmpty(executionId) || executionId.Length > 128) return false;
            for (int i = 0; i < executionId.Length; i++)
            {
                char unit = executionId[i];
                bool ordinary = (unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_';
                if (!ordinary) return false;
            }
            return true;
        }

        private static string Counted(int removed, int retained, int failed)
        {
            return "removed " + removed.ToString(CultureInfo.InvariantCulture) + ", retained promised "
                + retained.ToString(CultureInfo.InvariantCulture) + ", failed "
                + failed.ToString(CultureInfo.InvariantCulture);
        }

        private static FrameWriteAnswer Unwritten(FrameWriteStanding standing, string reason)
        {
            return new FrameWriteAnswer(standing, null, reason);
        }

        private static CaptureAnswer Answer(CaptureStanding standing, RecordFault fault, string reason)
        {
            return new CaptureAnswer(standing, null, fault, reason);
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
