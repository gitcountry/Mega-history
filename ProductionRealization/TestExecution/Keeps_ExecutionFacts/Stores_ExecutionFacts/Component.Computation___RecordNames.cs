//◆ Judge one execution identity and derive its single storage folder and the two fixed stream file names.
//◆ Best-known arts: strict identity validation at the boundary; explicit filesystem case aliasing.
//◇ Minimal sufficiency: two fixed names under one derived folder replace a location catalogue or discovery index.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal static class RecordNames
    {
        internal const int MaximumExecutionIdLength = 96;
        internal const string CommandsFileName = "commands.mrf";
        internal const string EvidenceFileName = "evidence.mrf";

        //◆ 1..96 ASCII letters, digits, '-', '_' or '.', with no leading or trailing dot, and whose first dot-free
        //◆  segment is not a reserved Windows device name. Any other identity is refused before a path is formed,
        //◆  because the identity names a directory this unit creates.
        internal static bool ValidExecutionId(string executionId)
        {
            if (string.IsNullOrEmpty(executionId) || executionId.Length > MaximumExecutionIdLength) return false;
            if (executionId[0] == '.' || executionId[executionId.Length - 1] == '.') return false;
            int firstSegment = executionId.Length;
            for (int i = 0; i < executionId.Length; i++)
            {
                char unit = executionId[i];
                bool permitted = unit >= 'a' && unit <= 'z' || unit >= 'A' && unit <= 'Z'
                    || unit >= '0' && unit <= '9' || unit == '-' || unit == '_' || unit == '.';
                if (!permitted) return false;
                if (unit == '.' && i < firstSegment) firstSegment = i;
            }
            return !ReservedDevice(executionId, firstSegment);
        }

        //◆ ASCII letter case aliases one execution, so the folder is the lowercased identity; ActivationId is never
        //◆  folded and stays exact in the stream's own head frame.
        internal static string FolderName(string executionId)
        {
            char[] units = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char unit = executionId[i];
                units[i] = unit >= 'A' && unit <= 'Z' ? (char)(unit + 32) : unit;
            }
            return new string(units);
        }

        internal static string FileName(RecordStream stream)
        {
            return stream == RecordStream.Commands ? CommandsFileName : EvidenceFileName;
        }

        //◇ Windows reserves these names in every directory, and reserves them for a name with any extension too, so
        //◇ the check reads the segment before the first dot.
        private static bool ReservedDevice(string executionId, int length)
        {
            if (length == 3)
                return Device(executionId, 'C', 'O', 'N') || Device(executionId, 'P', 'R', 'N')
                    || Device(executionId, 'A', 'U', 'X') || Device(executionId, 'N', 'U', 'L');
            if (length != 4) return false;
            char ordinal = executionId[3];
            if (ordinal < '1' || ordinal > '9') return false;
            return Device(executionId, 'C', 'O', 'M') || Device(executionId, 'L', 'P', 'T');
        }

        private static bool Device(string executionId, char first, char second, char third)
        {
            return Upper(executionId[0]) == first && Upper(executionId[1]) == second
                && Upper(executionId[2]) == third;
        }

        private static char Upper(char unit) { return unit >= 'a' && unit <= 'z' ? (char)(unit - 32) : unit; }
    }
}
