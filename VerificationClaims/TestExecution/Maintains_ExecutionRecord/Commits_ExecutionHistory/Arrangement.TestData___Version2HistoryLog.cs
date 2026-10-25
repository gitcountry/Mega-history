// ◆ Real Version 2 bytes: a seven-revision history log and its head, written by the history codec before
//   CommandFact.Observations existed.
using System;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] produced by base 02b83b2 (format Version 2) with HistoryFormat.EncodeRevision over
    //   HistorySpecimen.FullDeltas(Binding("C:\history-root", "exec-v2")) as that base defined it (no fact
    //   Observations; HistorySpecimen.Version2Deltas now), chained from the genesis digest, then
    //   HistoryFormat.EncodeHead of the head they end at. Never re-made by a newer writer: it is the old bytes a
    //   newer reader must keep reading.
    internal static class Version2HistoryLog
    {
        internal const string TailDigest = "7274d8e9f1c65043bdf20b5bfe1b81babe0b22b3d7460e1030df868ad6312d2a";
        internal const long Length = 4763;

        // [Constraint] the chain digest each revision ends at, revision 1 first.
        internal static string Digest(int revision)
        {
            switch (revision)
            {
                case 1: return "2fe8982dbbb934282997ac6eaebc9d6348e7cdcce919f1c01c49c05a660bef47";
                case 2: return "b0ca74edbd689304ce9983dd03fdae8a0bc6367980d140b33c3a1c1fd23c683e";
                case 3: return "54e6d05ffaf2265bebfaf1713b1853419aecc021dcd2a9002a14f874564fd252";
                case 4: return "7004f64df228df2ba71e424004688dc0d315e13528b78c00315743f4016b5094";
                case 5: return "6b44b086f26959bdc2abec6944fb84cc4e130063cb639b11f67ae5d347af1fd8";
                case 6: return "ee444b9b3220b7c6f98b4a859b34fa050cd6ba46bd7f239e1d66f3282b24901a";
                case 7: return "7274d8e9f1c65043bdf20b5bfe1b81babe0b22b3d7460e1030df868ad6312d2a";
                default: throw new ArgumentOutOfRangeException(nameof(revision));
            }
        }

        internal static byte[] Revision(int revision)
        {
            switch (revision)
            {
                case 1: return Convert.FromBase64String(R1);
                case 2: return Convert.FromBase64String(R2);
                case 3: return Convert.FromBase64String(R3);
                case 4: return Convert.FromBase64String(R4);
                case 5: return Convert.FromBase64String(R5);
                case 6: return Convert.FromBase64String(R6);
                case 7: return Convert.FromBase64String(R7);
                default: throw new ArgumentOutOfRangeException(nameof(revision));
            }
        }

        internal static byte[] Log()
        {
            var log = new System.IO.MemoryStream();
            for (int revision = 1; revision <= 7; revision++)
            {
                byte[] frames = Revision(revision);
                log.Write(frames, 0, frames.Length);
            }
            return log.ToArray();
        }

        internal static byte[] Head() { return Convert.FromBase64String(HeadBytes); }

        private const string HeadBytes =
            "SElTVEhFQUQCAAAAAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMgABCwAAAGEA" +
            "YwB0AC0AZQB4AGUAYwAtAHYAMgAHAAAAAAAAAJsSAAAAAAAAcnTY6fHGUEO98gtb/huBur4LIrPXRg4QMN+GitYxLSoXKi3sOBwS" +
            "TZzMLRrp94XLcyG6HG2u7mxSGMbJuorKIw==";

        private const string R1 =
            "SElTVENITksCAAAAAQAAAAAAAAAAAAAAAQAAAHkCAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAP4mVN8/DcfpiPwm" +
            "BUq/980oOeJWaVAETrMtj6AnqPUvAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgABAAAAAAAAAAAAAAAAAAAAAQEBAQ8AAABDADoAXABoAGkAcwB0AG8AcgB5AC0A" +
            "cgBvAG8AdAABBwAAAGUAeABlAGMALQB2ADIAAQsAAABhAGMAdAAtAGUAeABlAGMALQB2ADIAAQMAAABhAADYYgABAQAAAAAAAQkA" +
            "AABhAHQAdABlAG0AcAB0AC0AANwBoQ8AAAAAAAABXfD//wEBAAAAAAEKAAAAZABpAGcAZQBzAHQALQBhAADYYgABAQoAAABzAGMA" +
            "aABlAG0AYQAtAHgAAAB5AAEDAAAAAQUAAAABAAAAAQMAAAAAAQMAAAAAAAAAAAHpAwAAAAAAAOoDAADrAwAA7AMAAAAAAADaBwAA" +
            "7gMAAAAAAADvAwAAAAAAAPADAADxAwAA8gMAAAAAAADMDwAAAAAAAKAfAAD1AwAAAAAAAPYDAAAB0QcAANIHAADTBwAA1AcAAAAA" +
            "AABQfQAA1gcAAAAAAADg+gAA2AcAAAG5CwAAugsAAAEBAAAAANxE9P///////wIAAAABAAAAAAAAAIABAAAAAP////////9/AQEG" +
            "AAAAYgBvAG8AdAAtADIAAf3///////9/AgAAAAAAAIACAAAAgrdSamox3wgAPLgZLgAAAHMiKh3gMN8IAIiPzKP///8AAAAA/f//" +
            "///////6////////fwEMAAAAbQBlAGEAbgBpAG4AZwAtAGYAdQBsAGwA/////////38AAAAA";

        private const string R2 =
            "SElTVENITksCAAAAAgAAAAAAAAAAAAAAAQAAAC4FAAAv6Jgtu7k0KCmXrG6uvJ1jSOfNzOkZ8cAcScBaZgvvR5RKHa3C/+KELDpt" +
            "e7Id/cL/dJM/UKwCcdectK0pmGGWAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgACAAAAAAAAAPD///////9/AAEBAQEHAAAAZQB4AGUAYwAtAHYAMgABCwAAAGEA" +
            "ZABtAGkAcwBzAGkAbwBuAC0AMQD4////////fwEBDAAAAGEAdQB0AGgAbwByAGUAZAAtAHgAAAB5AIkTAAAKAAAAAQYAAAB2AGUA" +
            "cgBpAGYAeQAAAQAAAAABCQAAAHMAZQBzAHMAaQBvAG4ALQAxAAEMAAAAaQBuAHAAdQB0AC0AZABpAGcAZQBzAHQAAgAAAAEGAAAA" +
            "cABhAGcAZQAtADEAAQQAAAABBwAAAGYAaQBlAGwAZAAtAGEAAAEAAAAAAQMAAABhAADYYgABBwAAAHIAbwB3AC0AawBlAHkAihMA" +
            "AAAAAAABDgAAAHQAaQBtAGUAbwB1AHQALQBzAG8AdQByAGMAZQABAAAAAQEGAAAAYgBvAG8AdAAtADgAAff///////9/CAAAAAAA" +
            "AIACAAAAiLdSamox3wgAPLgZLgAAAH8iKh3gMN8IAIiPzKP///8AAAAA9//////////2////////fwMAAAABAQkAAABhAHQAdABl" +
            "AG0AcAB0AC0AMQACAAAAAQ0AAABqAHUAcwB0AGkAZgBpAGUAZAAtAHgAAAB5APX///////9/AQMAAAABAAENAAAAcAByAG8AdgBp" +
            "AGQAZQByAC0AYwBvAGQAZQABAwAAAAEBCAAAAGQAZQB0AGEAaQBsAC0AMQAAAQcAAABzAHQAYQBnAGUALQAxAAIAAAABAQYAAABi" +
            "AG8AbwB0AC0AMwAA/P///////38DAAAAAAAAgAAAAACDt1JqajHfCAA8uBkuAAAAdSIqHeAw3wgAiI/Mo////wEAAAD8////////" +
            "/wECAAAAAXEXAAABBgAAAGMAbwBsAHUAbQBuAAEIAAAAZQB4AHAAZQBjAHQAZQBkAAEAAAAAAQcAAABtAGEAdABjAGgAZQByAAEA" +
            "AQEIAAAAZABlAHQAYQBpAGwALQAyAAEIAAAAZABlAHQAYQBpAGwALQAxAAEAAAAAAAAAAAAAAAECAAAAAQEHAAAAYwBvAG4AcwBv" +
            "AGwAZQABCQAAAG0AZQBzAHMAYQBnAGUALQAA3FkbAAABAQYAAABiAG8AbwB0AC0ANAAB+////////38EAAAAAAAAgAEAAACEt1Jq" +
            "ajHfCAA8uBkuAAAAdyIqHeAw3wgAiI/Mo////wAAAAD7/////////wACAAAAAQMAAAABAAAAAAABAQYAAABiAG8AbwB0AC0ANQAA" +
            "+v///////38FAAAAAAAAgAIAAACFt1JqajHfCAA8uBkuAAAAeSIqHeAw3wgAiI/Mo////wEAAAD6/////////wH///9/AQAAAQEJ" +
            "AAAAcwBlAHMAcwBpAG8AbgAtADEAAgAAAAEBBgAAAGIAbwBvAHQALQA2AAH5////////fwYAAAAAAACAAAAAAIa3UmpqMd8IADy4" +
            "GS4AAAB7Iiod4DDfCACIj8yj////AAAAAPn/////////v+D///////8BAQYAAABiAG8AbwB0AC0ANwAA+P///////38HAAAAAAAA" +
            "gAEAAACHt1JqajHfCAA8uBkuAAAAfSIqHeAw3wgAiI/Mo////wEAAAD4/////////wMAAAABAAAAAAAAgPT///////9/AAAA";

        private const string R3 =
            "SElTVENITksCAAAAAwAAAAAAAAAAAAAAAQAAAL0AAACwynTtvWiTBM6Zg90D/a6KC8Y2eYDRQLM8Ohwf0jxoPmJ1RxTJHDKSuWR9" +
            "kAPLONogMWrCTJxe6Vx6nHQ6f+OnAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgADAAAAAAAAAAAAAAAAAAAAAAEBAQABAAAAAAAAAAAAAAAAAAIAAAAA////////" +
            "//8AAAAAAAECAAAAAAEAAQAAAAAAAwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        private const string R4 =
            "SElTVENITksCAAAABAAAAAAAAAAAAAAAAQAAAGYBAABU5tBf+vImW+v68XE7GFNBmuzAIdzSqQAqFPh0Vk/SUktWnoVxqizcYeCf" +
            "K9G41ogbrCs/vPcGiMQD5mpc5StXAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgAEAAAAAAAAAAAAAAAAAAAAAAABAQkAAABmAGEAYwB0AC0AbgBvAG4AZQACAAAA" +
            "BAAAAAUAAAADAAAAAgAAAAEVAAAAcABhAHIAdABpAGMAaQBwAGEAbgB0AC0AZgBhAGMAdAAtAG4AbwBuAGUAAAEBBAAAAGUAeABl" +
            "AGMAAQkAAABmAGEAYwB0AC0AbgBvAG4AZQAoIwAAAAAAAAEBBwAAAGIAbwBvAHQALQAyADEAAOr///////9/FQAAAAAAAIAAAAAA" +
            "lbdSamox3wgAPLgZLgAAAJkiKh3gMN8IAIiPzKP///8BAAAA6v////////8AAAAAAAAAAAEnIwAAAAAAACYjAAAAAAAAKSMAAAAA" +
            "AAAAAA==";

        private const string R5 =
            "SElTVENITksCAAAABQAAAAAAAAAAAAAAAQAAAI0CAABwBPZN8ijfK6ceQkAEaI3A0xXhNSi3jAAxV0P0AWtQlNJCqHmERbe87S7Y" +
            "bvt6Bv+EaveiK31L6GbBkx1yk6NKAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgAFAAAAAAAAAAAAAAAAAAAAAAABAQwAAABmAGEAYwB0AC0AcwBlAHMAcwBpAG8A" +
            "bgACAAAABAAAAAUAAAADAAAAAgAAAAEYAAAAcABhAHIAdABpAGMAaQBwAGEAbgB0AC0AZgBhAGMAdAAtAHMAZQBzAHMAaQBvAG4A" +
            "AdXc//+sI7eWq0neCAD8lAvr////AQ0AAABCAHIAbwB3AHMAZQByAE0AZQBtAGIAZQByAAEBBAAAAGUAeABlAGMAAQwAAABmAGEA" +
            "YwB0AC0AcwBlAHMAcwBpAG8AbgApIwAAAAAAAAEBBwAAAGIAbwBvAHQALQAyADIAAen///////9/FgAAAAAAAIABAAAAlrdSamox" +
            "3wgAPLgZLgAAAJsiKh3gMN8IAIiPzKP///8AAAAA6f////////8BAQcAAABiAG8AbwB0AC0ANAAyAAHV////////fyoAAAAAAACA" +
            "AAAAAKq3UmpqMd8IADy4GS4AAADDIiod4DDfCACIj8yj////AAAAANX/////////AQEGAAAAYgBvAG8AdAAtADkAAPb///////9/" +
            "CQAAAAAAAIAAAAAAibdSamox3wgAPLgZLgAAAIEiKh3gMN8IAIiPzKP///8BAAAA9v////////8BAAAAAQEJAAAAcwBlAHMAcwBp" +
            "AG8AbgAtADEAAwAAAAEBDAAAAHMAZQBzAHMAaQBvAG4ALQAyAHgAAAB5AAQAAAABKCMAAAAAAAAnIwAAAAAAACojAAAAAAAAAAA=";

        private const string R6 =
            "SElTVENITksCAAAABgAAAAAAAAAAAAAAAQAAAN8CAABrRLCG8mlZvcKr7GlE+4TMThMAY8tjmxH2euXTR68f2HH0FoIjglqioi45" +
            "nMfo+OORKAHUgdReDzCOQuGPFvA5AQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgAGAAAAAAAAAAAAAAAAAAAAAAABAQ4AAABmAGEAYwB0AC0AZQB4AGUAYwB1AHQA" +
            "aQBvAG4AAgAAAAQAAAAFAAAAAwAAAAIAAAABGgAAAHAAYQByAHQAaQBjAGkAcABhAG4AdAAtAGYAYQBjAHQALQBlAHgAZQBjAHUA" +
            "dABpAG8AbgAAAQEEAAAAZQB4AGUAYwABDgAAAGYAYQBjAHQALQBlAHgAZQBjAHUAdABpAG8AbgDy////////fwEBCAAAAGIAbwBv" +
            "AHQALQA4ADEANQAA0Pz//////38vAwAAAAAAgAIAAACvulJqajHfCAA8uBkuAAAAzSgqHeAw3wgAiI/Mo////wEAAADQ/P//////" +
            "/wEBCAAAAGIAbwBvAHQALQA4ADMANQAAvPz//////39DAwAAAAAAgAEAAADDulJqajHfCAA8uBkuAAAA9SgqHeAw3wgAiI/Mo///" +
            "/wEAAAC8/P///////wEBBwAAAGIAbwBvAHQALQAxADAAAfX///////9/CgAAAAAAAIABAAAAirdSamox3wgAPLgZLgAAAIMiKh3g" +
            "MN8IAIiPzKP///8AAAAA9f////////8CAAAAAAEBAQAAAADc////fwHx////////f/D///////9/8////////38BAQoAAAB0AGUA" +
            "cgBtAGkAbgBhAGwALQAxAAIAAADy////////f/H///////9/AQEHAAAAYgBvAG8AdAAtADEAMQAA9P///////38LAAAAAAAAgAIA" +
            "AACLt1JqajHfCAA8uBkuAAAAhSIqHeAw3wgAiI/Mo////wEAAAD0/////////wEBAAAAAQwAAABmAGEAYwB0AC0AcwBlAHMAcwBp" +
            "AG8AbgAA";

        private const string R7 =
            "SElTVENITksCAAAABwAAAAAAAAAAAAAAAQAAAMUAAADuREubMiC3xvmLSoWbNPoFDNa6Rr1/I54dZvMoKySQGneVtq7bTzb77zbM" +
            "Tvm68hJapbMy9HgzyStW69wqzx0RAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYA" +
            "MgABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMgAHAAAAAAAAAAAAAAAAAAAAAAAAAAHv////////fwEBBwAAAGIAbwBvAHQALQAx" +
            "ADIAAfP///////9/DAAAAAAAAIAAAAAAjLdSamox3wgAPLgZLgAAAIciKh3gMN8IAIiPzKP///8AAAAA8/////////8=";
    }
}
