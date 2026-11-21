//◆ Scope: Tests canonical value digests, their promised distinctions and lowercase hexadecimal SHA-256 vectors.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Xunit;

namespace Mega.Tests.SharedPrimitives.Computes_ValueDigests
{
    public sealed class IntegrityUnitTest
    {
        private static string Of(params string[] values) { return ValueDigest.Of(ImmutableArray.Create(values)); }

        [Fact]
        public void HexText_UsesLowercaseNibblesAndTheKnownEmptyAndAbcSha256Vectors()
        {
            Assert.Equal("000fa0ff", HexText.Of(new byte[] { 0x00, 0x0f, 0xa0, 0xff }));
            Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                HexText.Sha256Of(new byte[0]));
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
                HexText.Sha256Of(new byte[] { 0x61, 0x62, 0x63 }));
        }

        [Fact]
        public void Of_ReturnsTheDigestOfTheCanonicalBytes_ForEachShape()
        {
            Assert.Equal("df3f619804a92fdb4057192dc43dd748ea778adc52bc498ce80524c014b81119",
                ValueDigest.Of(ImmutableArray<string>.Empty));
            Assert.Equal("957b88b12730e646e0f33d3618b77dfa579e8231e3c59c7104be7165611c8027", Of((string)null));
            Assert.Equal("c1a55026080627649a9e5f2226e3ce91f2c1b7959d429a312a0c96339108b6c9", Of(""));
            Assert.Equal("66b1629f5b747f4e6584d8e8cd01e8834e76103d2c12cf74c2af6200cae79cba", Of("a"));
            Assert.Equal("0eaf8b22f27b0a30941a3479f59fe81bf9fc863ed253ff0d9ac75a0295720644", Of("ab", "c"));
            Assert.Equal("9b2e669aa23d970ac8fc7b4b5fd7249cbe4f67eb59c4484cfe1bbe0cf8869831",
                Of("id", "trigger", "Command", "adm-1"));
            Assert.Equal("c3468abe16a9671a50eaa2f49748421cb99e00438a17d2a73467ac8a880e5f1c", Of("\u0000"));
            Assert.Equal("146bc6323d5414537affb1290db59609c16acab94e7d09c3bd36a773c2e12ebf", Of(null, null, null));
        }

        [Fact]
        public void Of_ReadsCountAndLengthAsFourByteLittleEndianIntegers_WhenTheyExceedOneOrTwoBytes()
        {
            var manyEmpty = new string[300];
            for (int i = 0; i < manyEmpty.Length; i++) manyEmpty[i] = "";
            Assert.Equal("c7976e1baf202fc8689b23d738483d7ad828c4eb0511bdac1efdfcf283d4a301", Of(manyEmpty));
            var manyMore = new string[65536];
            for (int i = 0; i < manyMore.Length; i++) manyMore[i] = "";
            Assert.Equal("41958f186148c4bdbf131a40b1d81939cff3620c1d735e970428e1d2115b509e", Of(manyMore));
            Assert.Equal("b6dd07c76df8edc48894b3f1e49c64b0221c884c184a21178f3f84c67890f84d", Of(new string[65537]));
            Assert.Equal("f411ff26727e5a5254372ced4d40c1ce8e1955cbc11c020ea40f44a04dda5c06",
                Of(new string((char)120, 70000)));
        }

        [Fact]
        public void Of_KeepsNullEmptyOrderAndBoundariesDistinct()
        {
            var expected = new Dictionary<string, string>
            {
                { "null,empty", "0f4353f8ac2a2cd19c6bfa9d9522718a770aac1679a9b124a093a1f3ebc90620" },
                { "empty,null", "3feb4781dd4f3e8fb92ef23f8cda3a0248d3a352a514c8c5b583d239dccd976b" },
                { "empty,empty", "2b520eb01efbe2d2f903ca13f191b4e6b62620ec76f58c2fb2aa483b7f91cd19" },
                { "ab,c", "0eaf8b22f27b0a30941a3479f59fe81bf9fc863ed253ff0d9ac75a0295720644" },
                { "a,bc", "fab1e0c2751832bbf93f130ee8d638513e09fc47f83bd6c7bee61c7e34154a88" },
                { "c,ab", "0646619824083c28e82e53526ec00cf2a2ebc5e7bf71eced48dc1d86ca9640c0" },
                { "empty,a", "a2c28de5e8da42b95adc48cd90c58eeadfee4938d3a0e387b502bcdcaba1b83e" },
                { "a,empty", "a6239aba85d0eeaec29c0e48f338ea37b5af21c71ae808db66adae80bc0d19f1" },
                { "length-bytes-as-text,empty", "7f3af1cc1587a38089afd0d17ad70fac7db9a32fe2d8c45f54a5f912d36935da" },
                { "empty,length-bytes-as-text", "559dfc95a78376c6bb1bf9c916a70e4c7ea5185848252108800bf22b6c2b74e7" },
            };
            var actual = new Dictionary<string, string>
            {
                { "null,empty", Of(null, "") },
                { "empty,null", Of("", null) },
                { "empty,empty", Of("", "") },
                { "ab,c", Of("ab", "c") },
                { "a,bc", Of("a", "bc") },
                { "c,ab", Of("c", "ab") },
                { "empty,a", Of("", "a") },
                { "a,empty", Of("a", "") },
                { "length-bytes-as-text,empty", Of("\u0001\u0000", "") },
                { "empty,length-bytes-as-text", Of("", "\u0001\u0000") },
            };
            foreach (var pair in expected) Assert.Equal(pair.Value, actual[pair.Key]);
            Assert.Equal(expected.Count, new HashSet<string>(actual.Values).Count);
        }

        [Fact]
        public void Of_HashesRawCodeUnits_ForUnpairedSurrogatesWithoutReplacement()
        {
            Assert.Equal("8ebe2da078f997befb648d4714b96e360e71f02274bc1b58996e462d8b1bebd8", Of("\uD800"));
            Assert.Equal("3d18c4f923c15a672413c65196553bcd5a3892eed25bf9b576d51dd8d4f1f0ae", Of("\uDC00"));
            Assert.Equal("b0ec05f5c2b470c6960a03d649355aa9d2ef6305bee2290440ba85ab3a12d716", Of("\uFFFD"));
            Assert.Equal("0790c128dde4c6684ae55a4e6fe8da3f3dbc7e5865ec0e1fbd3224e2aef8e63f", Of("\uD83D\uDE00"));
            Assert.Equal("83965165daa0470e10b4438f9430f15d502a60b27acc746ab2c0c0cd9a465f55", Of("\uDE00\uD83D"));
            Assert.Equal("c88fa8f66871ce7b5b36e0ad59a16082d3593fb77c7bfb9e87b96755f36b86c3", Of("caf\u00e9"));
            Assert.Equal("42ff991b013da18544706239fcfac70536c9171147b0097b113396c837ce7fc2", Of("cafe\u0301"));
        }

        [Fact]
        public void Of_ReturnsSixtyFourLowercaseHexCharacters()
        {
            foreach (string digest in new[] { Of(), Of("a"), Of(null, "b"), Of(new string('z', 1000)) })
            {
                Assert.Equal(64, digest.Length);
                foreach (char c in digest) Assert.True((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'), digest);
            }
        }

        [Fact]
        public void Of_Throws_WhenTheArrayIsMissing()
        {
            Assert.Throws<ArgumentException>(() => ValueDigest.Of(default(ImmutableArray<string>)));
        }
    }
}
