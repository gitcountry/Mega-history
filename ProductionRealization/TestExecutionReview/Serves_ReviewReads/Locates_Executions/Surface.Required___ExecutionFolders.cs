//◆ Enumerate ordinary execution-folder names under a bounded read-only course.
//◆ Best-known arts: bounded keyset enumeration; least authority.
//◇ Minimal sufficiency: Record alone decodes its own header; this port never maintains a catalogue.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal interface IExecutionFolders
    {
        FolderPage Read(StorageRoot root, string afterFolder, int maximumItems, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation);
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal sealed class FolderPage
    {
        public FolderPage(RecordReadStatus status, ImmutableArray<string> names, string afterFolder,
            bool complete, ImmutableArray<string> unreadable)
        {
            Status = status;
            Names = names;
            AfterFolder = afterFolder;
            Complete = complete;
            Unreadable = unreadable;
        }
        public RecordReadStatus Status { get; }
        public ImmutableArray<string> Names { get; }
        public string AfterFolder { get; }
        public bool Complete { get; }
        public ImmutableArray<string> Unreadable { get; }
    }
}
