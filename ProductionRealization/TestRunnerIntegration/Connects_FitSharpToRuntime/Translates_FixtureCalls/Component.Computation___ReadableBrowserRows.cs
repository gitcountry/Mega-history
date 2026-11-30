//◆ Scope: Lowers fixed, readable FitNesse sentences to existing selector-resolved browser rows.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    internal static class ReadableBrowserRows
    {
        internal static bool Wait(string word)
        {
            return word == "Wait for text" || word == "Wait for heading" || word == "Wait for table";
        }

        internal static bool Recognizes(string word)
        {
            switch (word)
            {
                case "Click":
                case "Click checkbox":
                case "Click radio":
                case "Click link":
                case "Pick":
                case "Expect checkbox":
                case "Expect choice":
                case "Expect group":
                case "Expect row":
                case "Expect table":
                    return true;
                default: return Wait(word);
            }
        }

        //◆ Precondition: The caller supplied a recognized word and found no null cells.
        //◆ Invariant: The connective positions are fixed. Comparison column/value pairs are the tail.
        internal static ImmutableArray<string> Lower(ImmutableArray<string> cells)
        {
            string word = cells[0];
            if (cells.Length < 2 || !AccessibleCommand.HasName(cells[1])) return default;
            string name = cells[1];
            switch (word)
            {
                case "Click": return Click(cells, "button", false);
                case "Click checkbox": return Click(cells, "checkbox", true);
                case "Click radio": return Click(cells, "radio", true);
                case "Click link": return Click(cells, "link", false);
                case "Pick":
                    return cells.Length == 4 && cells[2] == "from" && AccessibleCommand.HasName(cells[3])
                        ? ImmutableArray.Create("SelectOption", Role("combobox", cells[3]), name) : default;
                case "Expect checkbox":
                    if (cells.Length != 6 || cells[2] != "in group" || !AccessibleCommand.HasName(cells[3])
                        || cells[4] != "is") return default;
                    string state = cells[5];
                    if (state != "checked" && state != "unchecked") return default;
                    return ImmutableArray.Create("VerifyProperty", Role("group", cells[3]) + " >> "
                        + Role("checkbox", name), "checkedState", "Equals", state == "checked" ? "true" : "false");
                case "Expect choice":
                    return cells.Length == 4 && cells[2] == "shows" && AccessibleCommand.HasName(cells[3])
                        ? ImmutableArray.Create(word, Role("combobox", name), Role("option", cells[3]) + "[selected=true]")
                        : default;
                case "Expect group":
                    if (cells.Length != 4 || cells[2] != "is") return default;
                    if (cells[3] == "present") return Count(Role("group", name), "1");
                    if (cells[3] == "absent") return Count(Role("group", name), "0");
                    return default;
                case "Expect row":
                    return TableRow(cells);
                case "Expect table":
                    return cells.Length == 5 && cells[2] == "has" && cells[4] == "rows including the header"
                        ? Count(Role("table", name) + " >> role=row", cells[3]) : default;
                default:
                    if (cells.Length != 5 || cells[2] != "up to" || cells[4] != "ms") return default;
                    string target = word == "Wait for text" ? "text=" + Quoted(name)
                        : Role(word == "Wait for heading" ? "heading" : "table", name);
                    return ImmutableArray.Create("RequireVisibleWithin", target, cells[3]);
            }
        }

        private static ImmutableArray<string> Click(ImmutableArray<string> cells, string role, bool groupRequired)
        {
            string target = Role(role, cells[1]);
            if (cells.Length == 2 && !groupRequired) return ImmutableArray.Create("ActivateTarget", target);
            if (cells.Length != 4 || !AccessibleCommand.HasName(cells[3])) return default;
            string scope = cells[2] == "in group" ? "group" : cells[2] == "in dialog" && !groupRequired ? "dialog" : null;
            return scope == null ? default : ImmutableArray.Create("ActivateTarget", Role(scope, cells[3]) + " >> " + target);
        }

        private static ImmutableArray<string> TableRow(ImmutableArray<string> cells)
        {
            if (cells.Length < 8 || cells.Length % 2 != 0 || cells[3] != "in table" || cells[5] != "with"
                || !AccessibleCommand.HasName(cells[4])) return default;
            string[] normalized = new string[cells.Length - 2];
            normalized[0] = "VerifyCollection";
            normalized[1] = Role("table", cells[4]);
            normalized[2] = cells[1];
            normalized[3] = cells[2];
            for (int at = 6; at < cells.Length; at++) normalized[at - 2] = cells[at];
            return ImmutableArray.Create(normalized);
        }

        private static ImmutableArray<string> Count(string target, string count)
        {
            return ImmutableArray.Create("VerifyProperty", target, "matchCount", "Equals", count);
        }

        private static string Role(string role, string name)
        {
            return "role=" + role + "[name=" + Quoted(name) + "s]";
        }

        //◆ Invariant: The selector receives a quoted literal and never an unquoted authored fragment.
        private static string Quoted(string value)
        {
            int escaped = 0;
            for (int at = 0; at < value.Length; at++)
                if (value[at] == '"' || value[at] == '\\') escaped++;
            char[] units = new char[value.Length + escaped + 2];
            units[0] = '"';
            int next = 1;
            for (int at = 0; at < value.Length; at++)
            {
                char unit = value[at];
                if (unit == '"' || unit == '\\') units[next++] = '\\';
                units[next++] = unit;
            }
            units[next] = '"';
            return new string(units);
        }
    }
}
