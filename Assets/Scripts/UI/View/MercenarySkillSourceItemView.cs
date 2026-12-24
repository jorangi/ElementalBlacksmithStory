using Alchemy.Inspector;
using Cysharp.Text;
using TMPro;
using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public class MercenarySkillSourceItemView : MonoBehaviour
    {
        [BoxGroup("출처 정보"), LabelText("출처 이름"), SerializeField]
        private TextMeshProUGUI _sourceNameText;
        [BoxGroup("출처 정보"), LabelText("추가 레벨"), SerializeField]
        private TextMeshProUGUI _bonusLevelText;

        public void SetSourceName(string sourceName)
        {
            if (_sourceNameText != null)
            {
                _sourceNameText.SetText(sourceName);
            }
        }

        public void SetBonusLevel(int bonusLevel)
        {
            if (_bonusLevelText != null)
            {
                _bonusLevelText.SetTextFormat("+{0}", bonusLevel);
            }
        }

        public void SetData(string sourceName, int bonusLevel)
        {
            SetSourceName(sourceName);
            SetBonusLevel(bonusLevel);
        }
    }
}
