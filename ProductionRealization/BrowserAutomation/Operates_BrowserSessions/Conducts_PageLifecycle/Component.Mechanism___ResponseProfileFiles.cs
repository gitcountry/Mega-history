//◆ Scope: Read strict bounded response profiles, freeze their bytes and retain every unfinished native file duty.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Microsoft.Win32.SafeHandles;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ResponseProfileFiles : IResponseProfiles
    {
        private const int MaximumJson = 256 * 1024;
        private const int MaximumCaptured = 16 * 1024 * 1024;
        private readonly TimeProvider time;
        private readonly object gate = new object();
        private readonly List<FileStream> retained = new List<FileStream>();
        private int acting;
        private bool closed;
        private bool retiring;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder name, uint size, uint flags);

        internal ResponseProfileFiles(TimeProvider time)
        { this.time = time ?? throw new ArgumentNullException(nameof(time)); }

        public ProfileReadAnswer Read(string directory, string name, MonotonicCut cut, CancellationToken cancellation)
        {
            ProfileReadStatus status = End(cut, cancellation);
            if (status != ProfileReadStatus.Frozen) return Failure(status, "the profile read cut ended");
            lock (this.gate)
            {
                if (this.closed) return Failure(ProfileReadStatus.Refused, "the profile reader is retired");
                this.acting++;
            }
            try
            {
                if (!Name(name) || string.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory))
                    return Failure(ProfileReadStatus.Refused, "a profile needs an admitted absolute directory and a literal name");
                string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var captured = new Dictionary<string, CapturedFile>(StringComparer.Ordinal);
                int total = 0;
                CapturedFile json = Capture(root, name + ".json", MaximumJson, captured, ref total, cut, cancellation);
                if (json == null) return Failure(End(cut, cancellation), "the profile read ended before capture");
                using (JsonDocument document = JsonDocument.Parse(Utf8.GetString(json.Bytes.ToArray()),
                    new JsonDocumentOptions { MaxDepth = 12 }))
                {
                    JsonElement top = document.RootElement;
                    Keys(top, "version", "liveHosts", "rules");
                    if (Number(top.GetProperty("version")) != 1) throw new FormatException("unsupported response profile version");
                    ImmutableArray<string> hosts = Hosts(top.GetProperty("liveHosts"));
                    JsonElement rules = top.GetProperty("rules");
                    if (rules.ValueKind != JsonValueKind.Array || rules.GetArrayLength() > 256)
                        throw new FormatException("a profile permits at most 256 rules");
                    var responses = ImmutableArray.CreateBuilder<ProfileResponse>();
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    var digests = ImmutableArray.CreateBuilder<string>();
                    digests.Add("mega.response-profile/v1"); digests.Add(name); digests.Add(json.Sha256);
                    foreach (JsonElement rule in rules.EnumerateArray())
                    {
                        status = End(cut, cancellation);
                        if (status != ProfileReadStatus.Frozen) return Failure(status, "the profile read cut ended");
                        Keys(rule, "id", "method", "url", "status", "headers", "body", "bodyFile", "delayMs");
                        string id = Text(rule, "id"), method = Text(rule, "method"), url = Text(rule, "url");
                        if (!Name(id) || !ids.Add(id)) throw new FormatException("rule ids must be unique literal names");
                        if (!Method(method)) throw new FormatException("the response method is unsupported");
                        bool prefix = url.EndsWith("*", StringComparison.Ordinal);
                        if (prefix) url = url.Substring(0, url.Length - 1);
                        if (url.IndexOf('*') >= 0 || !Address(url, out url))
                            throw new FormatException("a fake needs an absolute HTTP(S) URL or final-star prefix");
                        int code = Number(rule.GetProperty("status"));
                        if (code < 200 || code > 599 || code >= 300 && code <= 399)
                            throw new FormatException("fake redirects and non-final statuses are unsupported");
                        JsonElement supplied;
                        int delay = rule.TryGetProperty("delayMs", out supplied) ? Number(supplied) : 0;
                        if (delay < 0 || delay > 60000) throw new FormatException("a fake delay must be 0 to 60000 milliseconds");
                        ImmutableArray<ProfileHeader> headers = rule.TryGetProperty("headers", out supplied)
                            ? Headers(supplied) : ImmutableArray<ProfileHeader>.Empty;
                        JsonElement inline, file;
                        bool hasInline = rule.TryGetProperty("body", out inline), hasFile = rule.TryGetProperty("bodyFile", out file);
                        if (hasInline == hasFile) throw new FormatException("a rule needs exactly one body or bodyFile");
                        CapturedFile body;
                        if (hasInline)
                        {
                            if (inline.ValueKind != JsonValueKind.String) throw new FormatException("a body must be a UTF-8 string");
                            byte[] bytes = Utf8.GetBytes(inline.GetString());
                            if (bytes.Length > MaximumCaptured - total) throw new FormatException("profile bytes exceed their bound");
                            total += bytes.Length;
                            body = new CapturedFile(ImmutableArray.Create(bytes), Hash(bytes));
                        }
                        else
                        {
                            if (file.ValueKind != JsonValueKind.String) throw new FormatException("bodyFile must be a relative path");
                            body = Capture(root, file.GetString(), MaximumCaptured - total, captured, ref total, cut, cancellation);
                            if (body == null) return Failure(End(cut, cancellation), "the body capture ended");
                        }
                        if ((method == "HEAD" || code == 204 || code == 205) && body.Bytes.Length != 0)
                            throw new FormatException("HEAD, 204 and 205 require an empty body");
                        responses.Add(new ProfileResponse(id, method, url, prefix, code, headers,
                            body.Bytes, body.Sha256, delay));
                        digests.Add(id); digests.Add(body.Sha256);
                    }
                    string digest = ValueDigest.Of(digests.ToImmutable());
                    status = End(cut, cancellation);
                    return status == ProfileReadStatus.Frozen
                        ? new ProfileReadAnswer(status, new ResponseProfile(name, json.Sha256, digest, hosts, responses.ToImmutable()), null)
                        : Failure(status, "the profile capture completed after its cut or retirement");
                }
            }
            catch (FormatException error) { return Failure(ProfileReadStatus.Refused, error.Message); }
            catch (JsonException) { return Failure(ProfileReadStatus.Refused, "the response profile is not strict supported JSON"); }
            catch (KeyNotFoundException) { return Failure(ProfileReadStatus.Refused, "a required profile field is missing"); }
            catch (ArgumentException) { return Failure(ProfileReadStatus.Refused, "a profile path or text encoding is invalid"); }
            catch (NotSupportedException) { return Failure(ProfileReadStatus.Refused, "a profile path is unsupported"); }
            catch (IOException) { return Unavailable(cut, cancellation); }
            catch (UnauthorizedAccessException) { return Unavailable(cut, cancellation); }
            finally { lock (this.gate) this.acting--; }
        }

        public bool Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            FileStream[] held;
            lock (this.gate)
            {
                this.closed = true;
                if (this.retiring) return false;
                this.retiring = true;
                held = this.retained.ToArray();
            }
            try
            {
                foreach (FileStream file in held)
                    if (Close(file)) lock (this.gate) this.retained.Remove(file);
            }
            finally { lock (this.gate) this.retiring = false; }
            lock (this.gate) return this.acting == 0 && this.retained.Count == 0;
        }

        private CapturedFile Capture(string root, string relative, int maximum,
            Dictionary<string, CapturedFile> cache, ref int total, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
                throw new FormatException("a profile file must be a contained relative path");
            foreach (string segment in relative.Split('/', '\\'))
                if (segment.Length == 0 || segment == "." || segment == "..")
                    throw new FormatException("a profile file cannot contain empty or traversal segments");
            string path = Path.GetFullPath(Path.Combine(root, relative));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new FormatException("a profile file leaves its admitted directory");
            CapturedFile prior;
            if (cache.TryGetValue(path, out prior)) return prior;
            if (End(cut, cancellation) != ProfileReadStatus.Frozen) return null;
            FileStream stream = null;
            byte[] bytes;
            bool closed = true;
            try
            {
                stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!Inside(stream, root)) throw new FormatException("the opened profile file leaves its real directory");
                if (stream.Length > maximum || stream.Length > MaximumCaptured - total)
                    throw new FormatException("profile bytes exceed their bound");
                bytes = new byte[checked((int)stream.Length)];
                int at = 0;
                while (at < bytes.Length)
                {
                    if (End(cut, cancellation) != ProfileReadStatus.Frozen) return null;
                    int count = stream.Read(bytes, at, Math.Min(16384, bytes.Length - at));
                    if (count == 0) throw new IOException("profile bytes ended before their stated length");
                    at += count;
                }
                if (stream.Length != bytes.Length) throw new IOException("profile file length changed during capture");
            }
            finally
            {
                if (stream != null && !(closed = Close(stream))) lock (this.gate) this.retained.Add(stream);
            }
            if (!closed) throw new IOException("the captured profile handle remains owed");
            if (End(cut, cancellation) != ProfileReadStatus.Frozen) return null;
            var captured = new CapturedFile(ImmutableArray.Create(bytes), Hash(bytes));
            total += bytes.Length;
            cache.Add(path, captured);
            return captured;
        }

        private ProfileReadStatus End(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(this.time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return ProfileReadStatus.Expired;
            if (end == CutEnd.Withdrawn) return ProfileReadStatus.Cancelled;
            lock (this.gate) return this.closed ? ProfileReadStatus.Refused : ProfileReadStatus.Frozen;
        }
        private ProfileReadAnswer Unavailable(MonotonicCut cut, CancellationToken cancellation)
        {
            ProfileReadStatus status = End(cut, cancellation);
            return Failure(status == ProfileReadStatus.Frozen ? ProfileReadStatus.Unavailable : status,
                "a profile file could not be read and closed");
        }
        private static ProfileReadAnswer Failure(ProfileReadStatus status, string reason)
        { return new ProfileReadAnswer(status, null, reason); }
        private static bool Close(FileStream stream)
        {
            try { stream.Dispose(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        private static bool Inside(FileStream file, string root)
        {
            var name = new StringBuilder(32768);
            uint count = GetFinalPathNameByHandle(file.SafeFileHandle, name, (uint)name.Capacity, 0);
            if (count == 0 || count >= name.Capacity) return false;
            string final = name.ToString();
            if (final.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) final = @"\\" + final.Substring(8);
            else if (final.StartsWith(@"\\?\", StringComparison.Ordinal)) final = final.Substring(4);
            return final.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Method(string value)
        { return value == "GET" || value == "HEAD" || value == "POST" || value == "PUT"
            || value == "PATCH" || value == "DELETE" || value == "OPTIONS"; }
        internal static bool Address(string value, out string canonical)
        {
            canonical = null;
            Uri uri;
            if (string.IsNullOrEmpty(value) || value.Length > 4096 || value.IndexOf('\\') >= 0
                || !Uri.TryCreate(value, UriKind.Absolute, out uri)
                || uri.Scheme != "http" && uri.Scheme != "https" || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
                return false;
            foreach (char character in value) if (char.IsControl(character) || char.IsWhiteSpace(character)) return false;
            canonical = uri.AbsoluteUri;
            return true;
        }
        private static ImmutableArray<string> Hosts(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() > 64)
                throw new FormatException("a profile permits at most 64 live hosts");
            var hosts = ImmutableArray.CreateBuilder<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement host in element.EnumerateArray())
            {
                if (host.ValueKind != JsonValueKind.String) throw new FormatException("a live host must be a literal name");
                string value = host.GetString();
                if (string.IsNullOrEmpty(value) || value.Length > 253 || value.EndsWith(".", StringComparison.Ordinal))
                    throw new FormatException("a live host spelling is unsupported");
                foreach (char c in value)
                    if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '.'))
                        throw new FormatException("a live host cannot contain wildcards or argument punctuation");
                Uri uri;
                if (!Uri.TryCreate("http://" + value + "/", UriKind.Absolute, out uri)
                    || !string.Equals(uri.Host, value, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("a live host must use its canonical DNS or IPv4 spelling");
                value = uri.Host.ToLowerInvariant();
                if (!seen.Add(value)) throw new FormatException("a live host is declared twice");
                hosts.Add(value);
            }
            return hosts.ToImmutable();
        }
        private static ImmutableArray<ProfileHeader> Headers(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object) throw new FormatException("headers must be an object");
            var headers = ImmutableArray.CreateBuilder<ProfileHeader>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int bytes = 0;
            foreach (JsonProperty header in element.EnumerateObject())
            {
                if (headers.Count >= 32 || !seen.Add(header.Name) || header.Name.Length == 0)
                    throw new FormatException("response header names must be unique and bounded");
                foreach (char c in header.Name)
                    if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9'
                        || "!#$%&'*+-.^_`|~".IndexOf(c) >= 0)) throw new FormatException("a header name is not an ASCII token");
                string lower = header.Name.ToLowerInvariant();
                if (lower == "content-length" || lower == "content-encoding" || lower == "transfer-encoding"
                    || lower == "connection" || lower == "host" || lower == "upgrade")
                    throw new FormatException("the response header would change framing or protocol");
                if (header.Value.ValueKind != JsonValueKind.String) throw new FormatException("a header needs a string value");
                string value = header.Value.GetString();
                foreach (char c in value) if (char.IsControl(c)) throw new FormatException("a header value contains a control");
                bytes += Utf8.GetByteCount(header.Name) + Utf8.GetByteCount(value);
                if (bytes > 8192) throw new FormatException("response header bytes exceed their bound");
                headers.Add(new ProfileHeader(header.Name, value));
            }
            return headers.ToImmutable();
        }
        private static bool Name(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64) return false;
            foreach (char c in value)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            return true;
        }
        private static void Keys(JsonElement value, params string[] allowed)
        {
            if (value.ValueKind != JsonValueKind.Object) throw new FormatException("a profile declaration must be an object");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty property in value.EnumerateObject())
                if (!names.Add(property.Name) || Array.IndexOf(allowed, property.Name) < 0)
                    throw new FormatException("a profile field is unknown or duplicated");
        }
        private static string Text(JsonElement value, string name)
        {
            JsonElement text = value.GetProperty(name);
            if (text.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(text.GetString()))
                throw new FormatException("a required profile string is empty or not text");
            return text.GetString();
        }
        private static int Number(JsonElement value)
        {
            int number;
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out number))
                throw new FormatException("a profile number is not a bounded integer");
            return number;
        }
        private static string Hash(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        private sealed class CapturedFile
        {
            internal CapturedFile(ImmutableArray<byte> bytes, string sha256) { Bytes = bytes; Sha256 = sha256; }
            internal ImmutableArray<byte> Bytes { get; }
            internal string Sha256 { get; }
        }
    }
}
