// ◆ Real bytes of a one-frame MP4 written by the installed Media Foundation H.264 MPEG-4 sink writer with the
//   video profile (960x600, 4 fps, 700000 bit/s, default moov after mdat), from synthetic gradient frames.
using System;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class MediaFoundationMp4
    {
        // [Constraint] the writer's observed boxes: ftyp (mp42; mp41, isom), a 39-byte uuid with the writer's
        //   version text, mdat, then moov holding mvhd, one trak (tkhd 960x600, mdia with hdlr vide, minf with vmhd,
        //   dinf and stbl: stsd with one avc1/avcC entry, stts, stsc, stsz, stco) and udta. A fresh copy per call.
        internal static byte[] OneFrame() { return Convert.FromBase64String(OneFrameBase64); }

        // [Constraint] the offset of the first occurrence of a four-character box type, so a case can change one
        //   field of the real bytes without naming the writer's exact offsets.
        internal static int TypeAt(byte[] bytes, string type)
        {
            for (int i = 0; i + 4 <= bytes.Length; i++)
            {
                if (bytes[i] == type[0] && bytes[i + 1] == type[1] && bytes[i + 2] == type[2] && bytes[i + 3] == type[3]) return i;
            }
            throw new InvalidOperationException("box type " + type + " is not in the corpus");
        }

        private const string OneFrameBase64 =
            "AAAAGGZ0eXBtcDQyAAAAAG1wNDFpc29tAAAAJ3V1aWRcpwj7Mo5CBahhZQ7KCpWWAAAACzYuMi4wOTIwMC4wAAAXOW1kYXQAAAAA" +
            "AAAAEAAAAAIJEAAAADMGBS8C+GFQ/HBBcrcySPOnKj00TWljcm9zb2Z0IEguMjY0IEVuY29kZXIgVjEuNS4zAIAAAADrBgXny7IT" +
            "kphzQ9qopsdCmDVs9XNyYzozIGg6NjAwIHc6OTYwIGZwczo0LjAwMCBwZjo2NiBsdmw6OSBiOjAgYnFwOjMgZ29wOjQgaWRyOjQg" +
            "c2xjOjEgY21wOjAgcmM6MSBxcDoyNiByYXRlOjcwMDAwMCBwZWFrOjAgYnVmZjoyNjI1MDAgcmVmOjIgc3JjaDozMiBhc3JjaDox" +
            "IHN1YnA6MSBwYXI6NiAzIDMgcm5kOjAgY2FiYWM6MCBscDoyIGN0bnQ6MCBhdWQ6MSBsYXQ6MCB3cms6MTYgdnVpOjEgbHlyOjEg" +
            "PDwAgAAAFflliIBL/H/+F4oAAgB73vBYABuNAAEAVH1Gnz6jTT6jTT6jT59Rpp9Rpp9Rp8+o00+o00+o0+fUaafUaafUafPqNNPq" +
            "NN4Lx4B4XigO/eNAAEGOOBn400+o00+o00+o0+fUaafUaafUaHz6jTT6jTT6jT59Rpp9Rpp9Rp8+o00+o03gHwr8LxQd73jQABBj" +
            "jgZ9Rpp9Rpp9Rpp9Rp8+o00+o00+o0Pn1Gmn1Gmn1Gnz6jTT6jTT6jT59Rpp9RpvBePAPC8UB37xoAAgxxwM/Gmn1Gmn1Gmn1Gnz" +
            "6jTT6jTT6jQ+fUaafUaafUafPqNN///C/e942htCSdpSZSZSZSZSVKTEkrUpMpKlJlJUpMpKlJ4Q+FfYXve942hpQknUSTqUmUmU" +
            "mUmUmUmUmUmUmUmUmUmUn4YBCHsL973jaGlCSdRJOpSZSZSZSVKTKSpSZSVKTKSpSZSVKTwh8K+wve97xtDShJOoknUpMpMpMpMp" +
            "MpMpMpMpP//8L3v3jaGlFJLhSVKTKSpSZSZSVKTZMpNkyk2TKTZPwwCEPYX73vG0NKEk6lJlJUpMpMpMpMpMpMpMpMpMpMpMpPCv" +
            "8MAYXvfvG0NKEkvUpMpMpMpMpMpMpMpMpMpMpMpMpMpPwwCEPYX73vG0NKEk6lJlJUpMpMpMpMpMpMpMpP//8L3vfjaG0JJepSZS" +
            "ZSZSZSZSbJVkqyVKS5SXKTKS5SeFf4YAwve/eNobQknVkxJPrJlJsmUmyZSbJlJsmUmyZSeEPh+wve9+NobRyTUqyVEkv0pNkyku" +
            "UmUlykykuUmUlykykyk8K/wwBhe9+8bQ2hJOrJiSfWTKTZMpNkyk2TKT///C973vG0NKKTKTZMpNkykykykykykykqUlSkxJKtKT" +
            "wh9f2F73vxpQ0o5KTRJPpSbJlJnJvKTZMpNkyk2TKTKTEk34QAOEPYXve940oaUJJdokn0pJsKTKTEk3lJlJlJlJlJlJsmUlTk34" +
            "Q+v7C97340oaUclJokn0pNkykzk3lJsmUmyZSf//4XvxQABA88QAAQEgAdCAACA0AA6OpCCNNOqjT51UaadVGmnVRp86qNNOqjTT" +
            "qo0+dVGmnVRoadVGmnVRp86qNNOqjTTqo0/hAAwh8gbveKA+GABCgXEAAJDIGgKyFQFZCoCshUB8gkATIkATIkATJ4AmTqzGmVHV" +
            "Rpp1Fxp86xoadRcaadY006i40+dY006i4006qNPnVRpp1UaadVGnzqo006qNN1/AAgGQN34oD4YAEKBcQAAkMgaArIVAfIVAVkKg" +
            "PkEgCZEgCZEgCZPAEydUDGhlR1UaHzqo006qNNOqjT51UaadVGmnUXGnzrGmnUXGhp1jTTqLjT51jTTqLjTTrGn8IAGEA8gbveKD" +
            "vDAAIBQNiAAEhkDQFZCoCsg4CvKgKyCQBMiQBMiQBMngCZOsb86qNDTqo006qNPnVRpp1UaadVGnzqo006qNNOqjT51Uab//+F73" +
            "veNKG0JJ1KTEk6lJlJiSbSkykykykykykykykyk8IAHCHsN3ve8yBX9/Ek6iScUSTqUlSkykqUmUlSkykykykykykxJOuEADhD2G" +
            "73veZCz9/Ek6iSfSkykykqUmUlSkykykykykykykyk8IfX9he978yBWclKpSYkm8pMpKlJlJlJlJlJlJ///he/e8bQ0opMpMSTaU" +
            "mJJ9KTKTKTKTKTEk3lJlJlJlJ6/wgAbC9+942htCSbSkqUmUlSkykqUmUlSkykqUmUlSkykqUnr/CABsL373jaGlFJlJUpMSSvWT" +
            "KSpSZSZSZSZSVKTKSpSZSVwgAcIewve97xpQ2hJNpSVZKnJVpSVKTKSpSZSZSZSf//4XvfvG0NKOSlUpNkxJP9kykzk3lJsmUmyZ" +
            "SbJlJsnhD+GAML3v3jaGlFJLhSZSZSZSYkm8pMpMpMpMpMpMpMpMpPCH8MAYXvfvG0NopJcKTKTKTKTKSoknVkykykqUmUmUmUmU" +
            "nr/CABsL373jaGlFJlJUpMpKlJnJvKTKTKTKTKT///C973vG0NopMpMpMpMpMpMpMSTaUmUlSkxJNpSZSZSeEPhX2F73veNKGlFJ" +
            "lJVkqUmclXlJlJlJlJlJlJlJlJUpNk8IfCvsL3ve8aUNKKTEkr6yVKTOStSkykyk2SpSYkm8pMpKlJlJ4V/hgDC97942hpTJSKTK" +
            "TKTEk3lJlJsmUmyZSf//4X73vG0NKKTKSrJlJslSkqyZSbJlJsmUmyYkm9k/DAIQ9hfve8bQ2ikykqUlRJPpSYkm0pMpMpMpMpMp" +
            "MpMSTayfhgEIewv3veNoaUJJ9KSpSVEk7ykykqcm8pKslTkq9kqyVKTKTKTwh8K+wve97xtDaKTKSrJUpMpMSTaUmUmUmJJ1KT//" +
            "/C97940oaUUlIST6yZSVKTKTZMpNkyk2TKS4km8pNk8K/wwBhe9+8bQ0opMpMpNkxJOpSbJlJsmUmyZSZydSkzk34V/hgDC97942" +
            "htFJiSdSk2TKTKTZMSTaUmUmJJtKTKTKTKT8MAhD2F+97xpQ0opKslWSpSVZMpKlJlJlJlJlJ///he978bQ2ikuUmyZSZSZSXZMS" +
            "TayZSXZMpNkykzk24Q+v7C97342hpTJSKTKTKTKSpSbJlJnJvKTZMpNkyk2Twh9f2F73vxtDSmSkUmUmUmUlSk2TKTKTKTKTKTKT" +
            "Ekq8pPD+EADYXv3vG0NKKS5SZSZSZSZSZSZSYkm8pMpP//8L3ve8bQ0opMSTayYkm9kyk2TKTOTeUmyYkm9kyk2TwgAcIewve97x" +
            "tDaKTKSrJVkqclalJslSkqyYklWsmUlWTKSrJ4QAOEPYXve942hpRSYklaslWSrJUpNkqyVOSr2SrJVkqyVKSpSeEPr+wve9+Nob" +
            "TJSKTKTKTZMpMpNkykzk2lJ///he/e8bQ0opMpLiSbxJN5SZSbJlJlJlJlJlJlJlJiSbdf4QANhe/e8aUNKKTKTKSpSZSVKTKTKT" +
            "KTKTKTKTKTEk+lJ6/wgAbC9+940obRSZSZSVKTKSpSYkn0pKlJlJUpMpKlJlJiSbcIAHCHsL3ve8bQ0opMpKlJUpNkykqUmyZSVZ" +
            "MpP//8L3vfjaG0yTUKS7JlJnJ2lJnJtKTZMpNkyk2TKTZPCH1/YXve/G0NKKS5SZSZSZSZyfSkyk2TKTZMSTeyZSbJ4Q+v7C9734" +
            "2hpRSXKTKTKTKTOT6UmUmyZSbJlJsmUmyev8IAGwvfveNoaUUmUlSk2TKSpSZSbJlJsmUn//+F73veNKGlFJlJlJiSbRJPpSbJiS" +
            "bykykykqUmyZSVKTwgAcK+wve97xtDaKTKSpSZSZSZSYklalJlJlJlJlJiSbRJOpSeEADhX2F73veNoaUUmUlSkykykykxJK1KTK" +
            "TKTKTKTKTEk6lJ4V/hgDC97940obTJSKTKTZMpMpNkykyk2TKT///C/e942hpRSYklenJvKTZKlJsmUlWTKTKTKTZMpNk/DAIQ9h" +
            "fve8bQ0opMpKlJlJUpNkqUmUmUmUmUmUmUmUmUn4YBCHsL973jaG0UmUlSkykqUmyVKTKTKTKTKTKTKTKTKTwh8K+wve97xtDSik" +
            "ykqUmUmUmUmUmyVKTZKiSff//wve/eNobRSUikzk6iSVaUmUmyZSbJlJsmUmUmUmyeFf4YAwve/eNoaUUmUmUmUmUmcnUpMpMpMp" +
            "MpMpMpMSTeUnhX+GAML3v3jaGlFJlJlJlJlJnJ1KTKTKTKTKTKTKTKTKT8MAhD2F+97xtDSikqyVKTKTKSpSbJlJUpNkyk///wve" +
            "9+NoaUUlyk2TKTKTKTZMpLsmUmyZSbJlJdk8IfD9he978aUNpkmoyVKS5SbJlJlJslSkykuUmUlykxJPokm3CHw/YXve/GlDSmSa" +
            "jJUpLlJsmUmUmyVKTKS5SZSXKTKTEk+4V/hgDC97942htFJcpMpMpMpNkykyk2TKTKT///C973vG0NKKTEk6smUmyYkm9kyk2TKT" +
            "ZMpNkyk2TwgAcIewve97xtDShJLtKTKSbCkykxJPokm8pMpMpMSTeUmyZSVZPCABwh7C973vG0NopLlJlJNhSZSYkn0pMpMpMpMp" +
            "MpNkykqyeEPr+wve9+NoaUclJpSZSbJlJlJiSVeUmyZSVEkrf//+F78UAAQPPEAAEBIAHQgAAgNAAFR1IQRpp1UaadVGnzqo006q" +
            "NNOqjT51UaadVGmnVRp86qNDTqo006qNPnVRpp1UaadVGm6/gAQDIG78UB8MACFA2IAASGQNAVkKgKyFQHyFQFZBIAmRIAmRIAmT" +
            "wBMnVAwTlR1UaGnVRp86qNNOqjTTqo006qNPnUXGmnWNNOouNPnWNNOouNNOsafOouNNOsabr+AAABkDd+KDvDAAhQNiAAEhkDQH" +
            "yFQHyFQHyFQHyCQBMiQBMiQBMngCZOsaHzqo0NOqjT51UaadVGmnVRpp1UafOqjTTqo006qND51UaadVGmnVRp86qNNOqjTcIAGE" +
            "PkDd7xQHwwACAUD4gABQRA0B8g4D+OA/lQHyCQBMiQBMiQBMngCZFqzGh9hf4tVGmsL+LUXGmsL+dY0PnUXGmnWNNOouNNFrGn7C" +
            "/OouNNOqjTTqo0///+F73veNKGlCSdSkxJOpSZSZSZSZSZSZSZSZSZSZSZSeEADhD2F73veZGQknUSTqUmJJ1KSpSZSVKTKTKTKT" +
            "KTKTKTEk64Q+v7Dd735kZXv85KQ+lJiSdSkxJKvKTKTKTKTKTKTKTKTKTKTwgAcIewve97wVgrEk6lJiSd5SVKTKSokm8pKlJlJl" +
            "J///he/e8bQ2ikykykykxJPpSZSZSZSYkm0pMpMpMpMSTfr/CABsL373jaGlCSdSkqUmUlWTKSpSZSZSZSZSVKTKSpSYkle4QAOE" +
            "PYXve942hpQkmPpSVZKslSkqUmUlSkykykykykykykyk9f4QANhe/e8bQ2hJMfpSVKTEkq0pMpKlJlJUpMpKlJ///he9+8bQ0o5K" +
            "VSk2TEk+smUmcm0pNkyk2TKTZMSTeyeEP4YAwve/eNKGlFJLhSZSYkn0ST6JJV4kn1kykykqUmUmUmUmUnr/CABsL373jShpQkmS" +
            "lJUpMSSvSk2TKTKTKTKTKTKTKTKTKTwh/DAGF737xtDShJJcqUmJJ9KTKTEk3lJlJlJlJlJ///he973jaGlFJlJlJlJlJlJlJiSb" +
            "ykykqJJvKTKTKTEk24Q+FfYXve942hpRSZSVOSvSkzkq8pMpMSTqyVKTKTKTKSpSZSeFf4YAwve/eNobRyUqiSfSkykykykyk2TK" +
            "TZMpNkykyk2Twh8K+wve97xtDShJMlKSrJUpM5KvKTKTKTKTKTKT///C/e942htFJlJVkyk2SpSVZMpNkyk2TEk2smJJtZPwwCEP" +
            "YX73vG0NopMpKlJUpMpMSSrWTKSrJU5K1ZKslSkxJNpSeEPhX2F73veNoaUJJ1KSrJUpMpMpMpMpMpMpMpMpMpMpNk/DAIQ9hfve" +
            "8aUNoSTqJJXpSVKTKTEk2lJlJlJlJlJ///he9+8aUNKKSkJJ9ZMpKlJlJsmUmyZSbJlJcpMpM5N+Ff4YAwve/eNoaUUmUmUmcnUp" +
            "MpNkxJOpSYkn0pMpMpMpMSTf4YBCHsL973jaGlCSVlZKslSkqcnUpKlJlJlJlJlJlJlJlJsnhX+GAML3v3jaGlFJlJlJsmUmUmyZ" +
            "SbJiSb2T///C97342hpRSXKTZMpMpMpLsmUmyZSXZMpNkxJN7J4Q+v7C97342hpRyUqlJlJlJlJUST6yZSYkn+UmUmJJ1KTKSpSe" +
            "H8IAGwvfveNobQklx9KTEk6lJlJlJlJlJlJlJlJlJlJsmUnhD6/sL3vfjaGlHJSJSkykykykqUmcm8pNkyk2T///C973vG0NopMp" +
            "Nkyk2TKTZMpNkyk2TKTZMpNk8IAHCHsL3ve8aUNopMSSvTkr1kqyVKTOStWSrJU5K2slWSrJUpKlJ4Q+v7C97340oaUclIlKTKTK" +
            "TOT6UmUmyZSbJlJlJlJlJlJXCABwh7C973vG0NoSTqUlWSrJVkqUmyVKSrJlJU5Nv//4Xv3vG0NKKTKS5SYkm0pMpNkykykxJN5S" +
            "ZSZSZSZSev8IAGwvfveNoaUUmJJ9KSpSZSVKTKTKSpSZSVKTKSpSZSZSeEADhD2F73veNoaUJJ1KSoklelJsmUlSk2TKSrJlJsmU" +
            "lWTKT1/hAA2F797xtDShJOpSZSVKTKSpSZSZSZSZSZSf//4Xve/G0NKZJqFJdkykzk7ykzk3iSb2TKTZMpNkyk2Twh9f2F73vxtD" +
            "SikuUmJJ1KTKTZMpMpNkyk2TEk3smUmyev8IAGwvfveNobQknUSSvSk2TKSpSZSbJlJsmUmUmUmyZSeEPr+wve9+NKGlCSXlKTKT" +
            "KTKTZMpMpNkyk2T///C973vGlDaKTKTKTKTEk+lJsmUmUmUmJJVpSbJlJUpPCABwr7C973vG0NopMpKlJlJlJlJlJUpMpMpMpMpM" +
            "STaUmUnhX+GAML3v3jaGlHJSlEk6lJsmUmUmyZSZSbJlJlJUpNkyk8IAHCvsL3ve8bQ2hJOpSVKTKTKTKTKSpSZSZSZSf//4X73v" +
            "G0NKKTEkr1kyk2SpSbJlJVkykykyk2TKTZPwwCEPYX73vG0NKKTKSoknUpKlJslSkykykykykykykykyk8IfCvsL3ve8bQ0oSTH0" +
            "pKlJlJlJlJlJslSk2SpSZSZSbJlJ+GAQh7C/e942hpQknUSSvSkykqUmyVKTKTKTKTKT///C97942hpRSUikzk6lJUpMpNkyk2TK" +
            "TZMpMpMSTeyeFf4YAwve/eNKGlFJlJlJlJiSfWTKTKTKTKTKTKTKTEk3lJ+GAQh7C/e940obQklSVkqUmUmUlSk2TKSpSbJlJlJs" +
            "mUmUnhX+GAML3v3jaGlCScpSYknUpMpNkykxJOpSZSZSf//4Xve/G0NopLlJsmUmUmUmyZSXZMpNkyk2TKS7J4Q+H7C97342htMk" +
            "1GSpSXEk+smUmJJ1ZKlJlJcpMpLlJlJiSbcK/wwBhe9+8bQ0oSS9Skykykykzk+lJlJsmUmUmUmUmUmUnhD4fsL3vfjaG0ck1B9O" +
            "StSkuUmyZSZSZyV6UmUlyk///wve97xtDShJNoknVkyk2TKTZMpNkyk2TKTOTeUmyeEADhD2F73veNoaUUlykykmwpMSTqUmUmUm" +
            "UmUmUmUmcn0pKsnhD6/sL3vfjaGlHJSqJJ9KTZMpMpMpKlJsmUlSkqcnUpKlJUpPCABwh7C973vGlDShJLzSkykmwST6UmUmJJvK" +
            "TKTEk6lJ///he/fj4+JJR1ZKnJVrJU5KvZKslWSrJVkqUktPH4/kIyVZKsldf4YBsL378fHyklsSSjtZKslTkq1kqyVZKslWSrJV" +
            "kqUlGyZSUeEAD/2CK94+PnJkrJU5K1ZKlJLQpKM5K1ZKlJLQpKNkqyVKSjZPxH8PITX+GAbC9+/o+Jct2iSUdWSrJU5K1ZKnJWpy" +
            "VaclaslWSsAAAAKxbW9vdgAAAGxtdmhkAAAAAOcDGL3nAxi9AAAPoAAAA+gAAQAAAQAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAA" +
            "AAABAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgAAAfh0cmFrAAAAXHRraGQAAAAB5wMYvecD" +
            "GL0AAAABAAAAAAAAA+gAAAAAAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAABAAAAAAAAAAAAAAAAAABAAAAAA8AAAAJYAAAA" +
            "AAGUbWRpYQAAACBtZGhkAAAAAOcDGL3nAxi9AAAPoAAAA+hVxAAAAAAALWhkbHIAAAAAAAAAAHZpZGUAAAAAAAAAAAAAAABWaWRl" +
            "b0hhbmRsZXIAAAABP21pbmYAAAAUdm1oZAAAAAEAAAAAAAAAAAAAACRkaW5mAAAAHGRyZWYAAAAAAAAAAQAAAAx1cmwgAAAAAQAA" +
            "AP9zdGJsAAAAl3N0c2QAAAAAAAAAAQAAAIdhdmMxAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAA8ACWABIAAAASAAAAAAAAAABCkFW" +
            "QyBDb2RpbmcAAAAAAAAAAAAAAAAAAAAAAAAAAAAAGP//AAAAMWF2Y0MBQsAf/+EAGmdCwB+VsDwE35cBEAAAAwAQAAADAIDaCIRu" +
            "AQAEaMqPIAAAABhzdHRzAAAAAAAAAAEAAAABAAAD6AAAABxzdHNjAAAAAAAAAAEAAAABAAAAAQAAAAEAAAAYc3RzegAAAAAAAAAA" +
            "AAAAAQAAFykAAAAUc3RjbwAAAAAAAAABAAAATwAAAEV1ZHRhAAAANW1ldGEAAAAAAAAAIWhkbHIAAAAAAAAAAG1kaXIAAAAAAAAA" +
            "AAAAAAAAAAAACGlsc3QAAAAIWHRyYQ==";
    }
}
