//◆ Retain only the actual record courses whose native custody has not retired.
//◆ Best-known arts: linear resource ownership; explicit state transitions; independent consistency boundaries.
//◇ Minimal sufficiency: unfinished owners only, with no discovered job history or scheduler registry.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class RecoveryCustody
    {
        //◆ Keep these actual offers before opening; a bounded return never abandons or rebinds their native holdings.
        internal void Retain(ExecutionBinding binding, IRecordControl control, IRecordCommands commands, IRecordWork work)
        { throw new System.NotImplementedException(); }
        internal bool TryRead(ExecutionBinding binding, out IRecordControl control, out IRecordCommands commands,
            out IRecordWork work)
        { throw new System.NotImplementedException(); }
        internal ImmutableArray<ExecutionBinding> ReadBindings()
        { throw new System.NotImplementedException(); }
        //◆ Remove only after this exact owner's Close observed both streams closed; a cut or timeout never clears
        //◆ custody.
        internal bool ConfirmRetired(ExecutionBinding binding, IRecordControl control, RecordCloseAnswer observed)
        { throw new System.NotImplementedException(); }
    }
}
