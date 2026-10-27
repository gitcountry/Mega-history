// ◆ Box arrangement: owns a unique storage root beneath this test assembly's isolated output and composes the
//   actual box over it through SingleExecutionWriterBox.Create; every grant a case obtained is released at disposal.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter
{
    // [Constraint] Each Compose is a separate box composition with its own authority and store over the same root, as
    //   a second process would be; only the operating system's exclusion and the durable epoch connect them.
    // [Constraint] The isolated root is <root>\out-x\bin\ (shared bin) or <root>\out-x\bin\<project>\; the acceptance
    //   route hashes everything under it before and after the run, so a root left behind also fails the run.
    internal sealed class EnforcesSingleExecutionWriterSetup : IDisposable
    {
        private const string Prefix = "writer-";
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private readonly string _output;
        private readonly List<KeyValuePair<SingleExecutionWriterOffer, WriterGrant>> _grants = new List<KeyValuePair<SingleExecutionWriterOffer, WriterGrant>>();
        private bool _disposed;

        internal EnforcesSingleExecutionWriterSetup()
        {
            _output = IsolatedOutput();
            Path = System.IO.Path.Combine(_output, Prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(Path) || File.Exists(Path)) throw new InvalidOperationException("owned storage root already exists: " + Path);
            Directory.CreateDirectory(Path);
            Root = new StorageRoot(Path);
        }

        internal string Path { get; }
        internal StorageRoot Root { get; }
        internal TimeProvider Clock { get { return TimeProvider.System; } }

        internal SingleExecutionWriterOffer Compose()
        {
            return SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Root, Clock));
        }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), Generous);
        }

        internal ExecutionBinding Binding(string execution, string activation = "activation-1")
        {
            return new ExecutionBinding(Root, execution, activation);
        }

        // [Constraint] Acquires through the offer and records any grant for release at disposal.
        internal AcquireResult Acquire(SingleExecutionWriterOffer box, ExecutionBinding binding, string holder, GrantPurpose purpose)
        {
            AcquireResult result = box.Authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
            if (result.Grant != null) lock (_grants) _grants.Add(new KeyValuePair<SingleExecutionWriterOffer, WriterGrant>(box, result.Grant));
            return result;
        }

        internal ReleaseResult Release(SingleExecutionWriterOffer box, WriterGrant grant)
        {
            return box.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None);
        }

        // [Constraint] Releases every recorded grant (a grant already released answers Released again, a superseded one
        //   StaleAuthority), then removes the root; an Owed or Retained release or a refused removal fails the case.
        //   Removal is retried for at most 2 s because Windows finishes a delete only when the last handle closes.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var problems = new List<string>();
            foreach (KeyValuePair<SingleExecutionWriterOffer, WriterGrant> grant in _grants)
            {
                AuthorityReleaseStatus status = Release(grant.Key, grant.Value).Status;
                if (status != AuthorityReleaseStatus.Released && status != AuthorityReleaseStatus.StaleAuthority) problems.Add("grant " + grant.Value.Binding.ExecutionId + " answered " + status + " to release");
            }
            if (!string.Equals(System.IO.Path.GetDirectoryName(Path), _output, StringComparison.OrdinalIgnoreCase)) problems.Add("refusing to remove a directory outside the owned boundary: " + Path);
            else if (Directory.Exists(Path) && (File.GetAttributes(Path) & FileAttributes.ReparsePoint) == 0)
            {
                for (int attempt = 0; attempt < 40 && Directory.Exists(Path); attempt++)
                {
                    try { Directory.Delete(Path, true); }
                    catch (IOException) { Thread.Sleep(50); }
                    catch (UnauthorizedAccessException) { Thread.Sleep(50); }
                }
                if (Directory.Exists(Path)) problems.Add("owned storage root was not removed; a handle still holds part of it: " + Path);
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        private static string IsolatedOutput()
        {
            string output = System.IO.Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            var folder = new DirectoryInfo(output);
            bool shared = folder.Name == "bin" && folder.Parent != null && folder.Parent.Name.StartsWith("out-", StringComparison.Ordinal);
            bool perProject = folder.Parent != null && folder.Parent.Name == "bin" && folder.Parent.Parent != null && folder.Parent.Parent.Name.StartsWith("out-", StringComparison.Ordinal);
            if (!shared && !perProject) throw new InvalidOperationException("the test assembly is not running from an isolated out-*\\bin output: " + output);
            return output;
        }
    }
}
