using UnityEngine;

namespace Horology
{
    public class WatchBootstrapper : MonoBehaviour
    {
        [SerializeField] private WatchConfigSO _watchConfig;
        [SerializeField] private WatchAudioProfileSO _audioProfile;
        [SerializeField] private WatchTooltipCatalogSO _tooltipCatalog;
        [SerializeField] private WatchToolCatalogSO _toolCatalog;
        [SerializeField] private WatchWorkbench _workbench;
        [SerializeField] private WatchType _fallbackType = WatchType.Stopwatch;
        [SerializeField] private uint _fallbackSeed = 46;

        private GameObject _spawnedWatch;

        public GameObject SpawnedWatch => _spawnedWatch;

        private void Start()
        {
            WatchConfigSO cfg = _watchConfig;
            if (cfg == null)
            {
                cfg = WatchConfigSO.CreateRuntimePreset(_fallbackType, _fallbackSeed);
                cfg.StartWithPanelsInstalled = true;
                cfg.IntermediateWheels = 4;
                cfg.PillarCount = 4;
            }

            _spawnedWatch = WatchBuilder.BuildWatch(cfg, transform, _audioProfile, _tooltipCatalog, _toolCatalog, _workbench);
        }
    }
}