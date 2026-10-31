//◆ Checks shared comment and role-dependent header syntax.
//◆ Best-known arts: small grammar; one validation source.
//◇ Minimal sufficiency: checks form only; no prose classifier or file exception registry.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Mega.ArchitectureChecks
{
    internal enum HeaderRequirement { None, PurposeOnly, Engineering }

    internal static class CommentGrammar
    {
        //◆ A comment is one whole source line of this form. Spaces after the symbol are layout.
        private static readonly Regex Form = new Regex("^//[◆◇] +\\S", RegexOptions.CultureInvariant);

        //◆ Check form, whole-line position and 120 source columns; meaning stays review. Disabled/directive message
        //◆ text (#region, #warning, #error) hold no comment trivia, so a comment inside them is not seen.
        internal static IEnumerable<KeyValuePair<TextSpan, string>> Violations(SyntaxTree tree,
            HeaderRequirement header = HeaderRequirement.None)
        {
            SourceText text = tree.GetText();
            string headerViolation = HeaderViolation(text, header);
            if (headerViolation != null)
                yield return new KeyValuePair<TextSpan, string>(text.Lines[0].Span, headerViolation);
            foreach (SyntaxTrivia trivia in tree.GetRoot().DescendantTrivia(descendIntoTrivia: true))
            {
                string violation = ViolationOf(trivia, text);
                if (violation != null) yield return new KeyValuePair<TextSpan, string>(trivia.Span, violation);
            }
        }

        private static string HeaderViolation(SourceText text, HeaderRequirement header)
        {
            if (header == HeaderRequirement.None) return null;
            string purpose = Line(text, 0);
            if (!HasContent(purpose, "//◆ ") || purpose.StartsWith("//◆ Best-known arts:", StringComparison.Ordinal))
                return "missing first-line purpose";
            int lines = header == HeaderRequirement.Engineering ? 3 : 1;
            if (lines == 3)
            {
                if (!HasContent(Line(text, 1), "//◆ Best-known arts: "))
                    return "missing second-line Best-known arts field";
                if (!HasContent(Line(text, 2), "//◇ Minimal sufficiency: "))
                    return "missing third-line Minimal sufficiency field";
            }
            while (lines < text.Lines.Count && string.IsNullOrWhiteSpace(Line(text, lines))) lines++;
            if (Line(text, lines).StartsWith("//", StringComparison.Ordinal))
                return "extra line in the top header";
            return null;
        }

        private static string Line(SourceText text, int index)
        {
            return index >= text.Lines.Count ? "" : text.Lines[index].ToString().TrimStart('\uFEFF', ' ', '\t');
        }

        private static bool HasContent(string text, string prefix)
        {
            return text.StartsWith(prefix, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(text.Substring(prefix.Length));
        }

        private static string ViolationOf(SyntaxTrivia trivia, SourceText text)
        {
            if (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)) return "a block comment";
            if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)) return "a documentation comment";
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)) return null;
            TextLine line = text.Lines.GetLineFromPosition(trivia.SpanStart);
            int lineStart = line.Start;
            if (!string.IsNullOrWhiteSpace(text.ToString(TextSpan.FromBounds(lineStart, trivia.SpanStart)))) return "a trailing comment";
            if (line.Span.Length > 120) return "a comment line exceeding 120 columns";
            return Form.IsMatch(trivia.ToString()) ? null : "an unmarked comment";
        }
    }
}
