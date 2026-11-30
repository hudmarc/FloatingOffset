using FloatingOffset.Runtime.Types;

// ENGINE AGNOSTIC
namespace FloatingOffset.Runtime
{
    public class LocalUniverseState<TSceneKey>
    {
        private IOffsetObject<TSceneKey> mainView = null;
        public Vector3d current_offset = Vector3d.zero;

        public LocalUniverseState() { }

        public IOffsetObject<TSceneKey> MainView => mainView;

        public void TrySetMainView(IOffsetObject<TSceneKey> view)
        {
            if (mainView == null)
            {
                if (view.IsPlayer())
                {
                    mainView = view;
                }
            }
        }
        public TSceneKey GetMainSceneKey() => mainView == null ? default : mainView.GetSceneKey();

        public bool IsMainView(IOffsetObject<TSceneKey> offsetObject) => offsetObject == mainView;
    }
}
