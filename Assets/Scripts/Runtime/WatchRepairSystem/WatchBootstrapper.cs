using UnityEngine;

namespace Horology
{
    public class WatchBootstrapper : MonoBehaviour
    {
        [SerializeField] private WatchConfigSO _watchConfig;
        [SerializeField] private WatchAudioProfileSO _audioProfile;
        [SerializeField] private WatchWorkbench _workbench;
        [SerializeField] private WatchType _fallbackType = WatchType.Stopwatch;
        [SerializeField] private uint _fallbackSeed = 46;

        public WatchController ActiveWatch => _workbench != null ? _workbench.ActiveWatch : null;

        private void Start()
        {
            if (_workbench == null)
            {
                GameObject wbObj = new GameObject("WatchWorkbench");
                wbObj.transform.SetParent(transform, false);
                _workbench = wbObj.AddComponent<WatchWorkbench>();
            }

            WatchConfigSO cfg = _watchConfig;
            if (cfg == null)
            {
                cfg = WatchConfigSO.CreateRuntimePreset(_fallbackType, _fallbackSeed);
                cfg.StartWithPanelsInstalled = true;
                cfg.IntermediateWheels = 4;
                cfg.PillarCount = 4;
            }

            _workbench.SpawnAndMountWatch(cfg, _audioProfile);
        }
    }
}