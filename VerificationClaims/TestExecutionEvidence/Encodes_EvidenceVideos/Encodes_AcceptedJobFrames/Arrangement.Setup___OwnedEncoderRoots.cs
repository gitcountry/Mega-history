//◆ Scope: Owns the fresh source and scratch directories one encoder case addresses, and removes only them.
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
    //◆ Invariant:    The case owns one GUID-named process-TEMP tree with source and scratch as sibling roots. Separate
    //◆               roots distinguish source refusal from scratch refusal. Cleanup stays within the owned tree.
    internal sealed class OwnedEncoderRootsSetup : IDisposable
    {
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

        internal string Owned { get; }
        internal string Source { get; }
        internal string Scratch { get; }
        internal StorageRoot SourceRoot { get; }

        internal string UncreatedUnderOwned(string stem)
        {
            return System.IO.Path.Combine(Owned, stem + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        internal string ScratchLocator(string name)
        {
            return System.IO.Path.Combine(Scratch, name);
        }

        internal string WriteOwnedFile(string fullPath, byte[] bytes)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, bytes);
            return fullPath;
        }

        internal string InExecution(string executionId, string relativePath)
        {
            return System.IO.Path.Combine(Source, executionId.ToLowerInvariant(), relativePath);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Write a case-owned JPEG with distinct flat color quadrants.
        //◇   Because:    Independent decoding can distinguish the frames, and the binding comes from the bytes actually
        //◇               written.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Fill the exact byte shortfall with legal JPEG comment segments immediately after SOI.
        //◇   Because:    A decoder skips the comments. Trailing padding depends on provider tolerance. Refuse an
        //◇               oversized drawing or a shortfall that cannot cover the four-byte segment minimum.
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

        //◆ Invariant:    Compute exact length and lowercase SHA-256 independently from the case's actual bytes.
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

        internal static bool FilePresent(string fullPath)
        {
            return File.Exists(fullPath);
        }

        internal static bool DirectoryPresent(string fullPath)
        {
            return Directory.Exists(fullPath);
        }

        //◆ Precondition:
        //◆   Requires:   A real-time provider when the case starts the native thread. A manual clock is sufficient for
        //◆               pre-native refusals.
        //◆   By:         The case.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the encoder's own clock for its cleanup cut.
        //◇   Because:    An unadvanced manual clock cannot bound a join of a started owner.
        internal MediaFoundationEncoder OwnedEncoder(TimeProvider time, IJpegFramingRules jpeg, string scratchRoot = null)
        {
            var encoder = new MediaFoundationEncoder(SourceRoot, scratchRoot ?? Scratch, jpeg, time);
            _owned.Add(encoder);
            _clocks.Add(time);
            return encoder;
        }

        //◆ Invariant:    The arrangement owns independent decoders and observes their release and platform shutdown on
        //◆               every path.
        internal IndependentNv12Decoder OwnedDecoder()
        {
            var decoder = new IndependentNv12Decoder();
            _decoders.Add(decoder);
            return decoder;
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Stop each registered thread before settling. The arrangement joins it or reports it still
        //◆               registered as live custody.
        internal void OwnedThread(Thread thread, string what)
        {
            _threads.Add(thread);
            _threadNames.Add(what);
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Retire each encoder on an independent cleanup cut and join each registered thread. Attempt
        //◆               every decoder release and shutdown. Keep and report owners with unconfirmed retirement so a
        //◆               later pass can observe them.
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

        //◆ Duty:
        //◆   Actor:      The case cleanup boundary.
        //◆   Do:         Attempt retirement and joins before directory removal. Keep the owned tree while native
        //◆               custody is unsettled. Rethrow a primary fault with its stack if cleanup settles, aggregate it
        //◆               with unsettled cleanup otherwise, and report cleanup alone when the case body succeeded.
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

        //◆ Duty:
        //◆   Actor:      Dispose.
        //◆   Do:         Retry retirement and keep the tree if custody is unresolved. Report failures when Settle never
        //◆               ran, leaving an already reported primary and cleanup intact.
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
