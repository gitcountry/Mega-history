//◆ The comment grammar: one implementation for every authored C# source. BoundaryGuard decides which sources it reads
//◆ and reports each violation as MEGA017.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Mega.ArchitectureChecks
{
    internal static class CommentGrammar
    {
        //◆ A comment is one whole source line of this form. Spaces after the symbol are layout.
        private static readonly Regex Form = new Regex("^//[◆◇] +\\S", RegexOptions.CultureInvariant);

        //◆ Form and position only: width and meaning stay review. Disabled preprocessor text and directive message
        //◆ text (#region, #warning, #error) hold no comment trivia, so a comment inside them is not seen.
        internal static IEnumerable<KeyValuePair<TextSpan, string>> Violations(SyntaxTree tree)
        {
            SourceText text = tree.GetText();
            foreach (SyntaxTrivia trivia in tree.GetRoot().DescendantTrivia(descendIntoTrivia: true))
            {
                string violation = ViolationOf(trivia, text);
                if (violation != null) yield return new KeyValuePair<TextSpan, string>(trivia.Span, violation);
            }
        }

        private static string ViolationOf(SyntaxTrivia trivia, SourceText text)
        {
            if (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)) return "a block comment";
            if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)) return "a documentation comment";
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)) return null;
            int lineStart = text.Lines.GetLineFromPosition(trivia.SpanStart).Start;
            if (!string.IsNullOrWhiteSpace(text.ToString(TextSpan.FromBounds(lineStart, trivia.SpanStart)))) return "a trailing comment";
            return Form.IsMatch(trivia.ToString()) ? null : "an unmarked comment";
        }
    }
}
