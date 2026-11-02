//◆ Write flushed contained JPEG files and remove only proven unpromised temporary files.
//◆ Best-known arts: flush before promise; exact content binding; explicit native custody.
//◇ Minimal sufficiency: ordinary per-execution files replace persistent candidate or deletion ledgers.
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
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class TemporaryFrames : ITemporaryFrames, ITemporaryFrameCleanup
    {
        //◆ One execution's own frame folder and one file per accepted observation. The name carries the
        //◆  stream's own increasing admission mark, so this unit mints no second identity and two frames of one
        //◆  execution can never collide.
        private const string FolderName = "frames";
        private const string NamePrefix = "frame-";
        private const string NameSuffix = ".jpg";
        private const string Digits = "0123456789abcdef";

        private readonly StorageRoot _root;
        private readonly TimeProvider _time;
        //◆ Nonzero while one of this unit's own native frame submissions has not returned. Retirement reports
        //◆  Owed until it is zero, so a requested stop is never reported as ended custody.
        private int _acting;
        private int _retired;

        internal TemporaryFrames(StorageRoot root, TimeProvider time)
        {
            _root = root;
            _time = time;
        }

        //◆ One frame, one submission sequence: the folder, the open, the write and the durable flush, with the
        //◆  supplied buffer submitted whole and never copied again. The original cut is checked before anything
        //◆  is submitted; after the handle is open, the write, the flush and the release are that submission's
        //◆  owned completion and run to their end, so no later caller inherits half a frame.
        //◆ Outcomes: Written binds the exact durable bytes; Unfinished means the bytes were submitted and their
        //◆  durability is unestablished, which keeps this unit's custody until retirement; Failed means nothing
        //◆  was submitted.
        public FrameWriteAnswer Write(ExecutionBinding binding,
            FrameOffer frame,
            ObservationTime representedObservation,
            byte[] validatedWriteBuffer,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null || binding.Root == null || frame == null || validatedWriteBuffer == null
                || frame.Sequence < 0 || !ContainedName(binding.ExecutionId)
                || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Unwritten(FrameWriteStanding.Failed, "this is not a complete frame request of one execution");
            if (!string.Equals(binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Unwritten(FrameWriteStanding.Failed, "the request names another storage root than the owned one");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Unwritten(FrameWriteStanding.Failed, "nothing was submitted: the cut ended first, " + before);
            string folder = Path.Combine(_root.Identity, binding.ExecutionId.ToLowerInvariant(), FolderName);
            string stem = NamePrefix + frame.Sequence.ToString("D12", CultureInfo.InvariantCulture);
            string path = Path.Combine(folder, stem + NameSuffix);
            //◇ The custody count is raised before the first submission and the retirement latch is read after
            //◇ it, so a write that is already acting cannot be lost by a concurrent retirement, and a write
            //◇ that arrives after the latch submits nothing.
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
                return new FrameWriteAnswer(FrameWriteStanding.Written,
                    Reference(frame, representedObservation, validatedWriteBuffer, stem), null);
            }
            finally { Interlocked.Decrement(ref _acting); }
        }

        //◆ Removes exactly this one frame's own file, as rolling eviction, in one submission bound by the same
        //◆  original cut. Retired is the established absence that alone frees capacity, a file already gone or
        //◆  a folder already gone included, both being determinate answers. A denied or failed removal is
        //◆  Degraded, leaving the absence unestablished, so nothing may be freed from it. Nothing is submitted
        //◆  once the cut has ended or after retirement.
        //◆ The name is rebuilt from the frame's own sequence by this unit's rule and must equal the frame's own
        //◆  relative path, so no foreign reference can direct a deletion outside the owned frame folder.
        public CaptureAnswer Remove(ExecutionBinding binding, FrameReference frame, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null || binding.Root == null || frame == null || frame.Sequence < 0
                || !ContainedName(binding.ExecutionId) || _root == null
                || string.IsNullOrEmpty(_root.Identity))
                return Answer(CaptureStanding.Refused, RecordFault.Invalid,
                    "this is not a frame removal request of one execution");
            if (!string.Equals(binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Answer(CaptureStanding.Refused, RecordFault.ForeignBinding,
                    "the request names another storage root than the owned one");
            string name = NamePrefix + frame.Sequence.ToString("D12", CultureInfo.InvariantCulture) + NameSuffix;
            string relative = FolderName + "/" + name;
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

        //◆ Removes only this execution's own frame files that no supplied promised frame names, under the owned
        //◆  root and by this unit's own name pattern: the execution folder, the frames folder and every other
        //◆  artifact beneath them are left exactly as they are. A missing promised set is refused, because
        //◆  unknown membership never authorizes a deletion, and an acting frame write refuses it as well.
        //◆ Outcomes: Retired removed every unpromised file it observed; Degraded observed a failed removal or
        //◆  an indeterminate listing; Expired or Cancelled stopped at the cut with files still unexamined;
        //◆  Refused rejected the request itself.
        public CaptureAnswer RemoveUnpromised(ActivationSnapshot activation, ImmutableArray<FrameReference> promised,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || _root == null
                || string.IsNullOrEmpty(_root.Identity) || !ContainedName(activation.Binding.ExecutionId))
                return Answer(CaptureStanding.Refused, RecordFault.Invalid,
                    "this is not a cleanup request of one activated execution");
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

        //◆ The later writer's own cleanup entry is the same selective removal, so a recovery composes it
        //◆  without a sink, a pool state or any capture.
        public CaptureAnswer RemoveUnpromisedFrames(ActivationSnapshot activation,
            ImmutableArray<FrameReference> promised, MonotonicCut cut, CancellationToken cancellation)
        {
            return RemoveUnpromised(activation, promised, cut, cancellation);
        }

        //◆ Latches the retirement so nothing further is submitted, then answers the actual custody: Retired
        //◆  only once this unit's own native frame work has returned, otherwise Owed with that fact. The
        //◆  acting count covers a frame removal exactly as it covers a write, so an unreturned eviction keeps
        //◆  custody owed too. A lapsed cut or a withdrawn caller bounds a caller's wait, never this custody,
        //◆  and this call joins nothing: a later call answers Retired once the acting work has actually ended.
        public CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Exchange(ref _retired, 1);
            if (Interlocked.CompareExchange(ref _acting, 0, 0) != 0)
                return Answer(CaptureStanding.Owed, RecordFault.Busy,
                    "a temporary frame write or removal has not returned");
            return Answer(CaptureStanding.Retired, RecordFault.None, "no temporary frame work is acting");
        }

        //◆ Returns null once these bytes are durable; otherwise the reason their durability is unestablished.
        //◇ A release that fails after a successful durable flush does not unmake the frame: the bytes are
        //◇ already bound, and reporting them unwritten would discard established evidence.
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

        //◆ Binds the frame to exactly the bytes written. Source keeps the image's original provenance tuple
        //◆  unchanged, including an unknown or old production time; Represented is the caller's once-derived
        //◆  local sample point, taken as given so the written reference and the caller's refusal summary cannot
        //◆  drift apart. A held frame stays a distinct Held occurrence, never a fresh image.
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

        //◆ An absent frame folder is free only beneath a root that is actually there; an unreachable root
        //◆  leaves the fact unestablished instead of reporting a clean removal.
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

        //◆ Only this unit's own folder names are formed, so a separator, a drive or a relative segment in the
        //◆  execution identity is refused before any path is built.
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
