using Cysharp.Text;
using ElementalBlacksmithStory.Core;
using R3;
using TMPro;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public readonly struct CodexGridSlotEntry
    {
        public readonly CodexNodeRenderInfo NodeInfo;
        public readonly int Numbering;

        public CodexGridSlotEntry(in CodexNodeRenderInfo nodeInfo, int numbering)
        {
            NodeInfo = nodeInfo;
            Numbering = numbering;
        }
    }

    /// <summary>
    /// 무기 도감 목록 그리드의 단일 슬롯
    /// </summary>
    public class WeaponCodexGridSlotView : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private WeaponCodexNodeView nodeView;
        [SerializeField] private TMP_Text numberingText;

        public uint WeaponId => nodeView != null ? nodeView.WeaponId : 0u;

        public Observable<uint> OnClicked => nodeView != null
            ? nodeView.OnClicked
            : Observable.Empty<uint>();

        private void Awake()
        {
            if (nodeView == null)
            {
                nodeView = GetComponent<WeaponCodexNodeView>();
            }
        }

        public void SetData(in CodexGridSlotEntry entry, WeaponSpriteLoader spriteLoader)
        {
            if (nodeView == null)
            {
                nodeView = GetComponent<WeaponCodexNodeView>();
            }

            if (nodeView != null)
            {
                nodeView.SetData(entry.NodeInfo, spriteLoader);
            }

            if (numberingText != null)
            {
                numberingText.SetText(ZString.Format("{0:D3}", entry.Numbering));
            }
        }
    }
}
