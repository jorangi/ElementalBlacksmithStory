using Cysharp.Text;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// 골드 및 금액을 단위 문자열로 포맷하는 정적 헬퍼 클래스
    /// </summary>
    public static class CurrencyFormatHelper
    {
        private const string COIN_ICON_PREFIX = "<size=60%><sprite name=\"CoinSack\"></size>";
        public const string COMPACT_COIN_ICON_PREFIX = "<voffset=0.2em><size=40%><sprite name=\"CoinSack\"></size></voffset>";

        private readonly struct UnitEntry
        {
            public readonly ulong Divisor;
            public readonly string Suffix;

            public UnitEntry(ulong divisor, string suffix)
            {
                Divisor = divisor;
                Suffix = suffix;
            }
        }

        private static readonly UnitEntry[] KoreanUnits = new[]
        {
            new UnitEntry(1_000_000_000_000UL, "조"),
            new UnitEntry(100_000_000UL, "억"),
            new UnitEntry(10_000UL, "만"),
        };

        /// <summary>
        /// 금액을 한국어 단위를 포함한 문자열로 변환
        /// </summary>
        public static string FormatKoreanUnit(ulong amount)
        {
            if (amount == 0UL)
            {
                return "0";
            }

            if (amount < 10_000UL)
            {
                return ZString.Format("{0:N0}", amount);
            }

            using var sb = ZString.CreateStringBuilder();
            ulong remaining = amount;

            for (int i = 0; i < KoreanUnits.Length; i++)
            {
                ulong divisor = KoreanUnits[i].Divisor;
                if (remaining >= divisor)
                {
                    ulong quotient = remaining / divisor;
                    remaining %= divisor;

                    if (sb.Length > 0)
                    {
                        sb.Append(' ');
                    }
                    sb.AppendFormat("{0:N0}", quotient);
                    sb.Append(KoreanUnits[i].Suffix);
                }
            }

            if (remaining > 0UL)
            {
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }
                sb.AppendFormat("{0:N0}", remaining);
            }

            return sb.ToString();
        }

        /// <summary>
        /// 금액을 한국어 단위와 "G" 접미사가 포함된 문자열로 변환
        /// </summary>
        public static string FormatGold(ulong amount)
        {
            return ZString.Format("{0} G", FormatKoreanUnit(amount));
        }

        /// <summary>
        /// 금액을 코인 아이콘 스프라이트 태그와 한국어 단위, "G" 접미사가 포함된 문자열로 변환
        /// </summary>
        public static string FormatGoldWithIcon(ulong amount, string prefix = COIN_ICON_PREFIX)
        {
            return ZString.Format("{0}{1} G", prefix, FormatKoreanUnit(amount));
        }
    }
}
