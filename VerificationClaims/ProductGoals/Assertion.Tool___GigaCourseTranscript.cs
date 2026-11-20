//◆ Scope: Checks readable GIGA course failures and one completion through the actual transcript writer and reader.
using System;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class GigaCourseTranscriptToolTest
    {
        [Fact]
        public void GigaCourseFailure_RoundTripsBeforeAndAfterTheSlimEnvelopeEnds()
        {
            foreach (bool completed in new[] { false, true })
                CheckTranscript((root, path) =>
                {
                    const string reason = "GIGA locate did not complete normally";
                    using (var record = new GigaWalkingCourse.CourseRecord(path))
                    {
                        if (completed) record.Add("end complete");
                        record.RecordFailure(new InvalidDataException(reason));
                    }
                    CourseTranscript transcript = CourseTranscript.Read(root);
                    Assert.Contains(reason, transcript.Failure);
                    if (completed)
                    {
                        Assert.Equal("complete", transcript.End);
                        Assert.Contains(reason, transcript.Text("review-fault"));
                    }
                    else Assert.Contains(reason, transcript.End);
                });
        }

        [Fact]
        public void GigaCourseRecord_RejectsASecondEndWithoutDamagingTheFirst()
        {
            CheckTranscript((root, path) =>
            {
                using (var record = new GigaWalkingCourse.CourseRecord(path))
                {
                    record.Add("end complete");
                    Assert.Throws<InvalidDataException>(() => record.Add("end faulted duplicate"));
                }
                CourseTranscript transcript = CourseTranscript.Read(root);
                Assert.Equal("complete", transcript.End);
                Assert.Null(transcript.Failure);
            });
        }

        private static void CheckTranscript(Action<string, string> check)
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-transcript-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(root, GigaWalkingCourse.Transcript);
            Directory.CreateDirectory(root);
            try { check(root, path); }
            finally
            {
                File.Delete(path);
                Directory.Delete(root);
            }
        }
    }
}
