//◆ Scope: Decode the bounded, exact selector receipt that accompanies one admitted FitNesse result.
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Collections.Immutable;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        private sealed class CatalogueSelection
        {
            internal readonly Dictionary<string, SelectedPage> Pages = new Dictionary<string, SelectedPage>(StringComparer.Ordinal);
            internal string Home;
            internal string Run;
            internal string Key;
            internal string Value;
        }

        private sealed class SelectedPage
        {
            internal SelectedPage(string sha256, HashSet<int> lines) { Sha256 = sha256; Lines = lines; }
            internal string Sha256 { get; }
            internal HashSet<int> Lines { get; }
        }

        public ImmutableArray<CatalogueDimensionPage> BindSelection(string text, string home, string run,
            ImmutableArray<CatalogueDimensionPage> pages, ImmutableArray<string> reportedPages, int maximumEntries)
        {
            CatalogueSelection receipt = ReadSelection(text, maximumEntries);
            if (receipt == null || receipt.Run != run || receipt.Home != home || receipt.Pages.Count != pages.Length)
                return default;
            var results = new HashSet<string>(reportedPages, StringComparer.Ordinal);
            var bound = ImmutableArray.CreateBuilder<CatalogueDimensionPage>();
            bool knownKey = false;
            foreach (CatalogueDimensionPage page in pages)
            {
                if (page.Reason != null || !receipt.Pages.TryGetValue(page.Page, out SelectedPage selected)
                    || page.SourceSha256 != selected.Sha256) return default;
                int matching = 0;
                var rows = ImmutableArray.CreateBuilder<CatalogueDimensionRow>();
                foreach (CatalogueDimensionRow row in page.Rows)
                {
                    bool matches = false;
                    foreach (CatalogueDimensionValue dimension in row.Dimensions)
                    {
                        if (dimension.Name != receipt.Key) continue;
                        knownKey = true;
                        matches = dimension.Value == receipt.Value;
                    }
                    if (matches != selected.Lines.Contains(row.Line)) return default;
                    if (matches) matching++;
                    rows.Add(new CatalogueDimensionRow(row.Line, row.Dimensions,
                        matches ? CatalogueSliceSelection.Selected : CatalogueSliceSelection.NotRun));
                }
                if (matching != selected.Lines.Count) return default;
                if (matching != 0) results.Remove(page.Page);
                bound.Add(new CatalogueDimensionPage(page.Home, page.Page, page.File, page.SourceSha256, rows.ToImmutable()));
            }
            return knownKey && results.Count == 0 ? bound.ToImmutable() : default;
        }

        private static CatalogueSelection ReadSelection(string source, int maximumEntries)
        {
            try
            {
                using (JsonDocument document = JsonDocument.Parse(source, new JsonDocumentOptions { MaxDepth = 12 }))
                {
                    JsonElement root = document.RootElement;
                    if (!SelectionKeys(root, "version", "home", "run", "key", "value", "pages")
                        || !SelectionInteger(root.GetProperty("version"), out int version) || version != 1) return null;
                    var receipt = new CatalogueSelection
                    {
                        Home = SelectionText(root.GetProperty("home"), 128),
                        Run = SelectionText(root.GetProperty("run"), 128),
                        Key = SelectionText(root.GetProperty("key"), 64),
                        Value = SelectionText(root.GetProperty("value"), 128),
                    };
                    if (receipt.Home == null || receipt.Run == null || !SelectorName(receipt.Key)
                        || !SelectorValue(receipt.Value)) return null;
                    JsonElement pages = root.GetProperty("pages");
                    if (pages.ValueKind != JsonValueKind.Array || pages.GetArrayLength() == 0
                        || pages.GetArrayLength() > maximumEntries) return null;
                    int entries = 0;
                    foreach (JsonElement page in pages.EnumerateArray())
                    {
                        if (!SelectionKeys(page, "page", "sourceSha256", "selected")) return null;
                        string name = SelectionText(page.GetProperty("page"), 512);
                        string sha = SelectionText(page.GetProperty("sourceSha256"), 64);
                        JsonElement selected = page.GetProperty("selected");
                        if (name == null || !Hash(sha) || selected.ValueKind != JsonValueKind.Array
                            || selected.GetArrayLength() > maximumEntries - entries
                            || receipt.Pages.ContainsKey(name)) return null;
                        var lines = new HashSet<int>();
                        foreach (JsonElement element in selected.EnumerateArray())
                            if (!SelectionInteger(element, out int line) || line < 1 || !lines.Add(line)) return null;
                        entries += lines.Count;
                        receipt.Pages.Add(name, new SelectedPage(sha, lines));
                    }
                    return receipt;
                }
            }
            catch (JsonException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        private static bool SelectionKeys(JsonElement value, params string[] names)
        {
            if (value.ValueKind != JsonValueKind.Object) return false;
            var remaining = new HashSet<string>(names, StringComparer.Ordinal);
            foreach (JsonProperty entry in value.EnumerateObject())
                if (!remaining.Remove(entry.Name)) return false;
            return remaining.Count == 0;
        }

        private static bool SelectionInteger(JsonElement value, out int number)
        { number = 0; return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number); }

        private static string SelectionText(JsonElement element, int maximum)
        {
            if (element.ValueKind != JsonValueKind.String) return null;
            string value = element.GetString();
            if (value.Length == 0 || value.Length > maximum || value.Trim() != value) return null;
            foreach (char ch in value) if (char.IsControl(ch)) return null;
            return value;
        }

        private static bool Hash(string value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char ch in value)
                if ((ch < '0' || ch > '9') && (ch < 'a' || ch > 'f')) return false;
            return true;
        }
    }
}
