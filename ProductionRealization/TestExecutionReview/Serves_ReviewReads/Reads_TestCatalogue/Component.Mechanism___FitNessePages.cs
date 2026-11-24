//◆ Scope: Decode the pinned file-page property forms and explicit marker-only placeholders, without running a page.
using System;
using System.IO;
using System.Xml;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        public CataloguePage Page(string name, string text, string legacyProperties, CatalogueMarkers markers)
        { return DecodePage(name, text, legacyProperties, markers); }

        internal static CataloguePage DecodePage(string name, string text, string legacyProperties, CatalogueMarkers markers)
        {
            try
            {
                if (name.EndsWith(".wiki", StringComparison.OrdinalIgnoreCase)) name = Path.GetFileNameWithoutExtension(name);
                bool? test = null, suite = null;
                bool pruned = false;
                string[] lines = text.Split('\n');
                int first = 0;
                if (legacyProperties != null)
                {
                    var document = new XmlDocument { XmlResolver = null };
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null, MaxCharactersInDocument = legacyProperties.Length + 1L };
                    using (var source = new StringReader(legacyProperties))
                    using (XmlReader reader = XmlReader.Create(source, settings)) document.Load(reader);
                    XmlElement root = document.DocumentElement;
                    if (root == null || root.Name != "properties" || root.NamespaceURI.Length != 0)
                        throw new FormatException("the legacy page properties shape is unsupported");
                    //◇ CiteReliedOnFact:
                    //◇   Source: FitNesse.PageProperties@20260313
                    //◇   Fact: The observed legacy Test property's presence marks it, including a literal false value.
                    test = root.SelectSingleNode("Test") != null ? (bool?)true : null;
                    suite = root.SelectSingleNode("Suite") != null ? (bool?)true : null;
                    pruned = root.SelectSingleNode("Prune") != null;
                }
                else if (lines.Length > 0 && lines[0].Trim() == "---")
                {
                    bool ended = false;
                    for (int at = 1; at < lines.Length; at++)
                    {
                        string line = lines[at].Trim();
                        if (line == "---") { first = at + 1; ended = true; break; }
                        if (line.Length == 0) continue;
                        int colon = line.IndexOf(':');
                        string key = colon < 0 ? line : line.Substring(0, colon).Trim();
                        if (key != "Test" && key != "Suite" && key != "Prune") continue;
                        string value = colon < 0 ? "true" : line.Substring(colon + 1).Trim();
                        if (value != "true" && value != "false")
                            throw new FormatException("an interpreted page property has an unsupported value");
                        bool flag = value == "true";
                        if (key == "Test")
                        { if (test.HasValue) throw new FormatException("Test is declared twice"); test = flag; }
                        else if (key == "Suite")
                        { if (suite.HasValue) throw new FormatException("Suite is declared twice"); suite = flag; }
                        else pruned = flag;
                    }
                    if (!ended) throw new FormatException("the page property header is not closed");
                }
                bool isSuite = suite ?? name.StartsWith("Suite", StringComparison.Ordinal);
                bool isTest = test ?? (name.StartsWith("Test", StringComparison.Ordinal)
                    || name.EndsWith("Test", StringComparison.Ordinal) || name.StartsWith("Example", StringComparison.Ordinal)
                    || name.EndsWith("Example", StringComparison.Ordinal));
                if (isSuite && isTest) throw new FormatException("the page's test and suite properties overlap");
                if (name == "SetUp" || name == "TearDown" || name == "SuiteSetUp" || name == "SuiteTearDown")
                { isTest = false; isSuite = false; }
                bool skeleton = true;
                for (int at = first; at < lines.Length; at++)
                {
                    string authored = lines[at];
                    string line = authored.Trim();
                    //◇ CiteReliedOnFact:
                    //◇   Source: FitNesse.MarkupComments@20260313
                    //◇   Fact: An unindented # begins a line comment. Check each following line on its own.
                    if (line.Length == 0 || authored[0] == '#' || line.Equals("todo", StringComparison.OrdinalIgnoreCase)
                        || line.Equals("fixme", StringComparison.OrdinalIgnoreCase)) continue;
                    if (line.StartsWith(markers.Prefix, StringComparison.Ordinal)
                        && line[0] != '|' && !line.StartsWith("!|", StringComparison.Ordinal)
                        && !IsDirective(line, "!include") && !IsDirective(line, "!define"))
                    {
                        string value = line.Substring(markers.Prefix.Length).TrimStart();
                        if (value.StartsWith(markers.Scope, StringComparison.Ordinal)
                            || value.StartsWith(markers.Source, StringComparison.Ordinal)
                            || value.StartsWith(markers.CostReason, StringComparison.Ordinal)
                            || markers.Level != null && value.StartsWith(markers.Level, StringComparison.Ordinal)) continue;
                    }
                    skeleton = false;
                    break;
                }
                return new CataloguePage(name, isTest, isSuite, pruned, skeleton, first + 1, null, lines.Length);
            }
            catch (XmlException) { return BadPage(name, "the legacy page properties are malformed or prohibited XML"); }
            catch (FormatException failure) { return BadPage(name, failure.Message); }
        }

        private static bool IsDirective(string line, string directive)
        {
            return line.StartsWith(directive, StringComparison.OrdinalIgnoreCase)
                && (line.Length == directive.Length || char.IsWhiteSpace(line[directive.Length]));
        }

        private static CataloguePage BadPage(string name, string reason)
        { return new CataloguePage(name, false, false, false, false, 0, reason); }
    }
}
