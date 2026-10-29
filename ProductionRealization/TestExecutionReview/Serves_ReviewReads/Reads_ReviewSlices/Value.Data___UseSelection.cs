// ◆ Existential filter knowledge accumulated from bounded original-ordinal use pages, never the use ledger.
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal struct UseSelection
    {
        internal UseSelection(bool roleMatch, bool roleUnknown, bool windowMatch, bool windowUnknown,
            bool commandContext, bool sequenceMatch)
        { RoleMatch = roleMatch; RoleUnknown = roleUnknown; WindowMatch = windowMatch;
            WindowUnknown = windowUnknown; CommandContext = commandContext; SequenceMatch = sequenceMatch; }
        internal bool RoleMatch { get; }
        internal bool RoleUnknown { get; }
        internal bool WindowMatch { get; }
        internal bool WindowUnknown { get; }
        internal bool CommandContext { get; }
        internal bool SequenceMatch { get; }
    }
}
