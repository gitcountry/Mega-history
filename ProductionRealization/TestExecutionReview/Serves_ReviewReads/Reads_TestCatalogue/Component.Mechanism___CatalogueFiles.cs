//◆ Scope: Decode closed catalogue-home declarations and their explicit file locations.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        internal static CatalogueConfigurationAnswer DecodeConfiguration(string text, string homesFile)
        {
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 }))
                {
                    JsonElement root = document.RootElement;
                    Keys(root, "version", "homes");
                    if (Integer(root.GetProperty("version")) != 1) throw new FormatException("unsupported homes version");
                    JsonElement homes = root.GetProperty("homes");
                    if (homes.ValueKind != JsonValueKind.Array || homes.GetArrayLength() < 1 || homes.GetArrayLength() > 64)
                        throw new FormatException("homes needs between one and 64 declarations");
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    var answer = ImmutableArray.CreateBuilder<CatalogueHomeConfiguration>();
                    string folder = Path.GetDirectoryName(Path.GetFullPath(homesFile));
                    foreach (JsonElement home in homes.EnumerateArray())
                    {
                        CatalogueHomeConfiguration parsed = Home(home, folder);
                        if (!names.Add(parsed.Name)) throw new FormatException("a home name is declared more than once");
                        answer.Add(parsed);
                    }
                    return new CatalogueConfigurationAnswer(answer.ToImmutable(), null);
                }
            }
            catch (JsonException) { return Invalid("the homes file is not supported strict JSON"); }
            catch (InvalidOperationException) { return Invalid("a homes string or key has invalid Unicode"); }
            catch (FormatException failure) { return Invalid(failure.Message); }
            catch (KeyNotFoundException) { return Invalid("a required homes field is missing"); }
            catch (ArgumentException) { return Invalid("a homes path or value is invalid"); }
            catch (NotSupportedException) { return Invalid("a homes path is unsupported"); }
            catch (PathTooLongException) { return Invalid("a homes path is too long"); }
        }

        private static CatalogueConfigurationAnswer Invalid(string reason)
        { return new CatalogueConfigurationAnswer(ImmutableArray<CatalogueHomeConfiguration>.Empty, reason); }

        private static CatalogueHomeConfiguration Home(JsonElement home, string folder)
        {
            Keys(home, "name", "root", "kind", "prefix", "nameSeparator", "leafSeparator", "parts", "markers", "levels",
                "definitions", "definitionsKind", "definitionVersion", "result", "sourcePrefix", "sourceExtension");
            string name = Text(home, "name");
            string location = Location(folder, Text(home, "root"));
            string kind = Text(home, "kind");
            if (kind != "fitnesse" && kind != "junit") throw new FormatException("a home kind is unsupported");
            ImmutableArray<string> prefix = Strings(home.GetProperty("prefix"));
            string separator = Optional(home, "nameSeparator") ?? (kind == "fitnesse" ? "." : "");
            if (separator.Length > 8) throw new FormatException("the literal name separator is too long");
            string leafSeparator = Optional(home, "leafSeparator");
            if (leafSeparator != null && (kind != "fitnesse" || separator != "." || leafSeparator.Length == 0
                || leafSeparator.Length > 8 || leafSeparator.IndexOf('.') >= 0))
                throw new FormatException("leafSeparator needs a FitNesse home with dot hierarchy and a nonempty literal of up to eight non-dot characters");
            JsonElement selections = home.GetProperty("parts");
            if (selections.ValueKind != JsonValueKind.Array || selections.GetArrayLength() != 3)
                throw new FormatException("parts needs exactly three token indexes");
            var parts = ImmutableArray.CreateBuilder<int>();
            foreach (JsonElement part in selections.EnumerateArray()) parts.Add(Integer(part));
            JsonElement syntax = home.GetProperty("markers");
            Keys(syntax, "prefix", "scope", "source", "costReason");
            var markers = new CatalogueMarkers(Text(syntax, "prefix"), Text(syntax, "scope"),
                Text(syntax, "source"), Text(syntax, "costReason"));
            JsonElement levels = home.GetProperty("levels");
            if (levels.ValueKind != JsonValueKind.Array || levels.GetArrayLength() < 1 || levels.GetArrayLength() > 64)
                throw new FormatException("levels needs between one and 64 mappings");
            var mappings = ImmutableArray.CreateBuilder<CatalogueLevel>();
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement level in levels.EnumerateArray())
            {
                Keys(level, "prefix", "name", "cost");
                string path = Text(level, "prefix", true).Replace('\\', '/');
                if (!paths.Add(path)) throw new FormatException("a level path prefix is declared more than once");
                int cost = Integer(level.GetProperty("cost"));
                if (cost < 0) throw new FormatException("a level cost cannot be negative");
                mappings.Add(new CatalogueLevel(path, Text(level, "name"), cost));
            }
            JsonElement value;
            var definitions = ImmutableArray.CreateBuilder<string>();
            if (home.TryGetProperty("definitions", out value))
                foreach (string path in Strings(value)) definitions.Add(Location(location, path));
            if (kind == "fitnesse" && definitions.Count != 0)
                throw new FormatException("a native FitNesse home enumerates page definitions, not declared XML definitions");
            CatalogueReportKind definitionsKind = Report(Optional(home, "definitionsKind") ?? "junit");
            if (definitionsKind == CatalogueReportKind.Surefire || definitionsKind == CatalogueReportKind.FitNesse
                || definitionsKind == CatalogueReportKind.Record)
                throw new FormatException("the selected definitions dialect is results-only");
            CatalogueResultInput result = null;
            if (home.TryGetProperty("result", out value))
            {
                Keys(value, "path", "kind", "run", "sourceVersion", "attempt");
                CatalogueReportKind report = Report(Text(value, "kind"));
                string run = Optional(value, "run"), attempt = Optional(value, "attempt");
                if (report == CatalogueReportKind.Record)
                {
                    JsonElement ignored;
                    if (value.TryGetProperty("path", out ignored)) throw new FormatException("a Record selection has no file path");
                    if (string.IsNullOrEmpty(run)) throw new FormatException("a Record selection needs a literal run label");
                    if (attempt == "") throw new FormatException("a supplied Record attempt label cannot be empty");
                    result = new CatalogueResultInput(null, report, run, Optional(value, "sourceVersion"), attempt);
                }
                else
                {
                    if (attempt != null) throw new FormatException("an attempt selector applies only to Records");
                    result = new CatalogueResultInput(Location(location, Text(value, "path")),
                        report, run, Optional(value, "sourceVersion"));
                }
            }
            string sourcePrefix = Optional(home, "sourcePrefix");
            string extension = Optional(home, "sourceExtension");
            if ((sourcePrefix == null) != (extension == null)) throw new FormatException("source prefix and extension must be supplied together");
            if (extension != null && (extension.Length < 2 || extension[0] != '.' || extension.IndexOfAny(new[] { '/', '\\', ':' }) >= 0))
                throw new FormatException("the source extension is unsupported");
            return new CatalogueHomeConfiguration(name, location,
                kind == "fitnesse" ? CatalogueHomeKind.FitNesse : CatalogueHomeKind.JUnit,
                prefix, separator, leafSeparator, parts.ToImmutable(), markers, mappings.ToImmutable(), definitions.ToImmutable(),
                definitionsKind, Optional(home, "definitionVersion"), result, sourcePrefix, extension);
        }

        private static CatalogueReportKind Report(string word)
        {
            if (word == "junit") return CatalogueReportKind.JUnit;
            if (word == "surefire") return CatalogueReportKind.Surefire;
            if (word == "mega") return CatalogueReportKind.Mega;
            if (word == "fitnesse") return CatalogueReportKind.FitNesse;
            if (word == "record") return CatalogueReportKind.Record;
            throw new FormatException("a report dialect is unsupported");
        }

        private static string Location(string root, string path)
        {
            if (DriveRelative(path)) throw new FormatException("drive-relative or current-drive homes paths are unsupported");
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(root, path));
        }

        private static bool DriveRelative(string path)
        {
            if (!Path.IsPathRooted(path)) return false;
            string windows = path.Replace('/', '\\');
            return windows.StartsWith("\\", StringComparison.Ordinal) && !windows.StartsWith("\\\\", StringComparison.Ordinal)
                || windows.Length > 1 && windows[1] == ':' && (windows.Length < 3 || windows[2] != '\\');
        }

        private static string Text(JsonElement value, string name, bool empty = false)
        {
            JsonElement member = value.GetProperty(name);
            if (member.ValueKind != JsonValueKind.String) throw new FormatException("a homes text field has the wrong kind");
            string text = member.GetString();
            if ((!empty && text.Length == 0) || text.Length > 4096 || text.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
                throw new FormatException("a homes text field is empty, too long or contains a control character");
            return text;
        }

        private static string Optional(JsonElement value, string name)
        { JsonElement member; return value.TryGetProperty(name, out member) ? Text(value, name, true) : null; }

        private static int Integer(JsonElement value)
        {
            int number;
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out number))
                throw new FormatException("a homes integer has the wrong kind or range");
            return number;
        }

        private static ImmutableArray<string> Strings(JsonElement value)
        {
            if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > 256)
                throw new FormatException("a homes token list is not a bounded array");
            var items = ImmutableArray.CreateBuilder<string>();
            foreach (JsonElement item in value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(item.GetString()) || item.GetString().Length > 4096
                    || item.GetString().IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
                    throw new FormatException("a homes token is missing, empty or too long");
                items.Add(item.GetString());
            }
            return items.ToImmutable();
        }

        private static void Keys(JsonElement value, params string[] allowed)
        {
            if (value.ValueKind != JsonValueKind.Object) throw new FormatException("a homes object has the wrong kind");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty property in value.EnumerateObject())
            {
                bool known = false;
                foreach (string key in allowed) if (property.Name == key) known = true;
                if (!known || !seen.Add(property.Name)) throw new FormatException("a homes field is unknown or repeated");
            }
        }
    }
}
