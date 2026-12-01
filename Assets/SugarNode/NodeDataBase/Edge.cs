using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace SugarNode
{

    public class BiDictionary<TKey, TValue>
    {
        private Dictionary<TKey, TValue> forwardDictionary = new Dictionary<TKey, TValue>();
        private Dictionary<TValue, TKey> reverseDictionary = new Dictionary<TValue, TKey>();

        public void Add(TKey key, TValue value)
        {
            /* if (forwardDictionary.ContainsKey(key) || reverseDictionary.ContainsKey(value))
            {
                throw new ArgumentException("Key or value already exists.");
            } */
            forwardDictionary.TryAdd(key, value);
            reverseDictionary.TryAdd(value, key);
        }

        public TValue this[TKey key]
        {
            get
            {
                if (forwardDictionary.TryGetValue(key, out var ret) && ret != null)
                    return ret;
                return default;
            }
            set
            {
                TValue oldValue = forwardDictionary[key];
                forwardDictionary[key] = value;
                reverseDictionary.Remove(oldValue);
                reverseDictionary.Add(value, key);
            }
        }

        public TKey this[TValue value]
        {
           get
            {
                if (reverseDictionary.TryGetValue(value, out var ret) && ret != null)
                    return ret;
                return default;
            }
        }

        public bool ContainsKey(TKey key)
        {
            return forwardDictionary.ContainsKey(key);
        }

        public bool ContainsValue(TValue value)
        {
            return reverseDictionary.ContainsKey(value);
        }

        public void Remove(TKey key)
        {
            TValue value = forwardDictionary[key];
            forwardDictionary.Remove(key);
            reverseDictionary.Remove(value);
        }

        public void Remove(TValue value)
        {
            TKey key = reverseDictionary[value];
            forwardDictionary.Remove(key);
            reverseDictionary.Remove(value);
        }
    }
    [Serializable]
    public class SerializableDictionary<TKey, TValue> : Dictionary<TKey, TValue>, ISerializationCallbackReceiver
    {
        [SerializeField, HideInInspector]
        private List<Kvp> serializableList;
        public void OnAfterDeserialize()
        {
            foreach (var listItem in serializableList)
                TryAdd(listItem.key, listItem.value);
            serializableList.Clear();
            serializableList = null;
        }
        public void OnBeforeSerialize()
        {
            serializableList = this.Select(kvp => new Kvp
            {
                key = kvp.Key,
                value = kvp.Value
            }).ToList();
        }
        [HideInInspector, Serializable]
        private class Kvp
        {
            public TKey key;
            public TValue value;
        }
    }
    [Serializable, HideInInspector]
    public sealed class ConnectionNets : Dictionary<string, HashSet<string>>, ISerializationCallbackReceiver
    {
        public void AddConnectGUID(string input, string output)
        {
            if (!TryGetValue(output, out var inputs))
                Add(output, new HashSet<string>() { input });
            else inputs.Add(input);
        }
        public void RemoveConnectGUID(string input, string output)
        {
            if (TryGetValue(output, out var inputs))
            {
                inputs.Remove(input);
                if (inputs.Count == 0)
                    Remove(output);
            }
        }
        [SerializeField, HideInInspector]
        private List<Kvp> serializableList;
        public void OnAfterDeserialize()
        {
            foreach (var listItem in serializableList)
                TryAdd(listItem.key, listItem.value.ToHashSet());
            serializableList.Clear();
            serializableList = null;
        }
        public void OnBeforeSerialize()
        {
            serializableList = this.Select(kvp => new Kvp
            {
                key = kvp.Key,
                value = kvp.Value.ToList()
            }).ToList();
        }
        [HideInInspector, Serializable]
        private class Kvp
        {
            public string key;
            public List<string> value;
        }
    }
}