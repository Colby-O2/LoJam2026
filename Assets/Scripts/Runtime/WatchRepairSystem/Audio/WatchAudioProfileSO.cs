using UnityEngine;

namespace Horology
{
    [CreateAssetMenu(fileName = "WatchAudioProfile", menuName = "Watch Sim/Watch Audio Profile")]
    public class WatchAudioProfileSO : ScriptableObject
    {
        [Header("Mixer")]
        [SerializeField, Range(0.0f, 1.0f)] private float _masterVolume = 0.8f;
        [SerializeField, Range(0.0f, 1.0f)] private float _tickVolume = 0.55f;
        [SerializeField, Range(0.0f, 1.0f)] private float _interactionVolume = 0.75f;
        [SerializeField, Range(0.0f, 1.0f)] private float _whirVolume = 0.65f;
        [SerializeField, Range(0.0f, 1.0f)] private float _windingVolume = 0.7f;
        [SerializeField, Range(0.0f, 1.0f)] private float _spatialBlend = 0.0f;

        [Header("Procedural Tick-Tock Synthesis")]
        [SerializeField] private float _tickBaseFreq = 3400.0f;
        [SerializeField] private float _tockBaseFreq = 2950.0f;
        [SerializeField] private float _tickDecayRate = 110.0f;
        [SerializeField] private float _pitchJitter = 0.025f;

        [Header("Unwind Whir Tuning")]
        [SerializeField] private float _whirMinBarrelSpeed = 0.35f;
        [SerializeField] private float _whirMaxBarrelSpeed = 12.0f;
        [SerializeField] private float _whirMinPitch = 0.65f;
        [SerializeField] private float _whirMaxPitch = 2.35f;

        [Header("Optional Pre-Recorded SFX Overrides (Leave Empty for Procedural)")]
        [SerializeField] private AudioClip[] _tickClips;
        [SerializeField] private AudioClip[] _tockClips;
        [SerializeField] private AudioClip[] _screwTurnClips;
        [SerializeField] private AudioClip[] _partRemoveClips;
        [SerializeField] private AudioClip[] _partInstallClips;
        [SerializeField] private AudioClip[] _blockedClips;
        [SerializeField] private AudioClip[] _debrisClips;
        [SerializeField] private AudioClip[] _windingClickClips;
        [SerializeField] private AudioClip _unwindWhirLoopClip;
        [SerializeField] private AudioClip[] _unwindStopClips;

        public float MasterVolume => _masterVolume;
        public float TickVolume => _tickVolume;
        public float InteractionVolume => _interactionVolume;
        public float WhirVolume => _whirVolume;
        public float WindingVolume => _windingVolume;
        public float SpatialBlend => _spatialBlend;

        public float TickBaseFreq => _tickBaseFreq;
        public float TockBaseFreq => _tockBaseFreq;
        public float TickDecayRate => _tickDecayRate;
        public float PitchJitter => _pitchJitter;

        public float WhirMinBarrelSpeed => _whirMinBarrelSpeed;
        public float WhirMaxBarrelSpeed => _whirMaxBarrelSpeed;
        public float WhirMinPitch => _whirMinPitch;
        public float WhirMaxPitch => _whirMaxPitch;

        public AudioClip[] TickClips => _tickClips;
        public AudioClip[] TockClips => _tockClips;
        public AudioClip[] ScrewTurnClips => _screwTurnClips;
        public AudioClip[] PartRemoveClips => _partRemoveClips;
        public AudioClip[] PartInstallClips => _partInstallClips;
        public AudioClip[] BlockedClips => _blockedClips;
        public AudioClip[] DebrisClips => _debrisClips;
        public AudioClip[] WindingClickClips => _windingClickClips;
        public AudioClip UnwindWhirLoopClip => _unwindWhirLoopClip;
        public AudioClip[] UnwindStopClips => _unwindStopClips;
    }
}