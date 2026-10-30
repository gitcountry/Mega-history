// ◆ The shipped receiving-v1 launch profile as live product cases receive it: loaded once from the copy beside this
//   assembly, checked against the setting names the shipping runtime reads, refused closed on any gap.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Mega.Tests.ProductGoals
{
    // [Constraint] Values come only from BuildVerification/LaunchProfiles/receiving-v1.json (O's file, copied beside
    //   this assembly by the project); no value is written here. A missing or unreadable file, another schema, name
    //   or version, a value that is not a positive decimal string (the stage's own Read-LaunchProfile rule), a name
    //   outside RequiredNames or a RequiredNames entry it lacks throws before any process starts. RequiredNames lists
    //   names only: every non-path RuntimeDeployment setting. The five per-launch paths (runtime and browser images,
    //   data and publication roots, evidence settings) and the fixture-entry settings stay with the launching case.
    internal static class ReceivingLaunchProfile
    {
        internal const string FileName = "receiving-v1.json";

        internal static readonly string[] RequiredNames =
        {
            "MEGA_DISPATCH_ACTIVE_BINDING_CAPACITY", "MEGA_DISPATCH_WINDOW_ITEMS", "MEGA_EI_DECODED_ROW_BYTES", "MEGA_EI_MAX_READS",
            "MEGA_EI_PAGE_BYTES", "MEGA_EI_PAGE_ITEMS", "MEGA_EI_READ_LIFETIME_MS", "MEGA_EI_STATE_BYTES_PER_READ",
            "MEGA_EI_STATE_BYTES_TOTAL", "MEGA_EI_WORK_BYTES", "MEGA_ENCODER_CHARGED_BYTES_TOTAL", "MEGA_ENCODER_NATIVE_RESERVE_BYTES",
            "MEGA_ER_CATALOG_WINDOW_ITEMS", "MEGA_ER_COMPACT_COMMAND_CAPACITY", "MEGA_ER_DECODED_REVISION_BYTES", "MEGA_ER_ENCODED_REVISION_BYTES",
            "MEGA_ER_MAX_SCANS", "MEGA_ER_MAX_UNSETTLED_BINDINGS", "MEGA_ER_MAX_UNSETTLED_BYTES", "MEGA_ER_PAGE_BYTES",
            "MEGA_ER_PAGE_ITEMS", "MEGA_ER_READ_SCRATCH_BYTES", "MEGA_ER_RETAINED_BYTES_PER_SCAN", "MEGA_ER_RETAINED_BYTES_TOTAL",
            "MEGA_ER_SCAN_LIFETIME_MS", "MEGA_ER_WORK_BYTES", "MEGA_ER_WORK_REVISIONS", "MEGA_ER_WRITER_SCRATCH_BYTES",
            "MEGA_OPERATOR_READ_TIMEOUT_MS", "MEGA_REPORT_WRITE_TIMEOUT_MS", "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "MEGA_REVIEW_FINAL_WAIT_BYTES",
            "MEGA_REVIEW_LOCATE_BYTES", "MEGA_REVIEW_MAX_CONCURRENT_PER_UNIT", "MEGA_REVIEW_OUTPUT_COPY_BUFFER_BYTES", "MEGA_REVIEW_OUTPUT_SEGMENT_CHARACTERS",
            "MEGA_REVIEW_OUTPUT_TRANSIENT_BYTES", "MEGA_REVIEW_PAGE_BYTES", "MEGA_REVIEW_PAGE_ITEMS", "MEGA_REVIEW_READINESS_BYTES",
            "MEGA_REVIEW_SLICE_BYTES", "MEGA_REVIEW_SOURCE_QUANTUM_BYTES", "MEGA_REVIEW_SOURCE_QUANTUM_REVISIONS", "MEGA_SRB_DECODED_ROW_BYTES",
            "MEGA_SRB_MAX_ACTIVE_PUBLICATIONS", "MEGA_SRB_MAX_READS", "MEGA_SRB_MAX_TIMELINE_RUN_ROWS", "MEGA_SRB_PUBLICATION_RESIDENT_BYTES",
            "MEGA_SRB_READ_LIFETIME_MS", "MEGA_SRB_STATE_BYTES_PER_READ", "MEGA_SRB_STATE_BYTES_TOTAL", "MEGA_SRB_TOTAL_PUBLICATION_RESIDENT_BYTES",
            "MEGA_SRB_WORK_BYTES", "MEGA_EXCHANGE_TIMEOUT_MS", "MEGA_WORKER_LAUNCH_TIMEOUT_MS", "MEGA_RECONCILIATION_TIMEOUT_MS",
            "MEGA_WORKER_WAITER_TIMEOUT_MS", "MEGA_BROWSER_VIEWPORT_WIDTH", "MEGA_BROWSER_VIEWPORT_HEIGHT", "MEGA_CHANNEL_MAX_FRAME_BYTES",
        };

        private static readonly Lazy<Loaded> Profile = new Lazy<Loaded>(Load);

        internal static IReadOnlyDictionary<string, string> Environment { get { return Profile.Value.Settings; } }

        // [Constraint] The loaded file's sha256: every live case prints it and names it in its Describe, so each run is
        //   tied to the profile it ran under.
        internal static string Sha256 { get { return Profile.Value.Sha256; } }

        // [Constraint] Adds every profile setting to a case's environment. A name the case already set is refused:
        //   only a case that deliberately tests a capacity refusal replaces a named profile key, after this call and
        //   with its own header Constraint saying so.
        internal static void AddTo(IDictionary<string, string> environment)
        {
            foreach (KeyValuePair<string, string> setting in Environment)
            {
                if (environment.ContainsKey(setting.Key)) throw new InvalidOperationException(setting.Key + " is set by the case and by " + FileName + "; the profile owns it");
                environment.Add(setting.Key, setting.Value);
            }
        }

        private static Loaded Load()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName);
            if (!File.Exists(path)) throw new FileNotFoundException("the shipped launch profile is not beside the test assembly", path);
            byte[] bytes = File.ReadAllBytes(path);
            var settings = new Dictionary<string, string>(StringComparer.Ordinal);
            using (JsonDocument document = JsonDocument.Parse(bytes))
            {
                JsonElement root = document.RootElement;
                if (Text(root, "schema") != "mega.runtime-launch-profile" || Text(root, "name") != "receiving-v1" ||
                    !root.TryGetProperty("version", out JsonElement version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number) || number != 1)
                    throw new InvalidDataException(path + " is not the mega.runtime-launch-profile receiving-v1, version 1");
                if (!root.TryGetProperty("environment", out JsonElement environment) || environment.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException(path + " holds no environment object");
                foreach (JsonProperty setting in environment.EnumerateObject())
                {
                    if (setting.Value.ValueKind != JsonValueKind.String || !PositiveDecimal(setting.Value.GetString()))
                        throw new InvalidDataException(path + " gives " + setting.Name + " no positive decimal value");
                    settings.Add(setting.Name, setting.Value.GetString());
                }
            }
            string[] missing = RequiredNames.Where(name => !settings.ContainsKey(name)).ToArray();
            string[] unknown = settings.Keys.Where(name => Array.IndexOf(RequiredNames, name) < 0).ToArray();
            if (missing.Length != 0 || unknown.Length != 0)
                throw new InvalidDataException(path + " lacks [" + string.Join(", ", missing) + "] and adds [" + string.Join(", ", unknown) + "]");
            using (var sha = SHA256.Create())
                return new Loaded(settings, BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
        }

        private static bool PositiveDecimal(string value)
        {
            return !string.IsNullOrEmpty(value) && value.Length <= 19 && value[0] >= '1' && value[0] <= '9' && value.All(c => c >= '0' && c <= '9');
        }

        private static string Text(JsonElement root, string name)
        {
            return root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        private sealed class Loaded
        {
            internal Loaded(Dictionary<string, string> settings, string sha256) { Settings = settings; Sha256 = sha256; }
            internal IReadOnlyDictionary<string, string> Settings { get; }
            internal string Sha256 { get; }
        }
    }
}
