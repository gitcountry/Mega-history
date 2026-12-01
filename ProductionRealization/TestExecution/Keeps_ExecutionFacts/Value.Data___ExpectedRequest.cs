//◆ Scope: One action row's declared browser request: exact method, origin and path, body paths, status and close.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    //◆ BoundInference:
    //◆   From:       Method, Origin and Path.
    //◆   Warrants:   The request facts that select a match, each exactly: an upper-case method token, an http or
    //◆               https origin of scheme, host and optional port, and a path from its leading slash without a
    //◆               query. A request's query and headers are not extracted or recorded. Its body does not select
    //◆               the match; only the BodyFields members are read from it for comparison, and the raw body is
    //◆               not retained.
    //◆   LeavesOpen: Whether the action started a matching request. With no per-invocation discriminator, one
    //◆               unrelated match inside the window satisfies the declaration, and a path the page also polls
    //◆               or sends twice inside the window cannot be attributed.
    //◆ BoundInference:
    //◆   From:       BodyFields.
    //◆   Warrants:   The member paths compared on the one attributed match's JSON body, in authored order. Each
    //◆               path's expected JSON value is the line's protected expected value at the same position, so
    //◆               it never reaches this declaration, the Record or review. Empty when the row names none.
    //◆ BoundInference:
    //◆   From:       CloseAfter.
    //◆   Warrants:   The offset from the line cut's entry at which the observation window closes. Uniqueness is
    //◆               judged over the whole window, so a first matching response never decides alone.
    public sealed class ExpectedRequest
    {
        public const int MaximumBodyFields = 16;
        public const int MaximumPathLength = 128;
        public const int MaximumPathDepth = 8;
        public const int MaximumLiteralLength = 1024;
        public const string WithheldValue = "[value withheld]";
        //◆ Invariant:    The exact cell that introduces a declaration on an action row, after its word and target.
        public const string DeclarationMarker = "expectRequest";

        public ExpectedRequest(string method, string origin, string path, int status, TimeSpan closeAfter,
            ImmutableArray<string> bodyFields = default(ImmutableArray<string>))
        {
            Method = method;
            Origin = origin;
            Path = path;
            Status = status;
            CloseAfter = closeAfter;
            BodyFields = bodyFields.IsDefault ? ImmutableArray<string>.Empty : bodyFields;
        }

        public string Method { get; }
        public string Origin { get; }
        public string Path { get; }
        public int Status { get; }
        public TimeSpan CloseAfter { get; }
        public ImmutableArray<string> BodyFields { get; }

        public bool BodyFieldsWellFormed()
        {
            return WellFormedBodyFields(BodyFields);
        }

        //◆ Invariant:    At most MaximumBodyFields member paths, none repeated, each a MemberPath.
        public static bool WellFormedBodyFields(ImmutableArray<string> fields)
        {
            if (fields.IsDefault || fields.Length > MaximumBodyFields) return false;
            for (int at = 0; at < fields.Length; at++)
            {
                if (!MemberPath(fields[at])) return false;
                for (int before = 0; before < at; before++)
                    if (string.Equals(fields[before], fields[at])) return false;
            }
            return true;
        }

        //◆ Invariant:    The public form of one body field cell: its path and the withheld marker, never its value.
        public static string WithheldField(string path)
        {
            return path + "=" + WithheldValue;
        }

        //◆ Invariant:    An exact member path from the body's top-level object: one to MaximumPathDepth segments
        //◆               joined by single dots, at most MaximumPathLength units, each segment ASCII letters, digits,
        //◆               '_', '-' or '$'. A member whose name has another character cannot be named.
        public static bool MemberPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length > MaximumPathLength) return false;
            bool segment = false;
            int segments = 1;
            for (int at = 0; at < path.Length; at++)
            {
                char unit = path[at];
                if (unit == '.')
                {
                    if (!segment || ++segments > MaximumPathDepth) return false;
                    segment = false;
                    continue;
                }
                if (!(unit >= 'a' && unit <= 'z' || unit >= 'A' && unit <= 'Z' || unit >= '0' && unit <= '9'
                    || unit == '_' || unit == '-' || unit == '$')) return false;
                segment = true;
            }
            return segment;
        }

        //◆ Invariant:    An expected body value is nonempty and at most MaximumLiteralLength units. Whether it is
        //◆               one JSON value is judged by the vocabulary that reads it and the provider that parses it.
        public static bool BodyLiteral(string literal)
        {
            return !string.IsNullOrEmpty(literal) && literal.Length <= MaximumLiteralLength;
        }
    }
}
