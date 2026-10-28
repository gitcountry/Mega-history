// ◆ Reads the shipping rows view's command and lifecycle timeline lines into their printed fields, by the grammars the
//   rows projection declares; the assertions decide what the fields must be.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] The grammar is CommandFactText's (Runs_RuntimeCommands): after the display prefix "timeline command
    //   <sequence> <admission> stage <stage> continuation <continuation> revision <n>" come key/value tokens; a
    //   token outside double quotes ends at a space; a quoted string decodes \" \\ \t \n \r and \u{HEX} (one code
    //   point, or the lone unit of an unpaired surrogate); none is an absent value; ( ) is a group of key/value
    //   pairs; [ ] a list; the values of started, effect-started and observed are none or nine time tokens. Anything
    //   else throws FormatException naming the position, so a malformed line never reads as a value. Meaning version
    //   2 includes read-selection (UNESTABLISHED or the complete typed descriptor); raw grammar is never inferred.
    internal static class TimelineText
    {
        private static readonly HashSet<string> TimeKeys = new HashSet<string> { "started", "effect-started", "observed", "source", "own-closure-began" };

        // [Constraint] Lifecycle lines: the display prefix "timeline lifecycle <identity> <kind> revision <n>
        //   observed <nine time fields>" and then LifecycleFactText's key/value tokens, anchored on the first
        //   unquoted identity key after the prefix (as that grammar asks), whose time keys are source and
        //   own-closure-began. Observed belongs to the display prefix, whose domain need not be quoted; retain its
        //   nine token values separately, never invent an observed member in the printed fact. A canonical empty
        //   domain leaves an empty raw field immediately after the observed marker's separator; preserve it before
        //   assigning the nine fields, without guessing from boolean token values.
        internal static List<TimelineLifecycle> Lifecycles(string rowsOutput)
        {
            var entries = new List<TimelineLifecycle>();
            foreach (string line in rowsOutput.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("timeline lifecycle ", StringComparison.Ordinal)) continue;
                List<Token> tokens = Tokens(line);
                if (tokens.Count < 17 || tokens[4].Text != "revision" || tokens[6].Text != "observed")
                    throw new FormatException("not a lifecycle timeline line: " + line);
                int domainStart = tokens[6].RawEnd + 1;
                if (domainStart < line.Length && line[domainStart] == ' ')
                    tokens.Insert(7, new Token("", false, domainStart));
                var observed = new string[9];
                for (int field = 0; field < observed.Length; field++) observed[field] = tokens[7 + field].Text;
                int at = 16;
                if (tokens[at].Quoted || tokens[at].Text != "identity") throw new FormatException("no identity key after the prefix: " + line);
                TimelineNode fact = Pairs(tokens, ref at, null);
                if (at != tokens.Count) throw new FormatException("trailing tokens at " + at + ": " + line);
                entries.Add(new TimelineLifecycle(tokens[2].Text, tokens[3].Text, TimelineNode.Time(observed), fact, line));
            }
            return entries;
        }

        internal static List<TimelineCommand> Commands(string rowsOutput)
        {
            var commands = new List<TimelineCommand>();
            foreach (string line in rowsOutput.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                if (!line.StartsWith("timeline command ", StringComparison.Ordinal)) continue;
                List<Token> tokens = Tokens(line);
                if (tokens.Count < 10 || tokens[4].Text != "stage" || tokens[6].Text != "continuation" || tokens[8].Text != "revision")
                    throw new FormatException("not a command timeline line: " + line);
                int at = 10;
                TimelineNode fact = Pairs(tokens, ref at, null);
                if (at != tokens.Count) throw new FormatException("trailing tokens at " + at + ": " + line);
                TimelineNode meaning = fact["meaning"];
                if (!meaning.IsNone)
                {
                    if (meaning["version"].Value != "2") throw new FormatException("unsupported meaning version: " + line);
                    TimelineNode selection = meaning["read-selection"];
                    if (selection.Kind != "group" && selection.Value != "UNESTABLISHED")
                        throw new FormatException("missing read selection: " + line);
                    if (selection.Kind == "group")
                    {
                        TimelineNode kind = selection["kind"], key = selection["key-column"], row = selection["row-key"], columns = selection["columns"];
                        if (kind.Kind != "bare" || columns.Kind != "list" || !(key.IsNone || key.Kind == "text")
                            || !(row.IsNone || row.Kind == "text")) throw new FormatException("malformed read selection: " + line);
                    }
                }
                commands.Add(new TimelineCommand(long.Parse(tokens[2].Text, CultureInfo.InvariantCulture), tokens[3].Text, tokens[5].Text, tokens[7].Text, fact, line));
            }
            return commands;
        }

        private static TimelineNode Pairs(List<Token> tokens, ref int at, string close)
        {
            var group = new Dictionary<string, TimelineNode>(StringComparer.Ordinal);
            while (at < tokens.Count && !(close != null && !tokens[at].Quoted && tokens[at].Text == close))
            {
                Token key = tokens[at++];
                if (key.Quoted || at >= tokens.Count) throw new FormatException("expected a key and its value at " + at);
                group.Add(key.Text, Value(tokens, ref at, TimeKeys.Contains(key.Text)));
            }
            if (close != null)
            {
                if (at >= tokens.Count) throw new FormatException("unclosed group");
                at++;
            }
            return TimelineNode.Group(group);
        }

        private static TimelineNode Value(List<Token> tokens, ref int at, bool time)
        {
            Token token = tokens[at++];
            if (token.Quoted)
            {
                if (!time) return TimelineNode.Text(token.Text);
                if (at + 8 > tokens.Count) throw new FormatException("a time needs nine tokens at " + at);
                var fields = new string[9];
                fields[0] = token.Text;
                for (int i = 1; i < 9; i++) fields[i] = tokens[at++].Text;
                return TimelineNode.Time(fields);
            }
            if (token.Text == "none") return TimelineNode.None;
            if (token.Text == "(") return Pairs(tokens, ref at, ")");
            if (token.Text == "[")
            {
                var items = new List<TimelineNode>();
                while (at < tokens.Count && !(tokens[at].Text == "]" && !tokens[at].Quoted)) items.Add(Value(tokens, ref at, false));
                if (at >= tokens.Count) throw new FormatException("unclosed list");
                at++;
                return TimelineNode.List(items);
            }
            if (time) throw new FormatException("a time must start with its quoted clock domain at " + at);
            return TimelineNode.Bare(token.Text);
        }

        private static List<Token> Tokens(string line)
        {
            var tokens = new List<Token>();
            int at = 0;
            while (at < line.Length)
            {
                if (line[at] == ' ') { at++; continue; }
                if (line[at] != '"')
                {
                    int end = line.IndexOf(' ', at);
                    if (end < 0) end = line.Length;
                    tokens.Add(new Token(line.Substring(at, end - at), false, end));
                    at = end;
                    continue;
                }
                var text = new StringBuilder();
                at++;
                while (true)
                {
                    if (at >= line.Length) throw new FormatException("unterminated string");
                    char c = line[at++];
                    if (c == '"') break;
                    if (c != '\\') { text.Append(c); continue; }
                    char e = line[at++];
                    if (e == '"' || e == '\\') text.Append(e);
                    else if (e == 't') text.Append('\t');
                    else if (e == 'n') text.Append('\n');
                    else if (e == 'r') text.Append('\r');
                    else if (e == 'u' && line[at] == '{')
                    {
                        int close = line.IndexOf('}', at);
                        int point = int.Parse(line.Substring(at + 1, close - at - 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
                        if (point >= 0x10000) text.Append(char.ConvertFromUtf32(point));
                        else text.Append((char)point);
                        at = close + 1;
                    }
                    else throw new FormatException("unknown escape \\" + e + " at " + at);
                }
                tokens.Add(new Token(text.ToString(), true, at));
            }
            return tokens;
        }

        private struct Token
        {
            internal Token(string text, bool quoted, int rawEnd) { Text = text; Quoted = quoted; RawEnd = rawEnd; }
            internal string Text { get; }
            internal bool Quoted { get; }
            internal int RawEnd { get; }
        }
    }

    // [Constraint] One command line: its display prefix and the printed fact.
    internal sealed class TimelineCommand
    {
        internal TimelineCommand(long sequence, string admission, string stage, string continuation, TimelineNode fact, string line) { Sequence = sequence; Admission = admission; Stage = stage; Continuation = continuation; Fact = fact; Line = line; }
        internal long Sequence { get; }
        internal string Admission { get; }
        internal string Stage { get; }
        internal string Continuation { get; }
        internal TimelineNode Fact { get; }
        internal string Line { get; }
    }

    // [Constraint] One lifecycle line: the prefix's identity, kind and nine-field finding, and the separate printed fact.
    internal sealed class TimelineLifecycle
    {
        internal TimelineLifecycle(string identity, string kind, TimelineNode observed, TimelineNode fact, string line)
        { Identity = identity; Kind = kind; Observed = observed; Fact = fact; Line = line; }
        internal string Identity { get; }
        internal string Kind { get; }
        internal TimelineNode Observed { get; }
        internal TimelineNode Fact { get; }
        internal string Line { get; }
    }

    // [Constraint] One printed value: absent (none), quoted text, a bare token, a group, a list or a nine-token time.
    internal sealed class TimelineNode
    {
        internal static readonly TimelineNode None = new TimelineNode("none", null, null, null, null);
        private TimelineNode(string kind, string text, Dictionary<string, TimelineNode> pairs, List<TimelineNode> items, string[] time) { Kind = kind; Value = text; Pairs = pairs; Items = items; TimeFields = time; }
        internal string Kind { get; }
        internal string Value { get; }
        internal Dictionary<string, TimelineNode> Pairs { get; }
        internal List<TimelineNode> Items { get; }
        internal string[] TimeFields { get; }
        internal bool IsNone { get { return Kind == "none"; } }

        internal static TimelineNode Text(string text) { return new TimelineNode("text", text, null, null, null); }
        internal static TimelineNode Bare(string token) { return new TimelineNode("bare", token, null, null, null); }
        internal static TimelineNode Group(Dictionary<string, TimelineNode> pairs) { return new TimelineNode("group", null, pairs, null, null); }
        internal static TimelineNode List(List<TimelineNode> items) { return new TimelineNode("list", null, null, items, null); }
        internal static TimelineNode Time(string[] fields) { return new TimelineNode("time", null, null, null, fields); }

        // [Constraint] The member of a group by key; throws when this is not a group or the key is not printed.
        internal TimelineNode this[string key]
        {
            get
            {
                if (Pairs == null) throw new InvalidOperationException("a " + Kind + " has no key " + key);
                TimelineNode node;
                if (!Pairs.TryGetValue(key, out node)) throw new KeyNotFoundException("the printed group has no key " + key);
                return node;
            }
        }
    }
}
