//◆ Scope: Decode bounded JUnit and exact-page FitNesse XML without external XML resolution.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        private sealed class ReportCapacity : FormatException { }
        public ImmutableArray<string> Tokens(string className, string member, string separator, string leafSeparator, out string ruleLeaf)
        {
            var tokens = ImmutableArray.CreateBuilder<string>();
            if (!string.IsNullOrEmpty(className)) tokens.AddRange(className.Split('.'));
            if (string.IsNullOrEmpty(separator)) tokens.Add(member);
            else tokens.AddRange(member.Split(new[] { separator }, StringSplitOptions.None));
            ruleLeaf = null;
            if (leafSeparator != null)
            {
                string leaf = tokens[tokens.Count - 1];
                int split = leaf.IndexOf(leafSeparator, StringComparison.Ordinal);
                if (split >= 0)
                {
                    int ruleStart = split + leafSeparator.Length;
                    ruleLeaf = split == 0 || ruleStart == leaf.Length || leaf.LastIndexOf(leafSeparator, StringComparison.Ordinal) != split
                        ? "" : leaf.Substring(ruleStart);
                }
            }
            return tokens.ToImmutable();
        }

        internal static CatalogueParsedReport DecodeReport(string text, CatalogueReportKind kind,
            bool results, int maximumTests)
        {
            if (kind == CatalogueReportKind.Record) return BadReport("native results require the Record read capabilities");
            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null, MaxCharactersInDocument = text.Length + 1L };
                var document = new XmlDocument { XmlResolver = null };
                using (var source = new StringReader(text))
                using (XmlReader reader = XmlReader.Create(source, settings)) document.Load(reader);
                XmlElement root = document.DocumentElement;
                if (kind == CatalogueReportKind.FitNesse && results && root?.Name == "testResults" && root.NamespaceURI.Length == 0)
                    return ReadFitNessePageResult(root, maximumTests);
                if (root == null || root.NamespaceURI.Length != 0
                    || (root.Name != "testsuites" && root.Name != "testsuite"))
                    return BadReport("the report root is not a supported JUnit shape");
                var cases = ImmutableArray.CreateBuilder<CatalogueReportedCase>();
                ReadSuite(root, kind, results, maximumTests, 0, cases);
                return new CatalogueParsedReport(cases.ToImmutable(), Attribute(root, "sourceVersion"),
                    Attribute(root, "scope"), null, Attribute(root, "run"), ReportTime(Attribute(root, "observedAt")));
            }
            catch (ReportCapacity) { return new CatalogueParsedReport(ImmutableArray<CatalogueReportedCase>.Empty,
                null, null, "the report exceeds the test bound", null, null, true); }
            catch (XmlException) { return BadReport("the report is malformed XML or uses a prohibited declaration"); }
            catch (FormatException failure) { return BadReport(failure.Message); }
        }

        private static CatalogueParsedReport BadReport(string reason)
        { return new CatalogueParsedReport(ImmutableArray<CatalogueReportedCase>.Empty, null, null, reason); }

        private static CatalogueParsedReport ReadFitNessePageResult(XmlElement root, int maximum)
        {
            if (maximum < 1) throw new ReportCapacity();
            const string unsupported = "the native FitNesse result does not establish exactly one page and its counts";
            string version = OneElement(root, "FitNesseVersion").InnerText;
            if (version != "v20260313") return BadReport("the native FitNesse result version is unsupported");
            string name = OneElement(root, "rootPath").InnerText;
            XmlElement result = OneElement(root, "result");
            string leaf = name.Substring(name.LastIndexOf('.') + 1);
            if (name.Length == 0 || name.Length > 512 || name.Trim() != name
                || leaf != OneElement(result, "relativePageName").InnerText) return BadReport(unsupported);
            XmlElement counts = OneElement(result, "counts");
            int right = FitNesseCount(counts, "right");
            int wrong = FitNesseCount(counts, "wrong");
            int errors = FitNesseCount(counts, "exceptions");
            FitNesseCount(counts, "ignores");
            string raw = wrong > 0 ? (errors > 0 ? "failure+error" : "failure") : errors > 0 ? "error" : "testcase";
            string message = "right assertions: " + right.ToString(CultureInfo.InvariantCulture);
            if (wrong > 0) message += "\nwrong assertions: " + wrong.ToString(CultureInfo.InvariantCulture);
            if (errors > 0) message += "\nexceptions: " + errors.ToString(CultureInfo.InvariantCulture);
            var page = new CatalogueReportedCase(name, "", name, null, 0, 0, null, false, true, false, raw, message,
                ImmutableArray<CatalogueAttempt>.Empty, right, reportedPageElapsedMilliseconds: FitNessePageElapsedMilliseconds(result));
            return new CatalogueParsedReport(ImmutableArray.Create(page), null, null, null, null,
                ReportTime(OneElement(result, "date").InnerText));
        }

        private static int? FitNessePageElapsedMilliseconds(XmlElement result)
        {
            XmlElement timing = null;
            foreach (XmlNode child in result.ChildNodes)
            {
                if (!(child is XmlElement candidate) || candidate.LocalName != "runTimeInMillis") continue;
                if (timing != null || candidate.NamespaceURI.Length != 0 || candidate.HasAttributes
                    || candidate.ChildNodes.Count != 1 || candidate.FirstChild.NodeType != XmlNodeType.Text) return null;
                timing = candidate;
            }
            return timing != null && int.TryParse(timing.InnerText, NumberStyles.None, CultureInfo.InvariantCulture,
                out int milliseconds) ? milliseconds : (int?)null;
        }

        private static XmlElement OneElement(XmlElement parent, string name)
        {
            XmlNodeList matches = parent.SelectNodes(name);
            if (matches.Count != 1) throw new FormatException("the native FitNesse result needs exactly one " + name);
            return (XmlElement)matches[0];
        }

        private static int FitNesseCount(XmlElement counts, string name)
        {
            string word = OneElement(counts, name).InnerText;
            if (!int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                throw new FormatException("the native FitNesse page count is invalid: " + name);
            return value;
        }

        private static void ReadSuite(XmlElement suite, CatalogueReportKind kind, bool results, int maximum, int depth,
            ImmutableArray<CatalogueReportedCase>.Builder cases)
        {
            if (depth > 64) throw new FormatException("the report suite nesting exceeds the supported bound");
            foreach (XmlNode node in suite.ChildNodes)
            {
                XmlElement child = node as XmlElement;
                if (child == null) continue;
                if (child.NamespaceURI.Length != 0) throw new FormatException("namespaced report entries are unsupported");
                if (child.Name == "testsuite") ReadSuite(child, kind, results, maximum, depth + 1, cases);
                else if (child.Name == "testcase")
                {
                    if (suite.Name != "testsuite") throw new FormatException("a testcase needs a containing testsuite");
                    if (cases.Count >= maximum) throw new ReportCapacity();
                    cases.Add(ReadCase(child, Attribute(suite, "name"), kind, results));
                }
            }
        }

        private static CatalogueReportedCase ReadCase(XmlElement element, string container,
            CatalogueReportKind kind, bool results)
        {
            string name = Attribute(element, "name");
            if (string.IsNullOrEmpty(name)) throw new FormatException("a testcase name is missing");
            int first = Line(element, "line"), last = Line(element, "endLine");
            if (last != 0 && (first == 0 || last < first)) throw new FormatException("a testcase span is invalid");
            int declaration = kind == CatalogueReportKind.Mega ? Line(element, "declarationLine") : 0;
            if (declaration != 0 && (first == 0 || declaration < first || declaration > last))
                throw new FormatException("a native declaration boundary is outside its source span");
            string skeletonWord = Attribute(element, "skeleton");
            if (skeletonWord != null && skeletonWord != "true" && skeletonWord != "false")
                throw new FormatException("a testcase skeleton flag is unsupported");
            string raw = kind == CatalogueReportKind.Mega ? Attribute(element, "outcome") : "testcase";
            int? assertions = null;
            if (kind == CatalogueReportKind.FitNesse)
            {
                if (!string.IsNullOrEmpty(Attribute(element, "classname")))
                    throw new FormatException("the native FitNesse dialect identifies pages by name, not classname");
                int count;
                if (int.TryParse(Attribute(element, "assertions"), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out count) && count >= 0) assertions = count;
            }
            bool contradictory = false;
            string message = kind == CatalogueReportKind.Mega ? Attribute(element, "message") : null;
            int terminal = 0, flakes = 0, reruns = 0, failureElements = 0, errorElements = 0;
            var firstFailures = new List<CatalogueAttempt>();
            var retryFailures = new List<CatalogueAttempt>();
            foreach (XmlNode node in element.ChildNodes)
            {
                XmlElement child = node as XmlElement;
                if (child == null) continue;
                string word = child.Name;
                bool ordinary = word == "failure" || word == "error" || word == "skipped";
                bool flaky = word == "flakyFailure" || word == "flakyError";
                bool rerun = word == "rerunFailure" || word == "rerunError";
                if (!ordinary && !flaky && !rerun) continue;
                if (child.NamespaceURI.Length != 0) throw new FormatException("a reported outcome namespace is unsupported");
                if ((flaky || rerun) && kind != CatalogueReportKind.Surefire)
                    throw new FormatException("retry elements require the explicit Surefire dialect");
                if (kind == CatalogueReportKind.Mega)
                    throw new FormatException("a native result cannot mix foreign outcome elements");
                string detail = Message(child);
                if (ordinary)
                {
                    terminal++;
                    if (word == "failure") failureElements++;
                    if (word == "error") errorElements++;
                    if (terminal == 1) { raw = word; message = kind == CatalogueReportKind.FitNesse ? word + ": " + detail : detail; }
                    else if (kind == CatalogueReportKind.FitNesse) { raw = raw + "+" + word; message = message + "\n" + word + ": " + detail; }
                    firstFailures.Add(new CatalogueAttempt(0, word, detail));
                }
                else if (flaky)
                {
                    flakes++;
                    if (flakes == 1) { raw = word; message = detail; }
                    retryFailures.Add(new CatalogueAttempt(0, word, detail));
                }
                else { reruns++; retryFailures.Add(new CatalogueAttempt(0, word, detail)); }
            }
            bool nativePair = kind == CatalogueReportKind.FitNesse && terminal == 2 && failureElements == 1 && errorElements == 1;
            if (terminal > 1 && !nativePair || (flakes > 0 && (terminal > 0 || reruns > 0))
                || (reruns > 0 && (terminal != 1 || raw == "skipped"))) contradictory = true;
            if (kind == CatalogueReportKind.FitNesse && raw == "testcase")
                message = "right assertions: " + (assertions.HasValue ? assertions.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unestablished");
            var attempts = ImmutableArray.CreateBuilder<CatalogueAttempt>();
            if (results && kind == CatalogueReportKind.Surefire && !contradictory)
            {
                if (reruns > 0)
                    foreach (CatalogueAttempt attempt in firstFailures)
                        attempts.Add(new CatalogueAttempt(attempts.Count + 1, attempt.RawOutcome, attempt.Message));
                foreach (CatalogueAttempt attempt in retryFailures)
                    attempts.Add(new CatalogueAttempt(attempts.Count + 1, attempt.RawOutcome, attempt.Message));
                if (flakes > 0) attempts.Add(new CatalogueAttempt(attempts.Count + 1, "testcase", null));
            }
            return new CatalogueReportedCase(container, Attribute(element, "classname") ?? "", name,
                Attribute(element, "file"), first, last, Attribute(element, "sourceSha256"), skeletonWord == "true",
                results, contradictory, raw, message, attempts.ToImmutable(), assertions, declaration);
        }

        private static string Attribute(XmlElement element, string name)
        { return element.HasAttribute(name) ? element.GetAttribute(name) : null; }

        private static DateTimeOffset? ReportTime(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            bool zone = value.EndsWith("Z", StringComparison.Ordinal) || value.Length >= 6
                && (value[value.Length - 6] == '+' || value[value.Length - 6] == '-')
                && value[value.Length - 3] == ':';
            DateTimeOffset parsed;
            return zone && DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out parsed) ? parsed : (DateTimeOffset?)null;
        }

        private static int Line(XmlElement element, string name)
        {
            string value = Attribute(element, name);
            if (value == null) return 0;
            int line;
            if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out line) || line < 1)
                throw new FormatException("a testcase source line is invalid");
            return line;
        }

        private static string Message(XmlElement element)
        {
            string detail = Attribute(element, "message");
            if (!string.IsNullOrEmpty(detail)) return detail.Length > 4096 ? detail.Substring(0, 4096) : detail;
            var text = new StringBuilder();
            foreach (XmlNode node in element.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Text && node.NodeType != XmlNodeType.CDATA) continue;
                string value = node.Value;
                int count = Math.Min(4096 - text.Length, value.Length);
                text.Append(value, 0, count);
                if (text.Length == 4096) break;
            }
            return text.ToString();
        }
    }
}
