//◆ Scope: Own bounded UTF-8 file reads, directory enumerators, path admission and every unclosed native handle.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Microsoft.Win32.SafeHandles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles : ICatalogueInputs
    {
        private readonly TimeProvider time;
        private readonly object gate = new object();
        private readonly List<IDisposable> retained = new List<IDisposable>();
        private int acting;
        private bool closed;
        private bool retiring;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder name, uint size, uint flags);

        internal CatalogueFiles(TimeProvider time)
        { this.time = time ?? throw new ArgumentNullException("time"); }

        public CatalogueConfigurationAnswer Configuration(string text, string homesFile)
        { return DecodeConfiguration(text, homesFile); }

        public CatalogueParsedReport Report(string text, CatalogueReportKind kind, bool results, int maximumTests)
        { return DecodeReport(text, kind, results, maximumTests); }

        public CataloguePath Resolve(string root, string path, bool contained, MonotonicCut cut, CancellationToken cancellation,
            string sourceClass = null, string sourcePrefix = null, string sourceExtension = null)
        {
            bool acting = false;
            try
            {
                CatalogueReadStatus status = End(cut, cancellation);
                if (status != CatalogueReadStatus.Established) return new CataloguePath(null, "the input cut ended", null, status);
                if (path == null && sourcePrefix != null && sourceExtension != null && !string.IsNullOrEmpty(sourceClass))
                    path = Path.Combine(sourcePrefix, sourceClass.Replace('.', Path.DirectorySeparatorChar) + sourceExtension);
                if (string.IsNullOrEmpty(path)) return new CataloguePath(null, "the file location is missing", null, CatalogueReadStatus.Unavailable);
                if (DriveRelative(path)) return new CataloguePath(null, "drive-relative or current-drive paths are unsupported", null, CatalogueReadStatus.Refused);
                string full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(root, path));
                string relative = null;
                if (contained)
                {
                    string home = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (!full.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        return new CataloguePath(null, "the source location leaves its admitted home", null, CatalogueReadStatus.Refused);
                    relative = full.Substring(home.Length + 1).Replace('\\', '/');
                }
                if (contained) return new CataloguePath(full, null, relative);
                if (!Admit()) return new CataloguePath(null, "the input reader is retired", null, CatalogueReadStatus.Refused);
                acting = true;
                bool directory = (File.GetAttributes(full) & FileAttributes.Directory) != 0;
                status = End(cut, cancellation);
                return status == CatalogueReadStatus.Established ? new CataloguePath(full, null, relative, status, directory)
                    : new CataloguePath(null, "the location observation completed after its cut", null, status);
            }
            catch (ArgumentException) { return new CataloguePath(null, "the file location is invalid", null, CatalogueReadStatus.Refused); }
            catch (NotSupportedException) { return new CataloguePath(null, "the file location is unsupported", null, CatalogueReadStatus.Refused); }
            catch (IOException) { return LocationFailure("the file location is unavailable", cut, cancellation); }
            catch (UnauthorizedAccessException) { return LocationFailure("the file location is not readable", cut, cancellation); }
            finally { if (acting) Release(null); }
        }

        public CatalogueFile Read(string path, string admittedRoot, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CatalogueReadStatus status = End(cut, cancellation);
            if (status != CatalogueReadStatus.Established) return Unread(status, path, "the input cut ended");
            if (maximumBytes < 1 || maximumBytes > int.MaxValue)
                return Unread(CatalogueReadStatus.Refused, path, "the file byte bound is invalid");
            if (!Admit()) return Unread(CatalogueReadStatus.Refused, path, "the input reader is retired");
            FileStream file = null;
            long consumed = 0;
            try
            {
                file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (admittedRoot != null && !InsideHome(file, admittedRoot))
                    return Unread(CatalogueReadStatus.Unavailable, path, "the opened source location is not under the home path as written");
                if (file.Length > maximumBytes) return Unread(CatalogueReadStatus.Refused, path, "the input exceeds the byte bound");
                using (var bytes = new MemoryStream())
                {
                    var buffer = new byte[8192];
                    while (true)
                    {
                        status = End(cut, cancellation);
                        if (status != CatalogueReadStatus.Established) return Unread(status, path, "the input cut ended");
                        int read = file.Read(buffer, 0, buffer.Length);
                        consumed += read;
                        if (read == 0) break;
                        if (bytes.Length + read > maximumBytes)
                            return Unread(CatalogueReadStatus.Refused, path, "the input exceeds the byte bound");
                        bytes.Write(buffer, 0, read);
                    }
                    byte[] captured = bytes.ToArray();
                    string text = new UTF8Encoding(false, true).GetString(captured);
                    if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
                    string digest;
                    using (SHA256 sha = SHA256.Create())
                        digest = BitConverter.ToString(sha.ComputeHash(captured)).Replace("-", "").ToLowerInvariant();
                    status = End(cut, cancellation);
                    return status == CatalogueReadStatus.Established
                        ? new CatalogueFile(status, path, text, captured.Length, digest, null)
                        : Unread(status, path, "the input completed after its cut");
                }
            }
            catch (DecoderFallbackException) { return Unread(CatalogueReadStatus.Unavailable, path, "the input is not strict UTF-8", consumed); }
            catch (IOException) { return Unread(CatalogueReadStatus.Unavailable, path, "the input file is unavailable", consumed); }
            catch (UnauthorizedAccessException) { return Unread(CatalogueReadStatus.Unavailable, path, "the input file is not readable", consumed); }
            catch (ArgumentException) { return Unread(CatalogueReadStatus.Refused, path, "the input file path is invalid", consumed); }
            catch (NotSupportedException) { return Unread(CatalogueReadStatus.Refused, path, "the input file path is unsupported", consumed); }
            finally { Release(file); }
        }

        public CatalogueDirectory Enumerate(string path, int maximumEntries, MonotonicCut cut,
            CancellationToken cancellation)
        {
            CatalogueReadStatus status = End(cut, cancellation);
            if (status != CatalogueReadStatus.Established) return Unlisted(status, "the input cut ended");
            if (maximumEntries < 1) return Unlisted(CatalogueReadStatus.Refused, "the entry bound is invalid");
            if (!Admit()) return Unlisted(CatalogueReadStatus.Refused, "the input reader is retired");
            IEnumerator<string> names = null;
            int visited = 0;
            try
            {
                var entries = ImmutableArray.CreateBuilder<CatalogueDirectoryEntry>();
                names = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
                while (true)
                {
                    status = End(cut, cancellation);
                    if (status != CatalogueReadStatus.Established) return Unlisted(status, "the input cut ended");
                    if (!names.MoveNext()) break;
                    visited++;
                    if (entries.Count >= maximumEntries)
                        return Unlisted(CatalogueReadStatus.Refused, "the directory exceeds the entry bound", visited);
                    string full = names.Current;
                    FileAttributes attributes = File.GetAttributes(full);
                    entries.Add(new CatalogueDirectoryEntry(full, Path.GetFileName(full),
                        (attributes & FileAttributes.Directory) != 0, (attributes & FileAttributes.ReparsePoint) != 0));
                }
                status = End(cut, cancellation);
                return status == CatalogueReadStatus.Established
                    ? new CatalogueDirectory(status, entries.ToImmutable(), null, visited) : Unlisted(status, "the input completed after its cut", visited);
            }
            catch (IOException) { return Unlisted(CatalogueReadStatus.Unavailable, "the input directory is unavailable", visited); }
            catch (UnauthorizedAccessException) { return Unlisted(CatalogueReadStatus.Unavailable, "the input directory is not readable", visited); }
            finally { Release(names); }
        }

        //◆ Invariant: Admission closes before retirement checks; no native read or close runs while the gate is held.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            IDisposable[] held;
            lock (this.gate)
            {
                this.closed = true;
                if (this.retiring) return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure);
                this.retiring = true;
                held = this.retained.ToArray();
            }
            try
            {
                foreach (IDisposable item in held)
                    if (Close(item)) lock (this.gate) this.retained.Remove(item);
            }
            finally { lock (this.gate) this.retiring = false; }
            lock (this.gate)
                return this.acting == 0 && this.retained.Count == 0
                    ? new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None)
                    : new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure);
        }

        private bool Admit()
        { lock (this.gate) { if (this.closed) return false; this.acting++; return true; } }

        private void Release(IDisposable item)
        {
            bool released = item == null;
            try { if (item != null) released = Close(item); }
            finally { lock (this.gate) { if (!released) this.retained.Add(item); this.acting--; } }
        }

        private static bool Close(IDisposable item)
        {
            try { item.Dispose(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private CatalogueReadStatus End(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(this.time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            return end == CutEnd.Expired ? CatalogueReadStatus.Expired
                : end == CutEnd.Withdrawn ? CatalogueReadStatus.Cancelled : CatalogueReadStatus.Established;
        }

        private CataloguePath LocationFailure(string reason, MonotonicCut cut, CancellationToken cancellation)
        {
            CatalogueReadStatus status = End(cut, cancellation);
            return new CataloguePath(null, reason, null,
                status == CatalogueReadStatus.Established ? CatalogueReadStatus.Unavailable : status);
        }

        private static CatalogueFile Unread(CatalogueReadStatus status, string path, string reason, long consumed = 0)
        { return new CatalogueFile(status, path, null, consumed, null, reason); }

        private static CatalogueDirectory Unlisted(CatalogueReadStatus status, string reason, int visited = 0)
        { return new CatalogueDirectory(status, ImmutableArray<CatalogueDirectoryEntry>.Empty, reason, visited); }

        //◆ Invariant: A source's open handle must name a file inside the home before any source bytes are read.
        private static bool InsideHome(FileStream file, string root)
        {
            var name = new StringBuilder(32768);
            uint count = GetFinalPathNameByHandle(file.SafeFileHandle, name, (uint)name.Capacity, 0);
            if (count == 0 || count >= name.Capacity) return false;
            string final = name.ToString();
            if (final.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) final = @"\\" + final.Substring(8);
            else if (final.StartsWith(@"\\?\", StringComparison.Ordinal)) final = final.Substring(4);
            string home = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return final.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}
