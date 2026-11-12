//◆ Scope: Checks shared comment syntax, line width and the file Scope header.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Mega.ArchitectureChecks
{
    internal static class CommentGrammar
    {
        private static readonly Regex Form = new Regex("^//[◆◇] +\\S", RegexOptions.CultureInvariant);

        //◆ Scope:
        //◆   Covers:     Whole-line comment form, 120 source columns and required file Scope.
        //◆   Excludes:   Meaning, disabled text and directive messages, which supply no comment trivia.
        internal static IEnumerable<KeyValuePair<TextSpan, string>> Violations(SyntaxTree tree,
            bool requiresScope = false)
        {
            SourceText text = tree.GetText();
            string headerViolation = requiresScope ? ScopeViolation(text) : null;
            if (headerViolation != null)
                yield return new KeyValuePair<TextSpan, string>(text.Lines[0].Span, headerViolation);
            foreach (SyntaxTrivia trivia in tree.GetRoot().DescendantTrivia(descendIntoTrivia: true))
            {
                string violation = ViolationOf(trivia, text);
                if (violation != null) yield return new KeyValuePair<TextSpan, string>(trivia.Span, violation);
            }
        }

        private static string ScopeViolation(SourceText text)
        {
            const string prefix = "//◆ Scope: ";
            string scope = text.Lines[0].ToString().TrimStart('\uFEFF');
            if (!scope.StartsWith(prefix, StringComparison.Ordinal) || scope.Length == prefix.Length
                || char.IsWhiteSpace(scope[prefix.Length]))
                return "missing or malformed first-line Scope";
            int firstBodyLine = 1;
            while (firstBodyLine < text.Lines.Count && string.IsNullOrWhiteSpace(text.Lines[firstBodyLine].ToString()))
                firstBodyLine++;
            if (firstBodyLine < text.Lines.Count && text.Lines[firstBodyLine].ToString().TrimStart()
                .StartsWith("//", StringComparison.Ordinal))
                return "extra line in the top header";
            return null;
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
