using UnityEngine;

namespace Horology
{
    public class NewMonoBehaviourScript : MonoBehaviour
    {
        [SerializeField] private WatchConfigSO _cfg;
        [SerializeField] private WatchAudioProfileSO _audioCfg;

        private WatchController _watchController;

        private void Awake()
        {
            if (_watchController != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_watchController.gameObject);
                }
                else
                {
                    DestroyImmediate(_watchController.gameObject);
                }
            }

            _watchController = WatchBuilder.BuildWatch(
                _cfg,
                transform,
                _audioCfg
            ).GetComponent<WatchController>();
        }
    }
}
