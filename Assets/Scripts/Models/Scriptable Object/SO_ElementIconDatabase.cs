using System;
using UnityEngine;

namespace ElementalBlacksmithStory.Data
{
    [CreateAssetMenu(fileName = "SO_ElementIconDatabase", menuName = "Scriptable Objects/SO_ElementIconDatabase")]
    public class SO_ElementIconDatabase : ScriptableObject
    {
        [Serializable]
        public struct ElementIconEntry
        {
            [SerializeField] private ElementType _elementType;
            [SerializeField] private Sprite _icon;

            public readonly ElementType ElementType => _elementType;
            public readonly Sprite Icon => _icon;
        }

        [SerializeField] private ElementIconEntry[] _entries;

        public Sprite GetIcon(ElementType elementType)
        {
            if (_entries == null) return null;
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].ElementType == elementType)
                {
                    return _entries[i].Icon;
                }
            }
            return null;
        }
    }
}
