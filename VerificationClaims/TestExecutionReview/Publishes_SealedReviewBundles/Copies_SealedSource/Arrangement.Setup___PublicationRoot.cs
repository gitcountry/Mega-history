// ◆ One case's own publication root: a fresh directory under the run's temporary path, removed when the case ends.
using System;
using System.IO;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class PublicationRoot : IDisposable
    {
        private bool _preserved;
        internal PublicationRoot(int? exactLength = null)
        {
            string parent = System.IO.Path.GetTempPath();
            string name = "ssc-" + Guid.NewGuid().ToString("N");
            if (exactLength.HasValue)
            {
                int count = exactLength.Value - parent.Length;
                if (count < 16 || count > name.Length) throw new ArgumentException("The isolated path length cannot be arranged.");
                name = name.Substring(0, count);
            }
            Path = System.IO.Path.Combine(parent, name);
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        // [Constraint] A failed new case retains its complete owned root for the run's evidence binding.
        internal void Preserve()
        {
            _preserved = true;
        }

        internal string Namespace(string key)
        {
            return System.IO.Path.Combine(Path, key);
        }

        // [Constraint] every entry beneath the root, as root-relative paths with '/' separators, sorted ordinally.
        internal string[] Entries()
        {
            string[] all = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories);
            var relative = new string[all.Length];
            for (int i = 0; i < all.Length; i++) relative[i] = all[i].Substring(Path.Length + 1).Replace(System.IO.Path.DirectorySeparatorChar, '/');
            Array.Sort(relative, StringComparer.Ordinal);
            return relative;
        }

        public void Dispose()
        {
            if (!_preserved && Directory.Exists(Path)) Directory.Delete(Path, true);
        }
    }
}
