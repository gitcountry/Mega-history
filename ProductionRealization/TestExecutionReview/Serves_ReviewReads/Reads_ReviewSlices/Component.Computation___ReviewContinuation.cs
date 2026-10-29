// ◆ Opaque review continuations bind qualified source prefixes, filter and original sort/ordinal position.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] rr1 carried no prefix pins: it is refused as an obsolete/malformed continuation, never upgraded
    //   with current data. rr2 foreign binding/filter/source is Refused; a valid old prefix unavailable at its owner
    //   stays Unavailable/Expired/Cancelled as read, never current replacement or a completed empty selection.
    //   These opaque expectations survive CLI restart, not a private source cursor. They confer no effect authority.
    internal static class ReviewContinuation
    {
        internal static string BindingKey(ExecutionBinding binding)
        {
            return ValueDigest.Of(ImmutableArray.Create("review-binding-2", binding.Root.Identity,
                AsciiLower(binding.ExecutionId), binding.ActivationId));
        }
        internal static string PublicationKey(PublicationRef publication)
        {
            return ValueDigest.Of(ImmutableArray.Create("review-publication-2", AsciiLower(publication.ExecutionId),
                publication.NamespaceName, publication.ManifestDigest, publication.FoundationFile.RelativePath,
                Text(publication.FoundationFile.Length), publication.FoundationFile.Sha256, Text(publication.FileCount),
                Text(publication.BundleEncoding)));
        }
        internal static string Encode(ReviewSource source, string filter, ReviewPosition position)
        {
            ExecutionHistoryPin history = source.Final ? null : source.History.Pin;
            InventoryReadPin inventory = source.Final ? null : source.Inventory.Pin;
            return "rr2|" + (source.Final ? "P" : "L") + "|" +
                (source.Final ? PublicationKey(source.Header.Publication) : BindingKey(source.Binding)) + "|" + filter + "|" +
                (history == null ? "-" : Text(history.Revision)) + "|" + (history == null ? "-" : Text(history.CommittedEndOffset)) + "|" +
                (history == null ? "-" : history.TailDigest) + "|" + (inventory == null ? "-" : Text(inventory.Revision)) + "|" +
                (inventory == null ? "-" : Text(inventory.CommittedEndOffset)) + "|" + (inventory == null ? "-" : inventory.TailDigest) + "|" +
                Text(position.List) + "|" + Text(position.Revision) + "|" + Text(position.Kind) + "|" + Text(position.Ordinal);
        }
        internal static ReviewParseResult Parse(string token, ExecutionBinding binding)
        {
            if (string.IsNullOrEmpty(token)) return new ReviewParseResult(true, null);
            string[] fields = Split(token);
            if (fields == null || fields[0] != "rr2" || fields[1] != "P" && fields[1] != "L" ||
                !Digest(fields[2]) || !Digest(fields[3])) return new ReviewParseResult(false, null);
            long? list = Number(fields[10]), revision = Number(fields[11]), kind = Number(fields[12]), ordinal = Number(fields[13]);
            if (!list.HasValue || list < 0 || list > 4 || !revision.HasValue ||
                !kind.HasValue || kind < 0 || kind > 1 || !ordinal.HasValue || ordinal < 0 ||
                list != 0 && (revision != 0 || kind != 0)) return new ReviewParseResult(false, null);
            bool final = fields[1] == "P";
            ExecutionHistoryPin history = null;
            InventoryReadPin inventory = null;
            if (final)
            {
                for (int at = 4; at < 10; at++) if (fields[at] != "-") return new ReviewParseResult(false, null);
                if (revision != 0 || kind != 0) return new ReviewParseResult(false, null);
            }
            else
            {
                long? hr = Number(fields[4]), he = Number(fields[5]), ir = Number(fields[7]), ie = Number(fields[8]);
                if (!hr.HasValue || hr < 0 || !he.HasValue || he < 0 || !Digest(fields[6]) ||
                    !ir.HasValue || ir < 0 || !ie.HasValue || ie < 0 || !Digest(fields[9]) ||
                    !ReviewBindings.Text(fields[2], BindingKey(binding))) return new ReviewParseResult(false, null);
                history = new ExecutionHistoryPin(binding, hr.Value, he.Value, fields[6]);
                inventory = new InventoryReadPin(binding, ir.Value, ie.Value, fields[9]);
            }
            return new ReviewParseResult(true, new ReviewResume(final, fields[2], fields[3], history, inventory,
                new ReviewPosition((int)list.Value, revision.Value, (int)kind.Value, ordinal.Value)));
        }
        private static string AsciiLower(string value)
        {
            var chars = new char[value.Length];
            for (int at = 0; at < chars.Length; at++)
                chars[at] = value[at] >= 'A' && value[at] <= 'Z' ? (char)(value[at] + ('a' - 'A')) : value[at];
            return new string(chars);
        }
        private static bool Digest(string value)
        {
            if (value == null || value.Length != 64) return false;
            for (int at = 0; at < value.Length; at++)
                if (!(value[at] >= '0' && value[at] <= '9' || value[at] >= 'a' && value[at] <= 'f')) return false;
            return true;
        }
        private static long? Number(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 20) return null;
            bool negative = value[0] == '-';
            int start = negative ? 1 : 0;
            if (start == value.Length) return null;
            long limit = negative ? long.MinValue : -long.MaxValue;
            long number = 0;
            for (int at = start; at < value.Length; at++)
            {
                int digit = value[at] - '0';
                if (digit < 0 || digit > 9 || number < limit / 10) return null;
                number *= 10;
                if (number < limit + digit) return null;
                number -= digit;
            }
            number = negative ? number : -number;
            return Text(number) == value ? number : (long?)null;
        }
        private static string[] Split(string value)
        {
            int count = 1;
            for (int at = 0; at < value.Length; at++) if (value[at] == '|') count++;
            if (count != 14) return null;
            var fields = new string[14];
            int start = 0, field = 0;
            for (int at = 0; at <= value.Length; at++)
            {
                if (at != value.Length && value[at] != '|') continue;
                var chars = new char[at - start];
                for (int c = 0; c < chars.Length; c++) chars[c] = value[start + c];
                fields[field++] = new string(chars); start = at + 1;
            }
            return fields;
        }
        private static string Text(long value) { return value.ToString(CultureInfo.InvariantCulture); }
    }
}
