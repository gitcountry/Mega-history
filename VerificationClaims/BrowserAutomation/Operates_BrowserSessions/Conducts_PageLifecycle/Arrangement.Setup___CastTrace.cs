//◆ Scope: Diagnostic cast-trace marks, precise clock pairing and raw trace files for branch w/cast-trace-1115 only.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class CastTraceMarks
    {
        private readonly object _gate = new object();
        private readonly List<string> _lines = new List<string>();

        internal void Mark(string name)
        {
            long tick = Stopwatch.GetTimestamp();
            lock (_gate) _lines.Add("mark\t" + tick.ToString(CultureInfo.InvariantCulture) + "\t" + name);
        }

        internal void Note(string name, string text)
        {
            long tick = Stopwatch.GetTimestamp();
            lock (_gate) _lines.Add("note\t" + tick.ToString(CultureInfo.InvariantCulture) + "\t" + name + "\t"
                + (text ?? "null").Replace('\n', ' ').Replace('\r', ' '));
        }

        internal string[] Lines()
        {
            lock (_gate) return _lines.ToArray();
        }
    }

    internal static class CastTraceClock
    {
        [DllImport("kernel32.dll")] private static extern void GetSystemTimePreciseAsFileTime(out long fileTime);

        internal static long PreciseUtcFileTime()
        {
            long fileTime;
            GetSystemTimePreciseAsFileTime(out fileTime);
            return fileTime;
        }

        internal static string Pairing()
        {
            long before = Stopwatch.GetTimestamp();
            long utc = PreciseUtcFileTime();
            long after = Stopwatch.GetTimestamp();
            return "qpcFrequency=" + Stopwatch.Frequency.ToString(CultureInfo.InvariantCulture)
                + " qpcBefore=" + before.ToString(CultureInfo.InvariantCulture)
                + " utcFileTime=" + utc.ToString(CultureInfo.InvariantCulture)
                + " qpcAfter=" + after.ToString(CultureInfo.InvariantCulture)
                + " utc=" + DateTime.FromFileTimeUtc(utc).ToString("o", CultureInfo.InvariantCulture);
        }
    }

    internal static class CastTraceFiles
    {
        internal static string Root(string arrangement)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ct-raw", arrangement + "-"
                + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            return dir;
        }

        internal static void Write(string dir, string name, IEnumerable<string> header, CastTraceMarks marks,
            string providerTrace, ImmutableArray<string> images, FrameEvent[] events, bool writeIngressImages)
        {
            var text = new StringBuilder();
            foreach (string line in header) text.Append(line).Append('\n');
            if (marks != null) foreach (string line in marks.Lines()) text.Append(line).Append('\n');
            if (providerTrace != null) text.Append(providerTrace);
            if (!images.IsDefault)
                for (int at = 0; at < images.Length; at++)
                    text.Append("image\timg").Append((at + 1).ToString(CultureInfo.InvariantCulture)).Append("\tb64len=")
                        .Append(images[at] == null ? "0" : images[at].Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
            int frame = 0;
            if (events != null)
                foreach (FrameEvent each in events)
                {
                    text.Append("ingress\t").Append(each.Kind.ToString());
                    if (each.Kind == FrameEventKind.Frame)
                    {
                        frame++;
                        text.Append("\tf").Append(frame.ToString(CultureInfo.InvariantCulture));
                        if (each.Source != null)
                            text.Append("\treceipt100ns=").Append(each.Source.ReceiptTick.ToString(CultureInfo.InvariantCulture))
                                .Append("\tutc=").Append(each.Source.UtcBefore.ToString("o", CultureInfo.InvariantCulture))
                                .Append("\tutcDisposition=").Append(each.Source.UtcDisposition.ToString());
                        text.Append("\tb64len=").Append(each.Encoded == null ? "0" : each.Encoded.Length.ToString(CultureInfo.InvariantCulture));
                    }
                    else text.Append("\tstage=").Append(each.DegradationStage ?? "null");
                    text.Append('\n');
                }
            File.WriteAllText(Path.Combine(dir, name + ".txt"), text.ToString());
            if (!images.IsDefault)
                for (int at = 0; at < images.Length && at < 12; at++)
                    if (images[at] != null) File.WriteAllBytes(Path.Combine(dir, name + "-img" + (at + 1).ToString("D2", CultureInfo.InvariantCulture) + ".jpg"), Convert.FromBase64String(images[at]));
            if (writeIngressImages && events != null)
            {
                int written = 0;
                foreach (FrameEvent each in events)
                {
                    if (each.Kind != FrameEventKind.Frame || each.Encoded == null) continue;
                    written++;
                    if (written > 12) break;
                    File.WriteAllBytes(Path.Combine(dir, name + "-f" + written.ToString("D2", CultureInfo.InvariantCulture) + ".jpg"), Convert.FromBase64String(each.Encoded));
                }
            }
        }

        internal static void Append(string dir, string line)
        {
            File.AppendAllText(Path.Combine(dir, "summary.txt"), line + "\n");
        }
    }
}
