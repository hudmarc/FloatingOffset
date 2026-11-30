using System;
using FloatingOffset.Runtime.Types;
using UnityEngine;

// ENGINE AGNOSTIC
namespace FloatingOffset.Runtime.Example
{
    /// <summary>
    /// Maintains a registry of OffsetViews on the server and on clients.
    /// </summary>
    public class OffsetViewRegistry<TSceneKey>
    {
        private bool logging;
        private LocalUniverseState<TSceneKey> localOffsetState;

        #region Network Server Only
        private OffsetProcessor<TSceneKey> server = null;
        #endregion

        public OffsetViewRegistry(LocalUniverseState<TSceneKey> state, bool logging = true)
        {
            this.logging = logging;
            this.localOffsetState = state;
            if (logging)
                UnityEngine.Debug.Log("(Server/Client) Instantiated OffsetViewRegistry");
        }

        public void RegisterServer(OffsetProcessor<TSceneKey> server)
        {
            this.server = server;
        }
        public void RegisterView(IOffsetObject<TSceneKey> view, Action<IOffsetObject<TSceneKey>> OnBeforeRegister, bool isOwner)
        {
            if (server != null)
            {
                OnBeforeRegister?.Invoke(view);
                server.RegisterView(view);
                if (logging)
                    Debug.Log($"Registered View {view.GetName()}");
            }
            else if (logging)
                Debug.LogWarning($"Skipped registering {view.GetName()} as server is not initialized on this instance");

            if (isOwner)
            {
                localOffsetState.TrySetMainView(view);
                if (logging)
                    Debug.Log($"{view.GetName()} is Main View on this instance");
            }
        }

        public void UnregisterView(IOffsetObject<TSceneKey> view)
        {
            if (server != null)
                server.UnregisterView(view);
        }
        public int CountRegisteredViews() => server.RegisteredViewCount();
        public int CountViews() => server.ActualViewCount();
    }
}
