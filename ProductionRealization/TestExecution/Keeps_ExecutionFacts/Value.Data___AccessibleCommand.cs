//◆ Scope: Gives each concise authored control action its stable browser intent and accessible role.
namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum AccessibleRole { None, Combobox, Button, Textbox }

    public sealed class AccessibleCommand
    {
        private AccessibleCommand(CommandIntent intent, AccessibleRole role)
        { Intent = intent; Role = role; }

        public CommandIntent Intent { get; }
        public AccessibleRole Role { get; }

        //◆ Invariant: The exact spelling and its meaning stay paired so old command records bind the same effect.
        public static AccessibleCommand FromWord(string command)
        {
            if (string.Equals(command, "Choose")) return new AccessibleCommand(CommandIntent.SelectOption, AccessibleRole.Combobox);
            if (string.Equals(command, "Activate")) return new AccessibleCommand(CommandIntent.ActivateTarget, AccessibleRole.Button);
            if (string.Equals(command, "Type")) return new AccessibleCommand(CommandIntent.EnterText, AccessibleRole.Textbox);
            return null;
        }

        public static bool HasName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            bool significant = false;
            for (int at = 0; at < name.Length; at++)
            {
                char character = name[at];
                if (character < ' ' || character >= '\u007f' && character <= '\u009f') return false;
                if (character != ' ') significant = true;
            }
            return significant;
        }
    }
}
