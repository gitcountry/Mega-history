//◆ Scope: Own fresh catalogue input files and their bounded native cleanup.
using System;
using System.IO;
using System.Text;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed class CatalogueInputFiles : IDisposable
    {
        private readonly string parent;
        internal CatalogueInputFiles()
        {
            this.parent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "mega-catalogue-" + Guid.NewGuid().ToString("N")));
            Root = Path.Combine(this.parent, "home");
            Directory.CreateDirectory(Root);
        }
        internal string Root { get; }
        internal string Text(string name, string text)
        {
            string file = Path.Combine(Root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text, new UTF8Encoding(false));
            return file;
        }
        internal string Bytes(string name, byte[] bytes)
        {
            string file = Path.Combine(Root, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }
        internal string Outside()
        {
            string file = Path.Combine(this.parent, "outside.txt");
            File.WriteAllText(file, "not a source of this home", new UTF8Encoding(false));
            return file;
        }
        internal bool ExclusiveOpen(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                return file.CanRead;
        }
        internal long Lengths(params string[] names)
        {
            long total = 0;
            foreach (string name in names) total += new FileInfo(Path.Combine(Root, name)).Length;
            return total;
        }
        public void Dispose()
        {
            string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!this.parent.StartsWith(temp + "mega-catalogue-", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("cleanup is outside this arrangement's temporary root");
            Directory.Delete(this.parent, true);
        }
    }
}
