// ◆ Bundle scalar domains, immutable missing-array conversion, stable payload paths and bounded-buffer digests.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal static class ReviewBundleFormat
    {
        internal const int Version = PublishedReviewEncoding.PagedBundle;
        internal const string FoundationPath = "foundation";
        internal const string SeriesPath = "series";
        private const string PayloadDirectory = "payloads/";
        // [Constraint] the longest relative path a bundle stages: PayloadPath, "payloads/" and a 64-digit digest.
        internal const int LongestPath = 9 + 64;
        internal const byte FoundationKind = 1;
        internal const byte SeriesKind = 2;
        internal const byte FailureKind = 3;

        internal const int PublicationFailureReasonMembers = 4;
        internal const int ContentKindMembers = 2;
        internal const int CompletenessMembers = 3;
        internal const int TerminalOutcomeMembers = 3;
        internal const int BasisKindMembers = 2;
        internal const int FrozenPolicyKindMembers = 5;
        internal const int InvalidSettingsReasonMembers = 3;
        internal const int EvidenceSourceKindMembers = 6;
        internal const int EvidenceRequirementMembers = 2;
        internal const int TriggerClassMembers = 6;
        internal const int TimelineEntryKindMembers = 2;
        internal const int EffectiveClassificationMembers = 3;
        internal const int CommandStageMembers = 4;
        internal const int EffectReasonMembers = 3;
        internal const int ObjectiveResultKindMembers = 4;
        internal const int UncertaintyKindMembers = 4;
        internal const int ContinuationKindMembers = 2;
        internal const int CommandIntentMembers = 12;
        internal const int WaitIntentMembers = 3;
        internal const int BrowserReadKindMembers = 5;
        internal const int DiagnosticsCollectionMembers = 4;
        internal const int DispositionMembers = 3;
        internal const int LifecycleFactKindMembers = 7;
        internal const int BoundaryKindMembers = 6;
        internal const int BoundaryObservationKindMembers = 9;
        internal const int ObservedEffectMembers = 4;
        internal const int TerminalDeliveryStandingMembers = 3;
        internal const int OwnClosureScopeMembers = 3;
        internal const int ItemRoleMembers = 5;
        internal const int SealedPayloadMembers = 3;
        internal const int JobDispositionMembers = 4;
        internal const int AttemptStateMembers = 5;
        internal const int TriggerSourceKindMembers = 4;
        internal const int GapKindMembers = 8;
        internal const int OwnedScopeKindMembers = 2;
        internal const int TimeShapeMembers = 2;

        // [Constraint] one sealed payload's stable ValueDigest path (item id, invariant revision, generation, sealed
        //   digest); no item id reaches the filesystem as a path. The execution remains the namespace's identity.
        internal static string PayloadPath(EvidenceReference item)
        {
            return PayloadDirectory + ValueDigest.Of(ImmutableArray.Create(item.ItemId, item.InventoryRevision.ToString(CultureInfo.InvariantCulture), item.Generation, item.Sha256));
        }

        internal static string Sha256(byte[] bytes)
        {
            using (var sha = new SHA256Managed())
            {
                return Hex(sha.ComputeHash(bytes));
            }
        }

        private static string Hex(byte[] hash)
        {
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        internal static ImmutableArray<T> Of<T>(T[] values, bool missing)
        {
            return missing ? default(ImmutableArray<T>) : ImmutableArray.Create(values);
        }

        internal static int ObservationMembers(int version)
        {
            return version >= 4 ? BoundaryObservationKindMembers : 6;
        }
    }
}
