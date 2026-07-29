using System;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Primitives
{
    [Serializable]
    public class SerializableGuid : ISerializationCallbackReceiver
    {
        private Guid m_Guid;
        [SerializeField, HideInInspector] private string m_SerializedGuid;

        public static implicit operator Guid(SerializableGuid serializableGuid) => serializableGuid.m_Guid;
        public static implicit operator SerializableGuid(Guid guid)
        {
            SerializableGuid serializableGuid = new()
            {
                m_Guid = guid,
                m_SerializedGuid = string.Empty
            };
            return serializableGuid;
        }

        public Guid Guid
        {
            get => m_Guid;
            set => m_Guid = value;
        }

        public SerializableGuid()
        {
            
        }
        public SerializableGuid(Guid mGuid)
        {
            m_Guid = mGuid;
            m_SerializedGuid = m_Guid.ToString();
        }

        public static SerializableGuid GetEmpty() => new(Guid.Empty);
        public static SerializableGuid GetNewGuid() => new(Guid.NewGuid());

        public void OnBeforeSerialize()
        {
            m_SerializedGuid = m_Guid.ToString();
        }

        public void OnAfterDeserialize()
        {
            m_Guid = Guid.Empty;
            if (!string.IsNullOrEmpty(m_SerializedGuid) && !Guid.TryParse(m_SerializedGuid, out m_Guid))
                Debug.LogWarning($"Attempted to parse (deserialize) invalid Guid string '{m_SerializedGuid}'. Guid will set to Guid.Empty");
        }

        public void NewGuid()
        {
            m_Guid = Guid.NewGuid();
        }
    }
}