using System.Collections.Generic;
using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using UnityEngine;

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
            ElementType.Frost => "냉기",
            ElementType.Volt => "번개",
            ElementType.Wind => "바람",
            ElementType.Earth => "땅",
            ElementType.Holy => "신성",
            ElementType.Dark => "어둠",
            _ => string.Empty
        };

        /// <summary>
        /// 원소 속성에 대응하는 배지 외부 프레임 색상과 안쪽 배경 색상을 반환
        /// </summary>
        public static void GetBadgeColors(ElementType elementType, out Color frameColor, out Color backColor)
        {
            switch (elementType)
            {
                case ElementType.Flame:
                    frameColor = new Color32(241, 112, 62, 255);
                    backColor = new Color32(58, 20, 12, 255);
                    break;
                case ElementType.Frost:
                    frameColor = new Color32(116, 201, 246, 255);
                    backColor = new Color32(14, 42, 58, 255);
                    break;
                case ElementType.Volt:
                    frameColor = new Color32(236, 188, 49, 255);
                    backColor = new Color32(51, 39, 10, 255);
                    break;
                case ElementType.Wind:
                    frameColor = new Color32(94, 203, 157, 255);
                    backColor = new Color32(13, 44, 34, 255);
                    break;
                case ElementType.Earth:
                    frameColor = new Color32(193, 137, 96, 255);
                    backColor = new Color32(46, 28, 18, 255);
                    break;
                case ElementType.Holy:
                    frameColor = new Color32(237, 243, 252, 255);
                    backColor = new Color32(43, 46, 54, 255);
                    break;
                case ElementType.Dark:
                    frameColor = new Color32(165, 106, 233, 255);
                    backColor = new Color32(33, 18, 58, 255);
                    break;
                default:
                    frameColor = new Color32(181, 183, 190, 255);
                    backColor = new Color32(38, 38, 42, 255);
                    break;
            }
        }
    }
}
