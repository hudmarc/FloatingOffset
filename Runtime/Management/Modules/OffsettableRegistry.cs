using System.Collections.Generic;
using FloatingOffset.Runtime.Types;

// ENGINE AGNOSTIC
namespace FloatingOffset.Runtime
{

    public class OffsettableRegistry<TSceneKey>
    {
        private struct Listable<T> where T : class
        {
            public T first;
            public List<T> more;

            public Listable(T item)
            {
                first = item;
                more = null;
            }

            public Listable(Listable<T> list, T new_item)
            {
                if (list.first == null)
                {
                    first = new_item;
                    more = null;
                    return;
                }
                first = list.first;
                if (list.more == null)
                {
                    more = new List<T> { new_item };
                }
                else
                {
                    more = list.more;
                    more.Add(new_item);
                }
            }
        }
        private Dictionary<object, Listable<ISceneKeyedObject<TSceneKey>>> offsettables = new Dictionary<object, Listable<ISceneKeyedObject<TSceneKey>>>();

        private Dictionary<object, Listable<IPreSceneOffsetListener<TSceneKey>>> pre_listeners = new Dictionary<object, Listable<IPreSceneOffsetListener<TSceneKey>>>();

        private Dictionary<object, Listable<ISceneOffsetListener<TSceneKey>>> listeners = new Dictionary<object, Listable<ISceneOffsetListener<TSceneKey>>>();

        private Dictionary<object, Listable<IPostSceneOffsetListener<TSceneKey>>> post_listeners = new Dictionary<object, Listable<IPostSceneOffsetListener<TSceneKey>>>();

        private HashSet<object> ignore_list = new HashSet<object>();

        public OffsettableRegistry(bool logging)
        {
            if (logging)
                UnityEngine.Debug.Log("(Server/Client) Instantiated OffsettableRegistry");
        }
        /// <summary>
        /// The raw count of offsettables registered to the Registry.
        /// </summary>
        public int Count => offsettables.Count;

        public void RegisterOffsettable(ISceneKeyedObject<TSceneKey> keyed_object, bool ignore = false)
        {
            var key = keyed_object.GetEngineObject();
            if (ignore)
            {
                ignore_list.Add(key);
            }

            offsettables.Add(key, new Listable<ISceneKeyedObject<TSceneKey>>(offsettables.GetValueOrDefault(key), keyed_object));

            // type dance

            var pre_listener = keyed_object as IPreSceneOffsetListener<TSceneKey>;
            if (pre_listener != null)
                Append(pre_listeners, key, pre_listener);

            var listener = keyed_object as ISceneOffsetListener<TSceneKey>;
            if (listener != null)
                Append(listeners, key, listener);

            var post_listener = keyed_object as IPostSceneOffsetListener<TSceneKey>;
            if (post_listener != null)
                Append(post_listeners, key, post_listener);
        }

        private static void Append<T>(Dictionary<object, Listable<T>> dict, object key, T item) where T : class
        {
            dict.TryGetValue(key, out var existing);
            dict[key] = new Listable<T>(existing, item);
        }

        /// <summary>
        /// Unregister the given keyed object.
        /// </summary>
        /// <param name="keyed_object">The object to unregister.</param>
        /// <returns>True if the object contained multiple offsettables, false otherwise.</returns>
        public bool UnregisterKeyedObject(ISceneKeyedObject<TSceneKey> keyed_object)
        {
            var key = keyed_object.GetEngineObject();

            offsettables.Remove(keyed_object.GetEngineObject());
            pre_listeners.Remove(keyed_object.GetEngineObject());
            listeners.Remove(keyed_object.GetEngineObject());
            post_listeners.Remove(keyed_object.GetEngineObject());
            ignore_list.Remove(keyed_object.GetEngineObject());

            return offsettables.TryGetValue(key, out var value) && value.more != null;
        }
        public void DoPreCallbacks(object obj, Vector3d old_offset, Vector3d new_offset, TSceneKey destination)
        {
            if (pre_listeners.TryGetValue(obj, out var listener))
            {
                listener.first.OnPreOffset(old_offset, new_offset, destination);

                if (listener.more != null)
                    foreach (var additional in listener.more)
                        additional.OnPreOffset(old_offset, new_offset, destination);
            }
        }

        public void DoCallbacks(object obj, Vector3d old_offset, Vector3d new_offset, TSceneKey destination)
        {
            if (listeners.TryGetValue(obj, out var listener))
            {
                listener.first.OnOffset(old_offset, new_offset, destination);

                if (listener.more != null)
                    foreach (var additional in listener.more)
                        additional.OnOffset(old_offset, new_offset, destination);
            }
        }

        public void DoPostCallbacks(object obj, Vector3d old_offset, Vector3d new_offset, TSceneKey destination)
        {
            if (post_listeners.TryGetValue(obj, out var listener))
            {
                listener.first.OnPostOffset(old_offset, new_offset, destination);

                if (listener.more != null)
                    foreach (var additional in listener.more)
                        additional.OnPostOffset(old_offset, new_offset, destination);
            }
        }

        public bool ShouldIgnore(object obj) => ignore_list.Contains(obj);
        public bool HasRegistered(object obj) => offsettables.ContainsKey(obj);
    }
}
