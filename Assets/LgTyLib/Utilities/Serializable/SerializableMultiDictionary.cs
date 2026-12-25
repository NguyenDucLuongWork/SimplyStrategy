using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace LgTyLib.Lib
{
    /// <summary>
    /// Used AI
    /// </summary>
    /// <typeparam name="K"></typeparam>
    /// <typeparam name="V"></typeparam>
    [System.Serializable]
    public class SerializableMultiDictionary<K, V>
    {
        [System.Serializable]
        public struct KeyValuePair
        {
            public K key;
            public V value;

            public KeyValuePair(K key, V value)
            {
                this.key = key;
                this.value = value;
            }
        }

        [SerializeField]
        private KeyValuePair[] m_Pairs = new KeyValuePair[0];

        private Dictionary<K, List<V>> m_Dictionary;

        private Dictionary<K, List<V>> Dictionary
        {
            get
            {
                if (m_Dictionary == null)
                {
                    RefreshDictionary();
                }
                return m_Dictionary;
            }
        }

        private void RefreshDictionary()
        {
            m_Dictionary = new Dictionary<K, List<V>>();

            for (int i = 0; i < m_Pairs.Length; i++)
            {
                if (m_Pairs[i].key != null)
                {
                    if (!m_Dictionary.ContainsKey(m_Pairs[i].key))
                    {
                        m_Dictionary[m_Pairs[i].key] = new List<V>();
                    }
                    m_Dictionary[m_Pairs[i].key].Add(m_Pairs[i].value);
                }
            }
        }

        // Multi-dictionary interface
        public List<V> this[K key]
        {
            get
            {
                if (Dictionary.ContainsKey(key))
                    return new List<V>(Dictionary[key]); // Return a copy to prevent external modification
                return new List<V>();
            }
        }

        public int Count => Dictionary.Count;
        public int TotalValueCount => Dictionary.Values.Sum(list => list.Count);
        public ICollection<K> Keys => Dictionary.Keys;
        public IEnumerable<V> Values => Dictionary.Values.SelectMany(list => list);

        public void Add(K key, V value)
        {
            if (!Dictionary.ContainsKey(key))
            {
                Dictionary[key] = new List<V>();
            }
            Dictionary[key].Add(value);
            SyncArrayFromDictionary();
        }

        public void AddRange(K key, IEnumerable<V> values)
        {
            if (!Dictionary.ContainsKey(key))
            {
                Dictionary[key] = new List<V>();
            }
            Dictionary[key].AddRange(values);
            SyncArrayFromDictionary();
        }

        public bool ContainsKey(K key)
        {
            return Dictionary.ContainsKey(key);
        }

        public bool ContainsValue(K key, V value)
        {
            return Dictionary.ContainsKey(key) && Dictionary[key].Contains(value);
        }

        public bool Remove(K key)
        {
            bool result = Dictionary.Remove(key);
            if (result)
            {
                SyncArrayFromDictionary();
            }
            return result;
        }

        public bool Remove(K key, V value)
        {
            if (Dictionary.ContainsKey(key))
            {
                bool removed = Dictionary[key].Remove(value);
                if (removed)
                {
                    // Remove the key entirely if no values remain
                    if (Dictionary[key].Count == 0)
                    {
                        Dictionary.Remove(key);
                    }
                    SyncArrayFromDictionary();
                    return true;
                }
            }
            return false;
        }

        public int RemoveAll(K key, System.Predicate<V> match)
        {
            if (Dictionary.ContainsKey(key))
            {
                int removedCount = Dictionary[key].RemoveAll(match);
                if (removedCount > 0)
                {
                    // Remove the key entirely if no values remain
                    if (Dictionary[key].Count == 0)
                    {
                        Dictionary.Remove(key);
                    }
                    SyncArrayFromDictionary();
                }
                return removedCount;
            }
            return 0;
        }

        public bool TryGetValues(K key, out List<V> values)
        {
            if (Dictionary.ContainsKey(key))
            {
                values = new List<V>(Dictionary[key]); // Return a copy
                return true;
            }
            values = new List<V>();
            return false;
        }

        public void Clear()
        {
            Dictionary.Clear();
            m_Pairs = new KeyValuePair[0];
        }

        public void Clear(K key)
        {
            if (Dictionary.ContainsKey(key))
            {
                Dictionary.Remove(key);
                SyncArrayFromDictionary();
            }
        }

        public IEnumerator<System.Collections.Generic.KeyValuePair<K, List<V>>> GetEnumerator()
        {
            return Dictionary.GetEnumerator();
        }

        public IEnumerable<System.Collections.Generic.KeyValuePair<K, V>> GetAllPairs()
        {
            foreach (var kvp in Dictionary)
            {
                foreach (var value in kvp.Value)
                {
                    yield return new System.Collections.Generic.KeyValuePair<K, V>(kvp.Key, value);
                }
            }
        }

        private void SyncArrayFromDictionary()
        {
            var allPairs = new List<KeyValuePair>();

            foreach (var kvp in m_Dictionary)
            {
                foreach (var value in kvp.Value)
                {
                    allPairs.Add(new KeyValuePair(kvp.Key, value));
                }
            }

            m_Pairs = allPairs.ToArray();
        }

        // Call this method to refresh the internal dictionary when you modify the array in the inspector
        [ContextMenu("Refresh Dictionary")]
        public void RefreshFromInspector()
        {
            RefreshDictionary();
        }

        // Utility methods
        public int GetValueCount(K key)
        {
            return Dictionary.ContainsKey(key) ? Dictionary[key].Count : 0;
        }

        public V GetFirstValue(K key)
        {
            if (Dictionary.ContainsKey(key) && Dictionary[key].Count > 0)
            {
                return Dictionary[key][0];
            }
            return default(V);
        }

        public V GetLastValue(K key)
        {
            if (Dictionary.ContainsKey(key) && Dictionary[key].Count > 0)
            {
                var list = Dictionary[key];
                return list[list.Count - 1];
            }
            return default(V);
        }

        public bool TryGetFirstValue(K key, out V value)
        {
            if (Dictionary.ContainsKey(key) && Dictionary[key].Count > 0)
            {
                value = Dictionary[key][0];
                return true;
            }
            value = default(V);
            return false;
        }

        public bool TryGetLastValue(K key, out V value)
        {
            if (Dictionary.ContainsKey(key) && Dictionary[key].Count > 0)
            {
                var list = Dictionary[key];
                value = list[list.Count - 1];
                return true;
            }
            value = default(V);
            return false;
        }
    }
}