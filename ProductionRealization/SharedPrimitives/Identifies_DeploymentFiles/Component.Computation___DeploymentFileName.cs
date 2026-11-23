//◆ Scope: Recognize one bounded portable name for a selected deployment file.
namespace Mega.SharedPrimitives.Identifies_DeploymentFiles
{
    public static class DeploymentFileName
    {
        public static bool IsLiteral(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64) return false;
            for (int at = 0; at < value.Length; at++)
            {
                char c = value[at];
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z'
                    || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            }
            return true;
        }
    }
}
