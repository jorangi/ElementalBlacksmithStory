using UnityEngine;

namespace ElementalBlacksmithStory.UI
{
    public interface IVirtualScrollAdapter
    {
        int ItemCount { get; }
        void OnSlotCreated(int slotIndex, GameObject slotObject);
        void OnSlotBind(int slotIndex, int dataIndex);
    }
}