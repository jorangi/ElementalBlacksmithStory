using Cysharp.Text;
using ElementalBlacksmithStory.Data;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ElementalBlacksmithStory.UI
{
    public class InventoryItemCardView : MonoBehaviour, IIdentifiable
    {
        public uint Id { get; private set; }
        public bool IsEquipment { get; private set; }
        [SerializeField] private Image _itemIcon;
        [SerializeField] private TextMeshProUGUI _itemName;
        [SerializeField] private TextMeshProUGUI _itemAmount;
        [SerializeField] private Button _button;
        [SerializeField] private GameObject _highlight;
        public Observable<Unit> OnClickButtonAsObservable()
        {
            if (_button == null)
            {
                Debug.LogError("[InventoryItemCardView]_button이 없습니다.");
                return Observable.Empty<Unit>();
            }
            return _button.OnClickAsObservable();
        }
        public void SetItem(uint id, string name, Sprite icon, bool isEquipment, uint amount = 1)
        {
            _highlight.SetActive(false);
            Id = id;
            _itemIcon.sprite = icon;
            IsEquipment = isEquipment;
            if (_itemName != null) _itemName.SetText(name);
            if (_itemAmount != null && amount > 1)
            {
                _itemAmount.gameObject.SetActive(true);
                _itemAmount.SetText(ZString.Format("{0:N0}", amount));
            }
            else if (_itemAmount != null) _itemAmount.gameObject.SetActive(false);
        }
    }
}