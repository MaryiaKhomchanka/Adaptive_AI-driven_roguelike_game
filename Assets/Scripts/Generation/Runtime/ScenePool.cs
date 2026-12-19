using System;
using System.Collections.Generic;
using UnityEngine;

namespace Generation.Runtime
{
    // Room fades must not keep writing to a renderer after it is reused.
    public interface IPooledVisual { }

    public sealed class ScenePool<T> where T : Component
    {
        readonly Stack<T> free = new Stack<T>();
        readonly Func<T> create;
        readonly int capacity;
        Transform storage;

        public ScenePool(Func<T> create, int capacity)
        {
            this.create = create;
            this.capacity = capacity;
        }

        public T Rent(Transform parent, Vector3 position)
        {
            // GameFlow uses single-scene loads. Storage dies with its scene.
            if (storage == null)
            {
                free.Clear();
                storage = new GameObject(typeof(T).Name + " Pool").transform;
            }

            T item = null;
            while (item == null && free.Count > 0) item = free.Pop();
            if (item == null)
            {
                item = create();
                item.gameObject.SetActive(false);
            }

            item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(position, Quaternion.identity);
            return item; // The caller resets state before activating it.
        }

        public void Return(T item)
        {
            if (item == null || !item.gameObject.activeSelf) return;
            item.gameObject.SetActive(false);
            if (storage == null || free.Count >= capacity)
            {
                UnityEngine.Object.Destroy(item.gameObject);
                return;
            }
            item.transform.SetParent(storage, false);
            free.Push(item);
        }
    }
}