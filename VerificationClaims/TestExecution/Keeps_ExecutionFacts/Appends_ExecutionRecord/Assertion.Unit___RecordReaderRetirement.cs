//◆ Scope: Prove serialized native reader close releases its file in both share modes.
using System.IO;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    public sealed class RecordReaderRetirementTest
    {
        //◆ Scope:
        //◆   Covers:     Real read bytes, Retired and exclusive reopen after serialized close in both share modes.
        //◆   Excludes:   Overlapping bare-file operations outside its caller duty, and a failed native close.
        [Fact]
        public void ReaderClose_AfterASerializedRead_ReleasesItsNativeHandleInBothShareModes()
        {
            foreach (bool excludeWriters in new[] { true, false })
            {
                var arrangement = new RecordCourseArrangement("native-reader-close");
                arrangement.Run(() =>
                {
                    var expected = new byte[] { 0, 1, 42, 127, 128, 254, 255, 0, 27 };
                    string path = arrangement.CommandsPath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, expected);
                    var files = new RecordFiles(arrangement.Clock);
                    FileOpenAnswer opened = files.OpenRead(arrangement.Root, arrangement.Binding,
                        RecordStream.Commands, excludeWriters, arrangement.Cut(), CancellationToken.None,
                        out IRecordFile file);
                    arrangement.Retain(file);
                    Assert.Equal(FileIoStanding.Completed, opened.Standing);
                    Assert.NotNull(file);
                    FileReadAnswer read = file.ReadAt(0, expected.Length, arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(FileIoStanding.Completed, read.Standing);
                    Assert.Equal(RecordFault.None, read.Fault);
                    Assert.Equal((long)expected.Length, read.ObservedLength);
                    Assert.Equal<byte>(expected, read.Bytes);
                    ReaderCloseAnswer closed = file.Close(arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(ReaderCloseStatus.Retired, closed.Status);
                    Assert.Equal(RecordFault.None, closed.Fault);
                    using (var reopened = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        Assert.Equal((long)expected.Length, reopened.Length);
                });
            }
        }
    }
}
