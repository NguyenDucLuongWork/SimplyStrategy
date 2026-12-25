//using System;
//using System.Collections.Generic;
//using Latios;
//using Unity.Entities;
//using UnityEngine;

//namespace Latios
//{
//    /// <summary>
//    /// A serializable wrapper around DynamicHashMap for Unity Inspector debugging.
//    /// This class allows you to view hash map contents in the inspector and convert
//    /// between serializable data and ECS components.
//    /// </summary>
//    [System.Serializable]
//    public class SerializableHashMap<TKey, TValue>
//        where TKey : unmanaged, IEquatable<TKey>
//        where TValue : unmanaged
//    {
//        [SerializeField]
//        private List<SerializableKeyValuePair<TKey, TValue>> pairs = new List<SerializableKeyValuePair<TKey, TValue>>();

//        /// <summary>
//        /// Gets the number of key-value pairs in the hash map
//        /// </summary>
//        public int Count => pairs.Count;

//        /// <summary>
//        /// Gets all key-value pairs as a read-only list
//        /// </summary>
//        public IReadOnlyList<SerializableKeyValuePair<TKey, TValue>> Pairs => pairs;

//        /// <summary>
//        /// Creates a SerializableHashMap from entity data containing a DynamicHashMap
//        /// </summary>
//        /// <param name="entityManager">The EntityManager to read from</param>
//        /// <param name="entity">The entity containing the hash map data</param>
//        /// <typeparam name="TBufferElement">The buffer element type that contains the Pair data</typeparam>
//        /// <returns>A new SerializableHashMap populated with data from the entity</returns>
//        public static SerializableHashMap<TKey, TValue> FromEntityData<TBufferElement>(
//            EntityManager entityManager,
//            Entity entity)
//            where TBufferElement : unmanaged, IBufferElementData
//        {
//            var result = new SerializableHashMap<TKey, TValue>();

//            if (!entityManager.HasBuffer<TBufferElement>(entity))
//            {
//                Debug.LogWarning($"Entity does not have buffer component {typeof(TBufferElement).Name}");
//                return result;
//            }

//            var buffer = entityManager.GetBuffer<TBufferElement>(entity);

//            // Convert buffer to DynamicHashMap.Pair buffer
//            // This assumes TBufferElement contains or can be cast to DynamicHashMap<TKey, TValue>.Pair
//            var pairBuffer = buffer.Reinterpret<DynamicHashMap<TKey, TValue>.Pair>();
//            var hashMap = new DynamicHashMap<TKey, TValue>(pairBuffer);

//            result.FromDynamicHashMap(hashMap);
//            return result;
//        }

//        /// <summary>
//        /// Populates this SerializableHashMap from a DynamicHashMap
//        /// </summary>
//        /// <param name="dynamicHashMap">The DynamicHashMap to copy from</param>
//        public void FromDynamicHashMap(DynamicHashMap<TKey, TValue> dynamicHashMap)
//        {
//            pairs.Clear();

//            foreach (var (key, value) in dynamicHashMap)
//            {
//                pairs.Add(new SerializableKeyValuePair<TKey, TValue>(key, value));
//            }
//        }

//        /// <summary>
//        /// Converts this SerializableHashMap to a DynamicHashMap using the provided buffer
//        /// </summary>
//        /// <param name="buffer">The buffer to populate with hash map data</param>
//        /// <returns>A DynamicHashMap backed by the provided buffer</returns>
//        public DynamicHashMap<TKey, TValue> ToDynamicHashMap(DynamicBuffer<DynamicHashMap<TKey, TValue>.Pair> buffer)
//        {
//            buffer.Clear();
//            var hashMap = new DynamicHashMap<TKey, TValue>(buffer);

//            foreach (var pair in pairs)
//            {
//                hashMap.TryAdd(pair.Key, pair.Value);
//            }

//            return hashMap;
//        }

//        /// <summary>
//        /// Adds a key-value pair to the serializable hash map
//        /// </summary>
//        public void Add(TKey key, TValue value)
//        {
//            // Check if key already exists
//            for (int i = 0; i < pairs.Count; i++)
//            {
//                if (pairs[i].Key.Equals(key))
//                {
//                    pairs[i] = new SerializableKeyValuePair<TKey, TValue>(key, value);
//                    return;
//                }
//            }

//            pairs.Add(new SerializableKeyValuePair<TKey, TValue>(key, value));
//        }

//        /// <summary>
//        /// Removes a key-value pair from the serializable hash map
//        /// </summary>
//        public bool Remove(TKey key)
//        {
//            for (int i = 0; i < pairs.Count; i++)
//            {
//                if (pairs[i].Key.Equals(key))
//                {
//                    pairs.RemoveAt(i);
//                    return true;
//                }
//            }
//            return false;
//        }

//        /// <summary>
//        /// Tries to get a value for the specified key
//        /// </summary>
//        public bool TryGetValue(TKey key, out TValue value)
//        {
//            foreach (var pair in pairs)
//            {
//                if (pair.Key.Equals(key))
//                {
//                    value = pair.Value;
//                    return true;
//                }
//            }
//            value = default;
//            return false;
//        }

//        /// <summary>
//        /// Clears all key-value pairs
//        /// </summary>
//        public void Clear()
//        {
//            pairs.Clear();
//        }

//        /// <summary>
//        /// Updates the serializable data from entity data for debugging
//        /// Call this in your debug update loop to refresh the inspector view
//        /// </summary>
//        public void RefreshFromEntityData<TBufferElement>(
//            EntityManager entityManager,
//            Entity entity)
//            where TBufferElement : unmanaged, IBufferElementData
//        {
//            if (!entityManager.Exists(entity) || !entityManager.HasBuffer<TBufferElement>(entity))
//                return;

//            var updated = FromEntityData<TBufferElement>(entityManager, entity);
//            this.pairs = updated.pairs;
//        }
//    }

//    /// <summary>
//    /// A serializable key-value pair for Unity Inspector display
//    /// </summary>
//    [System.Serializable]
//    public struct SerializableKeyValuePair<TKey, TValue>
//        where TKey : unmanaged, IEquatable<TKey>
//        where TValue : unmanaged
//    {
//        [SerializeField] private SerializableWrapper<TKey> key;
//        [SerializeField] private SerializableWrapper<TValue> value;

//        public TKey Key => key.Value;
//        public TValue Value => value.Value;

//        public SerializableKeyValuePair(TKey key, TValue value)
//        {
//            this.key = new SerializableWrapper<TKey>(key);
//            this.value = new SerializableWrapper<TValue>(value);
//        }
//    }

//    /// <summary>
//    /// A wrapper that makes unmanaged types serializable in Unity Inspector
//    /// Uses JSON serialization as a fallback and handles common Unity types specially
//    /// </summary>
//    [System.Serializable]
//    public struct SerializableWrapper<T> where T : unmanaged
//    {
//        [SerializeField] private string serializedValue;
//        [SerializeField] private bool useDirectSerialization;

//        // Direct serialization fields for common types
//        [SerializeField] private int intValue;
//        [SerializeField] private float floatValue;
//        [SerializeField] private bool boolValue;

//        private T _value;
//        private bool _hasValue;

//        public T Value
//        {
//            get
//            {
//                if (!_hasValue)
//                {
//                    DeserializeValue();
//                    _hasValue = true;
//                }
//                return _value;
//            }
//        }

//        public SerializableWrapper(T value)
//        {
//            _value = value;
//            _hasValue = true;
//            serializedValue = string.Empty;
//            useDirectSerialization = false;
//            intValue = 0;
//            floatValue = 0f;
//            boolValue = false;

//            SerializeValue(value);
//        }

//        private void SerializeValue(T value)
//        {
//            // Handle common types with direct serialization for better inspector display
//            if (typeof(T) == typeof(int))
//            {
//                useDirectSerialization = true;
//                intValue = UnsafeUtility.As<T, int>(ref value);
//                return;
//            }

//            if (typeof(T) == typeof(float))
//            {
//                useDirectSerialization = true;
//                floatValue = UnsafeUtility.As<T, float>(ref value);
//                return;
//            }

//            if (typeof(T) == typeof(bool))
//            {
//                useDirectSerialization = true;
//                boolValue = UnsafeUtility.As<T, bool>(ref value);
//                return;
//            }

//            // Fallback to JSON serialization
//            useDirectSerialization = false;
//            try
//            {
//                serializedValue = JsonUtility.ToJson(new SerializationHelper<T> { value = value });
//            }
//            catch
//            {
//                // If JSON fails, store as string representation
//                serializedValue = value.ToString();
//            }
//        }

//        private void DeserializeValue()
//        {
//            if (useDirectSerialization)
//            {
//                if (typeof(T) == typeof(int))
//                {
//                    _value = UnsafeUtility.As<int, T>(ref intValue);
//                    return;
//                }

//                if (typeof(T) == typeof(float))
//                {
//                    _value = UnsafeUtility.As<float, T>(ref floatValue);
//                    return;
//                }

//                if (typeof(T) == typeof(bool))
//                {
//                    _value = UnsafeUtility.As<bool, T>(ref boolValue);
//                    return;
//                }
//            }

//            // Fallback to JSON deserialization
//            if (!string.IsNullOrEmpty(serializedValue))
//            {
//                try
//                {
//                    _value = JsonUtility.FromJson<SerializationHelper<T>>(serializedValue).value;
//                }
//                catch
//                {
//                    _value = default;
//                }
//            }
//            else
//            {
//                _value = default;
//            }
//        }

//        [System.Serializable]
//        private struct SerializationHelper<U> where U : unmanaged
//        {
//            public U value;
//        }
//    }

//    // Helper extension for unsafe casting
//    public static class UnsafeUtility
//    {
//        public static ref TTo As<TFrom, TTo>(ref TFrom source)
//            where TFrom : struct
//            where TTo : struct
//        {
//            return ref System.Runtime.CompilerServices.Unsafe.As<TFrom, TTo>(ref source);
//        }
//    }

//    // Example implementations for common types (now optional since the wrapper handles them directly)
//    public struct SerializableInt : IEquatable<SerializableInt>
//    {
//        public int value;
//        public static implicit operator int(SerializableInt s) => s.value;
//        public static implicit operator SerializableInt(int i) => new SerializableInt { value = i };
//        public bool Equals(SerializableInt other) => value == other.value;
//        public override bool Equals(object obj) => obj is SerializableInt other && Equals(other);
//        public override int GetHashCode() => value.GetHashCode();
//        public override string ToString() => value.ToString();
//    }

//    public struct SerializableEntity : IEquatable<SerializableEntity>
//    {
//        public Entity entity;
//        public static implicit operator Entity(SerializableEntity s) => s.entity;
//        public static implicit operator SerializableEntity(Entity e) => new SerializableEntity { entity = e };
//        public bool Equals(SerializableEntity other) => entity == other.entity;
//        public override bool Equals(object obj) => obj is SerializableEntity other && Equals(other);
//        public override int GetHashCode() => entity.GetHashCode();
//        public override string ToString() => $"Entity({entity.Index}.{entity.Version})";
//    }
//}