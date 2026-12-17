using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;

namespace ElementalBlacksmithStory.Core
{
    /// <summary>
    /// 원소 속성(ElementType)의 표시명 변환 및 목록 포맷을 담당하는 정적 헬퍼 클래스
    /// </summary>
    public static class ElementTypeHelper
    {
        /// <summary>
        /// 원소 속성 목록을 표시용 문자열로 조합
        /// </summary>
        public static string FormatAttributes(IReadOnlyList<ElementType> elementTypes)
        {
            if (elementTypes == null || elementTypes.Count == 0)
            {
                return "무속성";
            }

            if (elementTypes.Count == 1)
            {
                return GetDisplayName(elementTypes[0]);
            }

            using var sb = ZString.CreateStringBuilder();
            for (int i = 0; i < elementTypes.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(GetDisplayName(elementTypes[i]));
            }
            return sb.ToString();
        }

        /// <summary>
        /// 단일 원소 속성의 한글 표시명을 반환
        /// </summary>
        public static string GetDisplayName(ElementType elementType) => elementType switch
        {
            ElementType.Flame => "화염",
            ElementType.Cold => "냉기",
            ElementType.Lightning => "번개",
            ElementType.Wind => "바람",
            ElementType.Earth => "땅",
            ElementType.Holy => "신성",
            ElementType.Dark => "어둠",
            _ => string.Empty
        };
    }
}
