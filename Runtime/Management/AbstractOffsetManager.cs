using System;
using FloatingOffset.Runtime.Types;
using UnityEngine;
using UnityEngine.SceneManagement;

// UNITY ONLY
namespace FloatingOffset.Runtime
{
    /// <summary>
    /// The offset manager bootstraps the OffsetProcessor. Disable it on network clients.
    /// </summary>
    public abstract class OffsetManager : MonoBehaviour
    {
        /// <summary>
        /// Manager singleton
        /// </summary>
        public static OffsetManager Manager { get; private set; }
        protected void RegisterManagerSingleton(OffsetManager manager) => OffsetManager.Manager = manager;

        /// <summary>
        /// Invoked on the server when the initial offset is sent. Invoked on clients when the initial offset is received.
        /// </summary>
        public Action OnInitialOffset;
        /// <summary>
        /// Invoked on the server client after the OffsetProcessor and all its dependencies have been correctly initialized.
        /// Passes "true" if the OffsetProcessor was created (i.e. on networked clients) or "false" if no OffsetProcessor was created.
        /// </summary>

        public Action<bool> OnOffsetProcessorStateChange;
        /// <summary>
        /// Set false to disable physics processing on stacked scenes.
        /// </summary>
        public bool updateScenePhysicsInternally = true;

        /// <summary>
        /// Is this Manager logging?
        /// </summary>
        /// <returns></returns>
        public abstract bool IsLogging();
        /// <summary>
        /// Is this Manager's server active? [Server Only]
        /// </summary>
        /// <returns></returns>
        public abstract bool IsServerActive();
        /// <summary>
        /// Is this Manager initialized? [Server/Client]
        /// </summary>
        /// <returns></returns>
        public abstract bool IsInitialized();
        /// <summary>
        /// Is the given scene registered on this Manager?
        /// </summary>
        /// <param name="scene"></param>
        /// <returns></returns>
        public abstract bool HasScene(Scene scene);
        /// <summary>
        /// Teleports the given View to the given position, in Vector3d space.
        /// </summary>
        /// <param name="view"></param>
        /// <param name="position"></param>
        public abstract void TeleportTo(OffsetView view, Vector3d position);
        /// <summary>
        /// Gets the local (to the current game instance) offset of the given scene. On network clients with a single localOffset, this returns the same offset for any scene queried.
        /// </summary>
        /// <param name="scene"></param>
        /// <returns></returns>
        public abstract Vector3d GetActualOffset(Scene scene);
        /// <summary>
        /// Registers the given view with the offset server.
        /// </summary>
        /// <param name="view"></param>
        public abstract void RegisterView(OffsetView view);
        /// <summary>
        /// Unregisters the given view with the offset server.
        /// </summary>
        /// <param name="view"></param>
        public abstract void UnregisterView(OffsetView view);
        /// <summary>
        /// Registers the given offsettable to the given scene.
        /// </summary>
        /// <param name="offsettable"></param>
        /// <param name="scene"></param>
        public abstract void RegisterKeyed(ISceneKeyedObject<Scene> offsettable, bool ignore = false);
        /// <summary>
        /// Unregisters the given offsettable from the given scene.
        /// </summary>
        /// <param name="offsettable"></param>
        /// <param name="scene"></param>
        public abstract void UnregisterKeyed(ISceneKeyedObject<Scene> offsettable);

        /// <summary>
        /// Counts how many offsettables are registered to this Manager.
        /// </summary>
        /// <returns></returns>
        public abstract int OffsettableCount();
        /// <summary>
        /// Counts how many Views are registered to this Manager, excluding views pending removal.
        /// </summary>
        /// <returns></returns>
        public abstract int CountRegisteredViews();
        /// <summary>
        /// Counts how many views are registered in total, including views pending removal.
        /// </summary>
        /// <returns></returns>
        public abstract int CountActualViews();
        /// <summary>
        /// Gets a scene near to the given position, based off the position of the scene's representative. If nothing was found, returns <code>TSceneKey.default</code>
        /// </summary>
        /// <param name="position"></param>
        /// <returns></returns>
        public abstract Scene GetCalculatedNearbyScene(Vector3d position);
        public abstract Scene GetLocalScene();
        public abstract float GetCalculatedSceneRadius(Scene scene);
        public abstract OffsetConfiguration GetOffsetConfiguration();
        public abstract Scene[] GetScenes();
        public abstract Vector3d GetCalculatedOffset(Scene scene);
    }
}
