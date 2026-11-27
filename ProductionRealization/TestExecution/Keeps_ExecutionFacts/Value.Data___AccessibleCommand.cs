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
        public int FieldCount => Role == AccessibleRole.Button ? 2 : 3;

        //◆ Invariant: The exact spelling and its meaning stay paired so old command records bind the same effect.
        public static AccessibleCommand FromWord(string command)
        {
            AccessibleRole role = command == "Choose" ? AccessibleRole.Combobox
                : command == "Activate" ? AccessibleRole.Button
                : command == "Type" ? AccessibleRole.Textbox : AccessibleRole.None;
            CommandIntent? intent = IntentOf(role);
            return intent.HasValue ? new AccessibleCommand(intent.Value, role) : null;
        }

        public static bool Applies(AccessibleRole role, CommandIntent intent)
        {
            return IntentOf(role) == intent;
        }

        private static CommandIntent? IntentOf(AccessibleRole role)
        {
            switch (role)
            {
                case AccessibleRole.Combobox: return CommandIntent.SelectOption;
                case AccessibleRole.Button: return CommandIntent.ActivateTarget;
                case AccessibleRole.Textbox: return CommandIntent.EnterText;
                default: return null;
            }
        }

        public static bool HasName(string name)
        {
            if (string.IsNullOrEmpty(name) || name[0] == ' ' || name[name.Length - 1] == ' ')
                return false;
            for (int at = 0; at < name.Length; at++)
            {
                char character = name[at];
                if (character < ' ' || character >= '\u007f' && character <= '\u009f') return false;
            }
            return true;
        }
    }
}
