//◆ The existing execution-owned payload listing, one ordinal winner at a time and no directory-sized array.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryStore
    {
        public StoredWrites ListWrites(ExecutionBinding binding, string after, long maxStateBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (!ValidStoreBinding(binding) || after != null && !Canonical(after))
                return new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty);
            //◇ the selected Windows top-directory iterator has one current native filename
            //◇  (WIN32_FIND_DATAW's fixed 260-unit cFileName), one combined path and no recursive search stack.
            //◇  NativeContext's path and buffer extents plus 4096 cover those current name projections, the <=96-unit
            //◇  best and reply extents.
            //◆ A logical runtime-specific charge, not a heap/GC cap or a filename policy.
            long control = InventoryReadMemoryCharge.NativeContext(binding) + InventoryReadMemoryCharge.Text(after) + 4096;
            if (control > maxStateBytes) return new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty);
            if (End(cut, cancellation) != CutEnd.None) return LateWrites(cut, cancellation);
            Paths paths = Locate(binding);
            if (paths == null) return new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty);
            if (!RootIsDirectory(paths.Root)) return AfterWrites(cut, cancellation,
                new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty));
            string best = null;
            try
            {
                if (End(cut, cancellation) != CutEnd.None) return LateWrites(cut, cancellation);
                var files = Directory.EnumerateFiles(paths.Payloads, "*", SearchOption.TopDirectoryOnly);
                using (var names = files.GetEnumerator())
                    while (true)
                    {
                        if (End(cut, cancellation) != CutEnd.None) return LateWrites(cut, cancellation);
                        if (!names.MoveNext()) break;
                        string name = Path.GetFileName(names.Current);
                        if (!Canonical(name) || after != null && string.CompareOrdinal(name, after) <= 0) continue;
                        if (best == null || string.CompareOrdinal(name, best) < 0) best = name;
                    }
            }
            catch (DirectoryNotFoundException)
            {
                if (End(cut, cancellation) != CutEnd.None) return LateWrites(cut, cancellation);
                return AfterWrites(cut, cancellation, new StoredWrites(RootIsDirectory(paths.Root) ?
                    StoredPayloadStatus.Absent : StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty));
            }
            catch (IOException) { return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty)); }
            catch (UnauthorizedAccessException) { return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Unavailable, ImmutableArray<string>.Empty)); }
            return AfterWrites(cut, cancellation, new StoredWrites(StoredPayloadStatus.Read,
                best == null ? ImmutableArray<string>.Empty : ImmutableArray.Create(best)));
        }
    }
}
