//◆ Scope: Reads HTTP observation, send and answer check fields from authored FitSharp rows.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_DeploymentFiles;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    //◆ Invariant:    Cells 2 to 6 are the exact marker, an upper-case ASCII method, one absolute http or https address,
    //◆               a canonical status from 100 to 599 and canonical close milliseconds. The address has a nonempty
    //◆               authority without user-info and a path, and no query, fragment, backslash, space or control
    //◆               character anywhere. Anything else refuses; the close point's budget is the rules' to judge.
    //◆ Invariant:    A status check is exactly three cells: a rooted path with no query, fragment, backslash, space or
    //◆               control character, and a canonical status from 100 to 599.
    internal static class RequestDeclaration
    {
        private const string Marker = "expectRequest";
        private const int Cells = 7;
        private const int CheckCells = 3;
        private const string Http = "http://";
        private const string Https = "https://";
        private const long MaximumMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

        internal static string Refusal(ImmutableArray<string> cells, string command)
        {
            if (!ScriptRowFields.Is(cells[2], Marker)) return "unsupported field for " + command;
            string shape = ScriptRowFields.Exactly(cells, Cells, command);
            if (shape != null) return shape;
            if (!Method(cells[3])) return "malformed Method field for " + command;
            if (PathStart(cells[4]) < 0) return "malformed Address field for " + command;
            if (Status(cells[5]) < 0) return "malformed Status field for " + command;
            return Canonical(cells[6], MaximumMilliseconds) < 0 ? "malformed Close field for " + command : null;
        }

        internal static string CheckRefusal(ImmutableArray<string> cells, string command)
        {
            string shape = ScriptRowFields.Exactly(cells, CheckCells, command);
            if (shape != null) return shape;
            if (!RootedPath(cells[1])) return "malformed Path field for " + command;
            return Status(cells[2]) < 0 ? "malformed Status field for " + command : null;
        }

        internal static string SendRefusal(ImmutableArray<string> cells, string command)
        {
            if (cells.Length != 4)
            {
                string shape = ScriptRowFields.Exactly(cells, 3, command);
                if (shape != null) return shape;
            }
            ServerRequestMethod method = SendMethod(cells[1]);
            if (method == ServerRequestMethod.None) return "unsupported Method field for " + command;
            string path = cells[2];
            if (!RootedPath(path) || path.Length > 1 && path[1] == '/') return "malformed Path field for " + command;
            if (cells.Length == 4 && (method == ServerRequestMethod.Get || method == ServerRequestMethod.Head
                || ScriptRowFields.XmlBlank(cells[3]) || cells[3].Length > 8192))
                return "invalid Body field for " + command;
            return null;
        }

        internal static ServerRequestMethod SendMethod(string method)
        {
            switch (method)
            {
                case "GET": return ServerRequestMethod.Get;
                case "HEAD": return ServerRequestMethod.Head;
                case "POST": return ServerRequestMethod.Post;
                case "PUT": return ServerRequestMethod.Put;
                case "PATCH": return ServerRequestMethod.Patch;
                case "DELETE": return ServerRequestMethod.Delete;
                default: return ServerRequestMethod.None;
            }
        }

        internal static string AnswerRefusal(ImmutableArray<string> cells, string command)
        {
            if (cells.Length != 2 && cells.Length != 3) return command + " expects Status and an optional Schema";
            if (Status(cells[1]) < 0) return "malformed Status field for " + command;
            return cells.Length == 3 && !DeploymentFileName.IsLiteral(cells[2])
                ? "malformed Schema field for " + command : null;
        }

        private static bool RootedPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/') return false;
            for (int at = 0; at < path.Length; at++)
            {
                char unit = path[at];
                if (unit <= ' ' || unit == '\u007f' || unit == '?' || unit == '#' || unit == '\\') return false;
            }
            return true;
        }

        //◆ Precondition: Refusal accepted the cells.
        internal static ExpectedRequest Of(ImmutableArray<string> cells)
        {
            string address = cells[4];
            int path = PathStart(address);
            return new ExpectedRequest(cells[3], ScriptRowFields.CopyText(address, 0, path),
                ScriptRowFields.CopyText(address, path, address.Length - path), (int)Status(cells[5]),
                new TimeSpan(Canonical(cells[6], MaximumMilliseconds) * TimeSpan.TicksPerMillisecond));
        }

        private static bool Method(string field)
        {
            if (string.IsNullOrEmpty(field)) return false;
            for (int at = 0; at < field.Length; at++)
                if (field[at] < 'A' || field[at] > 'Z') return false;
            return true;
        }

        //◆ BoundInference:
        //◆   From:       A nonnegative answer.
        //◆   Warrants:   The index of the path's leading slash, after a nonempty authority with no user-info. The
        //◆               origin is everything before it and the path everything from it.
        private static int PathStart(string address)
        {
            if (string.IsNullOrEmpty(address)) return -1;
            int authority = address.StartsWith(Https, StringComparison.Ordinal) ? Https.Length
                : address.StartsWith(Http, StringComparison.Ordinal) ? Http.Length : -1;
            if (authority < 0) return -1;
            int path = -1;
            for (int at = 0; at < address.Length; at++)
            {
                char unit = address[at];
                if (unit <= ' ' || unit == '\u007f' || unit == '?' || unit == '#' || unit == '\\') return -1;
                if (at < authority || path >= 0) continue;
                if (unit == '/') path = at;
                else if (unit == '@') return -1;
            }
            return path > authority ? path : -1;
        }

        private static long Status(string field)
        {
            long status = Canonical(field, 599);
            return status >= 100 ? status : -1;
        }

        //◆ Invariant:    Digits within the bound, with no leading zero unless the whole field is one zero.
        private static long Canonical(string field, long bound)
        {
            long value = ScriptRowFields.Digits(field, bound);
            return value < 0 || field.Length > 1 && field[0] == '0' ? -1 : value;
        }
    }
}
