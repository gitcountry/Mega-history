//◆ Scope: Checks GIGA locate qualification and readable transcripts when a course fails.
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class GigaLocateResultToolTest
    {
        private const string Located = "{\"answer\":{\"items\":[{\"binding\":{\"executionId\":\"exec\",\"activationId\":\"act\"}}]}}";

        [Fact]
        public void GigaLocate_RejectsFailedProcessDespiteValidOutput()
        {
            string execution, activation;
            Assert.Contains("did not complete normally", GigaWalkingCourse.ReadLocatedExecution(false, 0, Located,
                out execution, out activation));
            Assert.Null(execution);
            Assert.Null(activation);
            Assert.Contains("exit 2", GigaWalkingCourse.ReadLocatedExecution(true, 2, Located,
                out execution, out activation));
        }

        [Fact]
        public void GigaLocate_ExplainsMissingMalformedAndAmbiguousOutput()
        {
            string execution, activation;
            Assert.Contains("no output", GigaWalkingCourse.ReadLocatedExecution(true, 0, "",
                out execution, out activation));
            Assert.Contains("invalid JSON", GigaWalkingCourse.ReadLocatedExecution(true, 0, "{",
                out execution, out activation));
            Assert.Contains("exactly one", GigaWalkingCourse.ReadLocatedExecution(true, 0, "{\"answer\":{\"items\":[]}}",
                out execution, out activation));
            Assert.Contains("exactly one", GigaWalkingCourse.ReadLocatedExecution(true, 0,
                "{\"answer\":{\"items\":[{},{}]}}", out execution, out activation));
            Assert.Contains("invalid execution binding", GigaWalkingCourse.ReadLocatedExecution(true, 0,
                "{\"answer\":{\"items\":[{\"binding\":{\"executionId\":null,\"activationId\":\"act\"}}]}}",
                out execution, out activation));
            Assert.Null(execution);
            Assert.Null(activation);
        }

        [Fact]
        public void GigaLocate_AcceptsOneBindingOnlyAfterSuccessfulCompletion()
        {
            string execution, activation;
            Assert.Null(GigaWalkingCourse.ReadLocatedExecution(true, 0, Located, out execution, out activation));
            Assert.Equal("exec", execution);
            Assert.Equal("act", activation);
        }

        [Fact]
        public void GigaLocateFailure_RoundTripsBeforeAndAfterTheSlimEnvelopeEnds()
        {
            foreach (bool completed in new[] { false, true })
            {
                var subject = new StockRunnerCase();
                string path = subject.NewFile(GigaWalkingCourse.Transcript);
                string execution, activation;
                string reason = GigaWalkingCourse.ReadLocatedExecution(false, 0, Located,
                    out execution, out activation);
                using (var record = new GigaWalkingCourse.CourseRecord(path))
                {
                    if (completed) record.Add("end complete");
                    record.RecordFailure(new InvalidDataException(reason));
                }
                CourseTranscript transcript = CourseTranscript.Read(Path.GetDirectoryName(path));
                if (completed)
                {
                    Assert.Equal("complete", transcript.End);
                    Assert.Contains(reason, transcript.Text("review-fault"));
                }
                else Assert.Contains(reason, transcript.End);
            }
        }

        [Fact]
        public void GigaCourseRecord_RejectsASecondEndWithoutDamagingTheFirst()
        {
            var subject = new StockRunnerCase();
            string path = subject.NewFile(GigaWalkingCourse.Transcript);
            using (var record = new GigaWalkingCourse.CourseRecord(path))
            {
                record.Add("end complete");
                Assert.Throws<InvalidDataException>(() => record.Add("end faulted duplicate"));
            }
            Assert.Equal("complete", CourseTranscript.Read(Path.GetDirectoryName(path)).End);
        }
    }
}
