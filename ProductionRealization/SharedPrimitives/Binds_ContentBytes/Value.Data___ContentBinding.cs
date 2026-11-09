//◆ Scope:        The exact length and SHA-256 digest of immutable content bytes.
namespace Mega.SharedPrimitives.Binds_ContentBytes
{
    public sealed class ContentBinding
    {
        public ContentBinding(long length, string sha256) { Length = length; Sha256 = sha256; }
        public long Length { get; }
        public string Sha256 { get; }
    }
}
