//◆ Owns the fresh source and scratch directories one encoder case addresses, and removes only them.
//◆ Best-known arts: per-case filesystem isolation; owner-driven cleanup; absolute process-local paths.
//◇ Minimal sufficiency: two owned roots and plain file writes; no generic media or fixture platform.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Under the process TEMP directory with a fresh GUID name, so concurrent cases and runs never share a
    //◆  path; only this owned directory is ever removed. The names stay short because the encoder refuses a locator
    //◆  that is not a full path and the owner thread writes real files under them.
    //◆ `Source` is the storage root a job's execution folder hangs under; `Scratch` is the configured scratch
    //◆  root. They are siblings, never nested, so a case can tell a source refusal from a scratch refusal.
    internal sealed class OwnedEncoderRootsSetup : IDisposable
    {
        //◆ A real-time bound for owned retirement only, kept separate from any product cut a case drives.
        private static readonly TimeSpan RetirementBound = TimeSpan.FromSeconds(30);
        private readonly List<MediaFoundationEncoder> _owned = new List<MediaFoundationEncoder>(4);
        private readonly List<TimeProvider> _clocks = new List<TimeProvider>(4);
        private readonly List<IndependentNv12Decoder> _decoders = new List<IndependentNv12Decoder>(2);
        private readonly List<Thread> _threads = new List<Thread>(2);
        private readonly List<string> _threadNames = new List<string>(2);
        private readonly List<string> _cleanupFaults = new List<string>(4);
        private bool _settled;

        internal OwnedEncoderRootsSetup()
        {
            Owned = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mega-enc-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            Source = System.IO.Path.Combine(Owned, "src");
            Scratch = System.IO.Path.Combine(Owned, "scr");
            Directory.CreateDirectory(Source);
            Directory.CreateDirectory(Scratch);
            SourceRoot = new StorageRoot(Source);
        }

        //◆ The one directory this case owns; both roots are inside it and nothing above it is ever touched.
        internal string Owned { get; }
        internal string Source { get; }
        internal string Scratch { get; }
        internal StorageRoot SourceRoot { get; }

        //◆ A full path under the owned directory that nothing has created yet, so a case can observe an
        //◆  actual creation rather than a pre-existing name.
        internal string UncreatedUnderOwned(string stem)
        {
            return System.IO.Path.Combine(Owned, stem + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        //◆ A full path under the configured scratch root, created only when a case or the subject writes it.
        internal string ScratchLocator(string name)
        {
            return System.IO.Path.Combine(Scratch, name);
        }

        //◆ Writes an actual case-owned file and returns its full path; the directory is created first so the
        //◆  write itself is never the thing under test.
        internal string WriteOwnedFile(string fullPath, byte[] bytes)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, bytes);
            return fullPath;
        }

        //◆ A full path inside one execution's own folder of the owned source root, which is where this
        //◆  component resolves an execution-relative published locator and an accepted frame's own name.
        internal string InExecution(string executionId, string relativePath)
        {
            return System.IO.Path.Combine(Source, executionId.ToLowerInvariant(), relativePath);
        }

        //◆ Writes an actual fresh JPEG the case owns and returns its exact bytes, so the case binds the
        //◆  frame to the bytes it wrote and the encoder decodes a real image rather than a donated specimen.
        //◆ Two flat quadrants of distinct colour, which is enough for a real encoder to accept and enough
        //◆  for an independent decode to tell one frame from another without this arrangement asserting anything.
        internal byte[] WriteOwnedJpeg(string fullPath, int width, int height, Color left, Color right)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath));
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics drawing = Graphics.FromImage(bitmap))
                using (var leftBrush = new SolidBrush(left))
                using (var rightBrush = new SolidBrush(right))
                {
                    drawing.FillRectangle(leftBrush, 0, 0, width / 2, height);
                    drawing.FillRectangle(rightBrush, width / 2, 0, width - width / 2, height);
                }
                ImageCodecInfo jpeg = null;
                foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
                    if (codec.FormatID == ImageFormat.Jpeg.Guid) jpeg = codec;
                using (var terms = new EncoderParameters(1))
                {
                    terms.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 70L);
                    bitmap.Save(fullPath, jpeg, terms);
                }
            }
            return File.ReadAllBytes(fullPath);
        }

        //◆ Writes an actual case-owned JPEG whose file is EXACTLY `totalBytes` long and returns those bytes, so
        //◆  a case can address the frozen capture byte bound itself and the one byte beyond it.
        //◆ The shortfall is carried by JPEG comment segments placed directly after SOI, each at most the
        //◆  format's own 65533-byte payload. A decoder skips them, so the file stays a decodable image of the
        //◆  drawn quadrants rather than an image with trailing bytes a provider may or may not tolerate.
        //◆ Refuses rather than approximating: the drawn image must already fit, and the shortfall must leave
        //◆  every segment its own four-byte minimum, so no case is handed a file of the wrong length.
        internal byte[] WriteOwnedJpegOfExactly(string fullPath, int totalBytes, int width, int height,
            Color left, Color right)
        {
            const int MostPerSegment = 65537;
            byte[] drawn = WriteOwnedJpeg(fullPath, width, height, left, right);
            if (drawn.Length < 2 || drawn[0] != 0xFF || drawn[1] != 0xD8)
                throw new InvalidOperationException("the drawn JPEG does not open with SOI, so no comment "
                    + "segment can be inserted into it");
            int shortfall = totalBytes - drawn.Length;
            if (shortfall < 0 || (shortfall > 0 && shortfall < 4))
                throw new InvalidOperationException("a " + drawn.Length + " byte drawn JPEG cannot be padded to "
                    + totalBytes + " bytes by whole comment segments");
            var padded = new byte[totalBytes];
            padded[0] = 0xFF;
            padded[1] = 0xD8;
            int at = 2;
            int remaining = shortfall;
            for (int segments = (shortfall + MostPerSegment - 1) / MostPerSegment; segments > 0; segments--)
            {
                int size = (remaining + segments - 1) / segments;
                padded[at] = 0xFF;
                padded[at + 1] = 0xFE;
                padded[at + 2] = (byte)((size - 2) >> 8);
                padded[at + 3] = (byte)(size - 2);
                at += size;
                remaining -= size;
            }
            Array.Copy(drawn, 2, padded, at, drawn.Length - 2);
            File.WriteAllBytes(fullPath, padded);
            return padded;
        }

        //◆ The case's own independent length and lowercase SHA-256 of actual bytes, computed here and never
        //◆  taken from the subject, so a returned binding is compared with a separately established fact.
        internal static string Digest(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var text = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) text.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        //◆ A determinate answer about one exact name: present as a file, present as a directory, or absent.
        internal static bool FilePresent(string fullPath)
        {
            return File.Exists(fullPath);
        }

        internal static bool DirectoryPresent(string fullPath)
        {
            return Directory.Exists(fullPath);
        }

        //◆ Hands out an encoder this arrangement then OWNS, so its native owner thread is ended on every
        //◆  path out of the case, an assertion failure included. Deleting a directory is not a thread join.
        //◆ A case that lets this encoder start its owner thread must give it a real-time provider: the
        //◆  retirement below is bounded by a cut stamped on this very provider, and a manual clock that nothing
        //◆  advances would leave that bound unreachable. A case that only drives refusals may pass its manual
        //◆  clock, because such an owner never starts a thread and retires without waiting at all.
        internal MediaFoundationEncoder OwnedEncoder(TimeProvider time, IJpegFramingRules jpeg, string scratchRoot = null)
        {
            var encoder = new MediaFoundationEncoder(SourceRoot, scratchRoot ?? Scratch, jpeg, time);
            _owned.Add(encoder);
            _clocks.Add(time);
            return encoder;
        }

        //◆ Hands out an independent Media Foundation decoder this arrangement then OWNS, so its own platform
        //◆  startup, reader and media types are released on every path out of the case and every result of that
        //◆  release is observed. An oracle's own native resources are native custody like any other.
        internal IndependentNv12Decoder OwnedDecoder()
        {
            var decoder = new IndependentNv12Decoder();
            _decoders.Add(decoder);
            return decoder;
        }

        //◆ Registers a thread this case started, so cleanup actually observes its end. The case must have
        //◆  stopped it before settling; this only joins and reports. A thread that does not join is RECORDED and
        //◆  stays registered, because a background flag is not retirement and an unjoined thread is live custody.
        internal void OwnedThread(Thread thread, string what)
        {
            _threads.Add(thread);
            _threadNames.Add(what);
        }

        //◆ Records something the case itself observed about its own cleanup, so it reaches the one boundary
        //◆  that reports primary and cleanup together instead of being thrown over the primary.
        internal void ReportCleanupFault(string fault)
        {
            _cleanupFaults.Add(fault);
        }

        //◆ Attempts to end every owned native thread with its own bounded cut, independently of the product
        //◆  cut a case was exercising. A retirement that does not answer Retired, or that throws, is RECORDED and
        //◆  its owner STAYS REGISTERED: unsettled native custody remains observable and is retried by the next
        //◆  attempt, so nothing is released on the strength of an answer that was never Retired.
        //◆ Every independent decoder's own releases and platform shutdown are attempted too, and every
        //◆  registered thread is actually joined within the same bound, so no owned native resource and no owned
        //◆  thread is left on the strength of an unobserved outcome.
        //◆ Idempotent, so Settle calls it and Dispose calls it again as the failure-safe net.
        internal void RetireOwned()
        {
            for (int i = _decoders.Count - 1; i >= 0; i--)
            {
                string[] faults;
                try { faults = _decoders[i].Release(); }
                catch (Exception failure)
                {
                    _cleanupFaults.Add("independent decoder " + i + " release threw: " + failure.Message);
                    continue;
                }
                for (int f = 0; f < faults.Length; f++) _cleanupFaults.Add(faults[f]);
                //◆ A decoder that still holds native custody it could not establish as released STAYS
                //◆  registered, so the owned directory is kept and the unresolved custody keeps reporting
                //◆  itself. Returning fault text is not the same as having let the resource go.
                if (_decoders[i].Unsettled())
                    _cleanupFaults.Add("independent decoder " + i + " still holds unresolved native custody");
                else _decoders.RemoveAt(i);
            }
            for (int i = _threads.Count - 1; i >= 0; i--)
            {
                bool joined = false;
                try { joined = _threads[i].Join(RetirementBound); }
                catch (Exception failure)
                {
                    _cleanupFaults.Add("owned thread " + _threadNames[i] + " join threw: " + failure.Message);
                }
                if (joined) { _threads.RemoveAt(i); _threadNames.RemoveAt(i); }
                else _cleanupFaults.Add("owned thread " + _threadNames[i] + " did not join within its bound");
            }
            for (int i = _owned.Count - 1; i >= 0; i--)
            {
                bool settled = false;
                try
                {
                    EncoderRetirement answer = _owned[i].Retire(
                        new MonotonicCut(_clocks[i].GetTimestamp(), RetirementBound), CancellationToken.None);
                    settled = answer.Status == EncoderRetirementStatus.Retired;
                    if (!settled) _cleanupFaults.Add("owned encoder " + i + " did not retire: " + answer.Status);
                }
                catch (Exception failure)
                {
                    _cleanupFaults.Add("owned encoder " + i + " retirement threw: " + failure.Message);
                }
                if (settled) { _owned.RemoveAt(i); _clocks.RemoveAt(i); }
            }
        }

        //◆ What owned cleanup actually observed, in order. Never emptied by a failed attempt.
        internal string[] CleanupFaults()
        {
            return _cleanupFaults.ToArray();
        }

        //◆ How many owners still hold native custody this arrangement could not settle.
        internal int UnsettledOwners()
        {
            return _owned.Count;
        }

        //◆ The case's own cleanup boundary, called with whatever its body threw, so the primary fault and
        //◆  the cleanup evidence are reported TOGETHER and neither hides the other:
        //◆  - retirement is attempted and joined first, because deleting a directory is not a thread join and
        //◆    never stands in for one;
        //◆  - the owned directory is removed only once no owner holds unsettled custody. Removing it under a
        //◆    retained handle would either fail or destroy the evidence, so unsettled custody is reported and
        //◆    the directory is deliberately kept;
        //◆  - a primary fault is rethrown with its own stack when cleanup settled, aggregated with the cleanup
        //◆    evidence when it did not, and cleanup alone is thrown when the body succeeded.
        //◆ Nothing here turns an unconfirmed custody or a failed removal into a pass.
        internal void Settle(Exception primary)
        {
            _settled = true;
            RetireOwned();
            if (_owned.Count != 0 || _threads.Count != 0 || _decoders.Count != 0)
                _cleanupFaults.Add("owned directory kept at " + Owned + " because " + _owned.Count
                    + " encoder(s), " + _decoders.Count + " independent decoder(s) and " + _threads.Count
                    + " thread(s) still hold unsettled custody");
            else
            {
                try
                {
                    if (Directory.Exists(Owned)) Directory.Delete(Owned, true);
                }
                catch (Exception failure)
                {
                    _cleanupFaults.Add("owned directory removal failed: " + failure.Message);
                }
            }
            if (_cleanupFaults.Count == 0)
            {
                if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
                return;
            }
            var cleanup = new InvalidOperationException("owned cleanup did not settle: "
                + string.Join(" | ", _cleanupFaults.ToArray()));
            if (primary != null)
                throw new AggregateException("the case failed and its owned cleanup did not settle", primary, cleanup);
            throw cleanup;
        }

        //◆ The failure-safe net, not the reporting boundary: it attempts retirement again so no owner thread
        //◆  is left admitted when a case left early, and it keeps the owned directory whenever custody is still
        //◆  unsettled. It throws only when no case boundary settled at all, because then nothing else would
        //◆  report the evidence; otherwise Settle has already reported and this must not throw over it.
        public void Dispose()
        {
            RetireOwned();
            if (_owned.Count == 0 && _threads.Count == 0 && _decoders.Count == 0)
            {
                try
                {
                    if (Directory.Exists(Owned)) Directory.Delete(Owned, true);
                }
                catch (Exception failure)
                {
                    _cleanupFaults.Add("owned directory removal failed: " + failure.Message);
                }
            }
            if (!_settled)
                throw new InvalidOperationException("this case never settled its owned cleanup; observed: "
                    + (_cleanupFaults.Count == 0 ? "nothing" : string.Join(" | ", _cleanupFaults.ToArray())));
        }
    }
}
