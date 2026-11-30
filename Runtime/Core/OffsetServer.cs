using System;
using System.Collections.Generic;
using System.Diagnostics;
using FloatingOffset.Runtime.Types;

// ENGINE AGNOSTIC
namespace FloatingOffset.Runtime
{
    /// <summary>
    /// The OffsetProcessor manages all offset calculations for the FloatingOffset package. This class should exist as a single instance.
    /// In a multiplayer environment, the OffsetProcessor will not be active on clients.
    /// </summary>
    public class OffsetProcessor<TSceneKey>
    {
        /// <summary>
        /// Quickly iterable list of views. An OffsetView is here <==> it is considered a view.
        /// </summary>
        private List<IOffsetObject<TSceneKey>> views = new List<IOffsetObject<TSceneKey>>();
        private HashSet<IOffsetObject<TSceneKey>> views_to_remove = new HashSet<IOffsetObject<TSceneKey>>();

        /// <summary>
        /// Tracks all OffsetScenes in one array.
        /// </summary>
        private OffsetSceneCollection<TSceneKey> scenes = new OffsetSceneCollection<TSceneKey>();

        private readonly int JoinDistance;
        private readonly int JoinDistanceSquared;

        private readonly int SceneRadius;
        private readonly int SceneRadiusSquared;

        private readonly int MaxScenes;
        private TSceneKey source = default;
        public IOffsetHandler<TSceneKey> handler { get; private set; }

        // Passing the base values as parameters with default values gives you the 
        // exact same out-of-the-box behavior, but allows for injection later if needed.
        public OffsetProcessor(IOffsetHandler<TSceneKey> handler, int JoinDistance = 5000, int MaxScenes = 200, int Hysteresis = 1000)
        {
            this.JoinDistance = JoinDistance;
            this.JoinDistanceSquared = JoinDistance * JoinDistance;

            this.SceneRadius = JoinDistance + Hysteresis;
            this.SceneRadiusSquared = SceneRadius * SceneRadius;

            this.MaxScenes = MaxScenes;

            this.handler = handler;

            this.grid = new HashGrid(JoinDistance, 20000);
        }
        /// <summary>
        /// Gets the offset for the given scene.
        /// </summary>
        /// <param name="scene"></param>
        /// <returns></returns>
        public Vector3d GetSceneOffset(TSceneKey scene)
        {
            return scenes.GetOffset(scene);
        }
        /// <summary>
        /// Gets the number of views in the given scene.
        /// </summary>
        /// <param name="scene"></param>
        /// <returns></returns>
        public int GetSceneViewCount(TSceneKey scene)
        {
            return scenes.GetViewCount(scene);
        }

        /// <summary>
        /// Registers the given offset offsettable as a view.
        /// </summary>
        /// <param name="view"></param>
        public void RegisterView(IOffsetObject<TSceneKey> view)
        {
            if (!scenes.HasScene(view.GetSceneKey()))
                scenes.Register(view.GetSceneKey());

            if (scenes.Count < 1)
            {
                source = scenes.GetSceneAt(0).key;
            }

            scenes.AddView(view.GetSceneKey());
            views.Add(view);
        }

        /// <summary>
        /// Downgrades the given view to a transform
        /// </summary>
        /// <param name="offsettable"></param>
        public void UnregisterView(IOffsetObject<TSceneKey> offsettable)
        {
            scenes.RemoveView(offsettable.GetSceneKey());
            views_to_remove.Add(offsettable);
        }

        public float GetRadius(Vector3d center) => grid.GetNeighbourhoodRadius(center);

        public int RegisteredViewCount() => views.Count - views_to_remove.Count;
        public int ActualViewCount() => views.Count;

        private Vector3d[] view_positions = new Vector3d[8];
        private int[] view_scene_indexes = new int[8];
        private int[] union_counts = new int[8];
        private Vector3d[] union_sums = new Vector3d[8];
        private FastUnionFind union = new FastUnionFind(8);

        private HashGrid grid;
        private int[] rep_target_scene = new int[8];
        private (int rep, int count, int winnerIndex)[] scene_champions = new (int, int, int)[8];
        private Stopwatch stopwatch = new Stopwatch();
        public (TimeSpan, int)[] process_loop_times = new (TimeSpan, int)[14];
#if UNITY_EDITOR
        private string[] process_loops = {
        "clear grid & union",
        "prune views",
        "prune unused empty scenes",
        "populate caches",
        "add views to hash grid",
        "populate union-find",
        "calculate union sums",
        "aggregate data for each union",
        "select best union champ",
        "map champs to winner dict",
        "offset scenes past threshhold",
        "request scenes/transfers",
        "finalize offset updates",
        };
#endif

        public int subloop_count => _subloop_count();
        private int _subloop_count()
        {
#if UNITY_EDITOR
            return process_loops.Length;
#endif
#if !UNITY_EDITOR
    return 0;
#endif
        }

        // Tracks the current winning scene for a given root
        // Key: root | Value: (Winning Scene, Max Count, Representative View Index)
        Dictionary<int, SceneWinner> winners = new Dictionary<int, SceneWinner>();
        private void EnsureCapacity(int count)
        {
            if (view_positions.Length < count)
            {
                int newSize = Functions.GetNextPowerOfTwo(count);
                Array.Resize(ref view_positions, newSize);
                Array.Resize(ref view_scene_indexes, newSize);
                Array.Resize(ref union_counts, newSize);
                Array.Resize(ref union_sums, newSize);
                Array.Resize(ref rep_target_scene, newSize);
                Array.Resize(ref scene_champions, newSize);
            }
        }

        public (string, double) averageRuntime(int index)
        {
            double total_time = process_loop_times[index].Item1.TotalMilliseconds;
            double number_of_calls = process_loop_times[index].Item2;
            double average_runtime = total_time / number_of_calls;
            return (process_loops[index], average_runtime);
        }

        private void MarkTime(int index)
        {
            process_loop_times[index] = (process_loop_times[index].Item1 + stopwatch.Elapsed, process_loop_times[index].Item2 + 1);
            stopwatch.Restart();
        }

        public void Process()
        {
            stopwatch.Restart();
            union.Reset();
            grid.Clear();

#if UNITY_EDITOR
            MarkTime(0); // "clear grid & union"
#endif
            int remove_count = 0;

            // Prune views scheduled for removal
            for (int i = 0; i < views.Count; i++)
            {
                if (views_to_remove.Contains(views[i]))
                {
                    int lastIndex = views.Count - 1;
                    views[i] = views[lastIndex];
                    views_to_remove.Remove(views[i]);
                    remove_count++;
                    i--;
                    continue;
                }
            }

            views.RemoveRange(views.Count - remove_count, remove_count);
#if UNITY_EDITOR
            MarkTime(1); // "prune views"
#endif
            int view_count = views.Count;

            // Prune unused empty scenes
            if (scenes.Count > view_count * 2 && scenes.TryPopEmpty(out int empty_index))
            {
                scenes.UnregisterAt(empty_index);
                handler.Unload(scenes.GetSceneKeyAt(empty_index));
            }

            EnsureCapacity(view_count);

            // Initialize caches
            union.EnsureCapacity(view_count);
#if UNITY_EDITOR

            MarkTime(2); // "prune unused empty scenes"
#endif
            // Populate caches
            for (int i = 0; i < view_count; i++)
            {
                IOffsetObject<TSceneKey> view = views[i];
                view_scene_indexes[i] = scenes.GetIndexOf(view.GetSceneKey());

                Vector3d position = GetSceneOffset(scenes.GetSceneKeyAt(view_scene_indexes[i])) + view.GetEnginePosition();
                view_positions[i] = position;

                union_counts[i] = 0;
                union_sums[i] = Vector3d.zero;
                scene_champions[i] = (-1, -1, -1);
            }
#if UNITY_EDITOR

            MarkTime(3); // "populate caches"
#endif
            for (int i = 0; i < view_count; i++)
            {
                int rep = this.grid.AddToRepresentative(view_positions[i], i);

                if (rep != i)
                {
                    union.Union(rep, i);
                }
            }

#if UNITY_EDITOR
            MarkTime(4); // add views to hash grid
#endif
            // Populate union-find using hash grid

            for (int i = 0; i < view_count; i++)
            {
                int representative = this.grid.FindRepresentative(view_positions[i]);
                if (representative != -1 && representative != i)
                {
                    union.Union(representative, i);
                }
            }
#if UNITY_EDITOR
            MarkTime(5); //populate union-find
#endif
            // calculate union sums

            for (int i = 0; i < view_count; i++)
            {
                int rep = union.Find(i);
                union_counts[rep]++;
                union_sums[rep] += view_positions[i];
            }
#if UNITY_EDITOR
            MarkTime(6); //calculate union sums
#endif
            // Aggregate data for union_counts (how many members are in the union)
            // and union_sums (the total sum of positions in that union, used later to find the average)
            for (int i = 0; i < view_count; i++)
            {
                int rep = union.Find(i);
                union_counts[rep]++;
                union_sums[rep] += view_positions[i];
            }

            winners.Clear();
#if UNITY_EDITOR
            MarkTime(7); // "aggregate data for each union"
#endif

            // Select the best union champion for each scene
            // We could also do this by finding the scene that is closest to the average centroid of the given union.
            for (int i = 0; i < view_count; i++)
            {
                int rep = union.Find(i);
                int sceneIdx = view_scene_indexes[i];
                int count = union_counts[rep];

                if (scene_champions[sceneIdx].count < count) //TODO: Augment this with GetNeighbourhoodRadius(), 
                // we already know the centroid because we calculate union_sums in the previous loop.
                {
                    scene_champions[sceneIdx] = (rep, count, i);
                }
            }
#if UNITY_EDITOR
            MarkTime(8); // "select best union champ"
#endif
            // Map scene champions to winners dictionary
            for (int sceneIdx = 0; sceneIdx < scenes.Count; sceneIdx++)
            {
                var champ = scene_champions[sceneIdx];
                if (champ.rep != -1)
                {
                    winners[champ.rep] = new SceneWinner(sceneIdx, champ.count, champ.winnerIndex);
                }
            }

#if UNITY_EDITOR
            MarkTime(9); // "map champs to winner dict"
#endif

            // Offset scenes whose average offset exceeds the threshhold
            foreach (var kvp in winners)
            {
                int rep = kvp.Key;
                SceneWinner winner = kvp.Value;

                TSceneKey sceneKey = scenes.GetSceneKeyAt(winner.scene_index);
                Vector3d average = union_sums[rep] / (double)union_counts[rep];

                if ((average - scenes.GetOffsetAt(winner.scene_index)).squaredMagnitude > JoinDistanceSquared)
                {
                    scenes.Offset(sceneKey, average);
                }
            }
            Array.Fill(rep_target_scene, -1, 0, view_count);

#if UNITY_EDITOR
            MarkTime(10); // "offset scenes past threshhold"
#endif

            for (int i = 0; i < view_count; i++)
            {
                int rep = union.Find(i);

                // The view belongs to a union that won a scene
                if (winners.TryGetValue(rep, out SceneWinner winner))
                {
                    if (!view_scene_indexes[i].Equals(winner.scene_index))
                    {
                        Transfer(views[i], views[i].GetSceneKey(), scenes.GetSceneKeyAt(winner.scene_index));
                    }
                }
                // Stragglers / Unions that did not win a scene
                else
                {
                    Vector3d sceneOffset = scenes.GetOffsetAt(view_scene_indexes[i]);

                    if ((view_positions[i] - sceneOffset).squaredMagnitude > SceneRadiusSquared)
                    {
                        int targetSceneIdx = rep_target_scene[rep];

                        // If this union hasn't requested a scene yet this frame, request one for the whole group
                        if (targetSceneIdx == -1)
                        {
                            Vector3d unionAvg = union_sums[rep] / (double)union_counts[rep];
                            if (RequestScene(source, unionAvg, out int found))
                            {
                                targetSceneIdx = rep_target_scene[rep] = found;
                            }
                        }

                        if (targetSceneIdx != -1)
                        {
                            Transfer(views[i], views[i].GetSceneKey(), scenes.GetSceneAt(targetSceneIdx).key);
                        }
                    }
                }
            }
#if UNITY_EDITOR
            MarkTime(11); // "request scenes/transfers"
#endif
            // Finalize scene transform updates
            for (int i = 0; i < scenes.Count; i++)
            {
                handler.UpdateOffset(scenes.GetSceneAt(i));
            }
#if UNITY_EDITOR
            MarkTime(12); // "finalize offset updates"
#endif
        }

        /// <summary>
        /// Transfers the given offsettable to the given scene.
        /// </summary>
        /// <param name="offsettable"></param>
        /// <param name="handler"></param>
        private void Transfer(IOffsetObject<TSceneKey> offsettable, TSceneKey from, TSceneKey to)
        {
            if (from.Equals(to)) //why is this so defensive? this should throw an exception because this should not happen
                return;

            scenes.RemoveView(offsettable.GetSceneKey());

            handler.TransferTo(offsettable, from, to);

            scenes.AddView(to);
        }

        /// <summary>
        /// Fetch a scene from the empty scenes and set its position.
        /// </summary>
        /// <param name="offsettable"></param>
        /// <param name="offset"></param>
        private bool RequestScene(TSceneKey source, Vector3d offset, out int found_scene, Action<TSceneKey> onSceneReady = null)
        {
            if (scenes.TryPopEmpty(out int empty_index))
            {
                OffsetScene<TSceneKey> empty_scene = scenes.OffsetAt(empty_index, offset);
                handler.UpdateOffset(empty_scene);
                found_scene = empty_index;
                return true;
            }
            else
            {
                found_scene = -1;
                if (scenes.Count <= MaxScenes)
                {
                    handler.Clone(source, scene =>
                    {
                        scenes.Register(scene);

                        int index = scenes.GetIndexOf(scene);

                        OffsetScene<TSceneKey> empty_scene = scenes.OffsetAt(index, offset);
                        handler.UpdateOffset(empty_scene);

                        onSceneReady?.Invoke(scene);
                    });
                }
                else if (scenes.Count > Functions.GetNextPowerOfTwo(scenes.Capacity))
                {
                    throw new Exception($"Exceeded maximum number of active Offset Scenes! Limit: {MaxScenes} Load Factor: {scenes.Count}:{scenes.Capacity} Hard limit: {Functions.GetNextPowerOfTwo(scenes.Capacity)}");
                }

                return false;
            }
        }
        /// <summary>
        /// Is the given scene tracked by this offset server?
        /// </summary>
        /// <param name="scene"></param>
        /// <returns></returns>
        public bool HasScene(TSceneKey scene)
        {
            return scenes.HasScene(scene);
        }
        public bool TryTeleportTo(IOffsetObject<TSceneKey> offsetObject, Vector3d real_position)
        {
            if (!HasScene(offsetObject.GetSceneKey()))
                return false;
                
            TSceneKey origin = offsetObject.GetSceneKey();

            Vector3d origin_offset = scenes.HasScene(origin) ? scenes.GetOffset(origin) : Vector3d.zero; //teleports from zero-offset if teleporting from an unknown scene

            TSceneKey destination_scene = GetNearbyScene(real_position);

            bool request = scenes.HasScene(destination_scene);

            if (request == false)
            {
                request = RequestScene(source, real_position, out int found, target =>
                    {
                        // this only runs if we had to request a new scene and load it
                        Transfer(offsetObject, origin, target);
                        Vector3d target_offset = scenes.GetOffset(target);
                        offsetObject.SetEnginePosition(real_position - target_offset);
                        handler.UpdateOffset(scenes.GetScene(target));
                    });
                if (request)
                    destination_scene = scenes.GetSceneKeyAt(found);
            }
            if (request)
            {
                //this runs if RequestScene immediately finds an empty scene
                Transfer(offsetObject, origin, destination_scene);
                offsetObject.SetEnginePosition(real_position - origin_offset); // Updates the position to match the original offset of the scene
                handler.UpdateOffset(scenes.GetScene(destination_scene)); // Offsets the scene
            }
            return true;
        }
        /// <summary>
        /// Gets a scene near to the given position, based off the position of the scene's representative. If nothing was found, returns <code>TSceneKey.default</code>.
        /// </summary>
        /// <param name="position"></param>
        /// <returns></returns>
        public TSceneKey GetNearbyScene(Vector3d position)
        {
            int representative = grid.FindRepresentative(position);
            if (representative != -1)
            {
                return views[representative].GetSceneKey();
            }
            return default;
        }
        private struct ScenedUnion : IComparable<ScenedUnion>
        {
            public int scene_index;
            public int representative;

            public int CompareTo(ScenedUnion other)
            {
                // Default generic comparers are safe and optimized here
                int cmp = System.Collections.Generic.Comparer<int>.Default.Compare(scene_index, other.scene_index);
                if (cmp == 0)
                {
                    cmp = representative.CompareTo(other.representative);
                }
                return cmp;
            }
        }
    }
    public struct SceneWinner : IComparable<SceneWinner>, IEquatable<SceneWinner>
    {
        public int scene_index;
        public int count;
        public int winner_index;

        public SceneWinner(int scene_index, int count, int winner_index)
        {
            this.scene_index = scene_index;
            this.count = count;
            this.winner_index = winner_index;
        }

        public int CompareTo(SceneWinner other)
        {
            // Primary sort: Scene Index
            int cmp = scene_index.CompareTo(other.scene_index);
            if (cmp != 0) return cmp;

            // Secondary sort: Count 
            // (Note: To sort by highest count first, swap to: other.count.CompareTo(count))
            cmp = count.CompareTo(other.count);
            if (cmp != 0) return cmp;

            // Tertiary sort: Winner Index
            return winner_index.CompareTo(other.winner_index);
        }
        public bool Equals(SceneWinner other)
        {
            return scene_index == other.scene_index &&
                   count == other.count &&
                   winner_index == other.winner_index;
        }
        public override bool Equals(object obj)
        {
            return obj is SceneWinner other && Equals(other);
        }
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + scene_index;
                hash = hash * 31 + count;
                hash = hash * 31 + winner_index;
                return hash;
            }
        }

        public static bool operator ==(SceneWinner left, SceneWinner right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(SceneWinner left, SceneWinner right)
        {
            return !left.Equals(right);
        }
    }

}