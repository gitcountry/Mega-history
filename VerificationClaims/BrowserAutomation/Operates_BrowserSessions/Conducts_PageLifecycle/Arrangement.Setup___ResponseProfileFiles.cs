//◆ Scope: Own temporary response-profile files, native open holds, pending reader calls and their final cleanup.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ResponseProfileFileCase
    {
        private readonly List<FileOpenOplock> holds = new List<FileOpenOplock>();
        private readonly List<Task> calls = new List<Task>();
        private readonly List<Tuple<ResponseProfileFiles, TimeProvider>> readers = new List<Tuple<ResponseProfileFiles, TimeProvider>>();
        private ResponseProfileFileCase()
        {
            Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "mega-response-profile-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(Root);
        }
        internal string Root { get; }
        internal static void Run(Action<ResponseProfileFileCase> body)
        {
            var arrangement = new ResponseProfileFileCase();
            Exception primary = null, cleanup = null;
            try { body(arrangement); } catch (Exception error) { primary = error; }
            try { arrangement.Cleanup(); } catch (Exception error) { cleanup = error; }
            if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            if (cleanup != null) ExceptionDispatchInfo.Capture(cleanup).Throw();
        }
        internal string Text(string name, string value)
        { return Bytes(name, new UTF8Encoding(false, true).GetBytes(value)); }
        internal string Bytes(string name, byte[] value)
        {
            string path = Path.Combine(Root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, value);
            return path;
        }
        internal void Sized(string name, int bytes)
        {
            using (var file = new FileStream(Path.Combine(Root, name), FileMode.Create, FileAccess.Write, FileShare.None))
                file.SetLength(bytes);
        }
        internal ResponseProfileFiles Reader(TimeProvider time)
        {
            var reader = new ResponseProfileFiles(time);
            this.readers.Add(Tuple.Create(reader, time));
            return reader;
        }
        internal FileOpenOplock Hold(string path)
        {
            FileOpenOplock hold = FileOpenOplock.Open(path);
            this.holds.Add(hold);
            return hold;
        }
        internal Task<ProfileReadAnswer> Begin(Func<ProfileReadAnswer> read)
        {
            Task<ProfileReadAnswer> call = Task.Factory.StartNew(read, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            this.calls.Add(call);
            return call;
        }
        private void Cleanup()
        {
            var errors = new List<Exception>();
            foreach (FileOpenOplock hold in this.holds)
                try { hold.Close(); } catch (Exception error) { errors.Add(error); }
            foreach (Task call in this.calls)
                try { if (!call.Wait(TimeSpan.FromSeconds(10))) errors.Add(new InvalidOperationException("profile read did not join")); }
                catch (Exception error) { errors.Add(error); }
            foreach (Tuple<ResponseProfileFiles, TimeProvider> reader in this.readers)
                try
                {
                    if (!reader.Item1.Retire(new MonotonicCut(reader.Item2.GetTimestamp(), TimeSpan.FromSeconds(1)), CancellationToken.None))
                        errors.Add(new InvalidOperationException("profile reader retains native work"));
                }
                catch (Exception error) { errors.Add(error); }
            if (errors.Count != 0) throw new AggregateException("profile fixture retained at " + Root, errors);
            string admitted = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!Root.StartsWith(admitted + "mega-response-profile-", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("profile cleanup left its owned temporary namespace");
            Directory.Delete(Root, true);
        }
    }
}
