using UnityEngine;

namespace Horology
{
    public class WatchAudio : MonoBehaviour
    {
        [SerializeField] private WatchAudioProfileSO _profile;

        private readonly WatchProceduralAudio _procedural = new WatchProceduralAudio();

        private AudioSource _tickSource;
        private AudioSource _sfxSource;
        private AudioSource _whirSource;
        private AudioSource _alarmSource;

        private bool _nextIsTick = true;
        private float _smoothedWhirLevel;
        private bool _wasFreewheeling;

        public WatchAudioProfileSO Profile { get => _profile; set => Initialize(value); }

        private float MasterVolume => _profile != null ? _profile.MasterVolume : 0.8f;

        public void Initialize(WatchAudioProfileSO profile)
        {
            _profile = profile;
            EnsureAudioSources();
            StopLoopingSources();
            _procedural.Rebuild(_profile);
            AssignLoopingClips();
        }

        public void PlayTick(float impulse)
        {
            if (_tickSource == null) EnsureAudioSources();

            bool isTick = _nextIsTick;
            _nextIsTick = !_nextIsTick;

            AudioClip clip = PickClip(
                isTick ? _profile?.TickClips : _profile?.TockClips,
                isTick ? _procedural.Tick : _procedural.Tock
            );
            if (clip == null) return;

            float tickVol = _profile != null ? _profile.TickVolume : 0.55f;
            float jitter = _profile != null ? _profile.PitchJitter : 0.025f;
            float energy = Mathf.Clamp01(impulse / 18.0f);

            _tickSource.pitch = Mathf.Lerp(0.94f, 1.06f, energy) + Random.Range(-jitter, jitter);
            _tickSource.PlayOneShot(clip, MasterVolume * tickVol * Mathf.Lerp(0.35f, 1.0f, energy));
        }

        public void UpdateUnwindWhir(float barrelSpeed, float maxTrainSpeed, float remainingWind, float dt)
        {
            if (_whirSource == null) EnsureAudioSources();
            if (_whirSource.clip == null) AssignLoopingClips();

            float minBarrel = _profile != null ? _profile.WhirMinBarrelSpeed : 0.35f;
            float maxBarrel = _profile != null ? _profile.WhirMaxBarrelSpeed : 12.0f;
            float minPitch = _profile != null ? _profile.WhirMinPitch : 0.65f;
            float maxPitch = _profile != null ? _profile.WhirMaxPitch : 2.35f;

            float targetLevel = Mathf.Max(
                Mathf.InverseLerp(minBarrel, maxBarrel, barrelSpeed),
                Mathf.InverseLerp(18.0f, 160.0f, maxTrainSpeed)
            );

            float rate = targetLevel > _smoothedWhirLevel ? 14.0f : 9.0f;
            _smoothedWhirLevel = Mathf.Lerp(_smoothedWhirLevel, targetLevel, 1.0f - Mathf.Exp(-rate * dt));

            float whirVol = _profile != null ? _profile.WhirVolume : 0.65f;
            float finalVol = MasterVolume * whirVol * Mathf.Sqrt(_smoothedWhirLevel);

            if (finalVol > 0.005f)
            {
                if (!_whirSource.isPlaying) _whirSource.Play();
                _whirSource.volume = finalVol;
                _whirSource.pitch = Mathf.Lerp(minPitch, maxPitch, _smoothedWhirLevel);
            }
            else if (_whirSource.isPlaying)
            {
                _whirSource.volume = 0.0f;
                _whirSource.Stop();
            }

            bool isFreewheelingNow = targetLevel > 0.25f;
            if (_wasFreewheeling && !isFreewheelingNow && remainingWind <= 0.02f)
            {
                PlaySfx(PickClip(_profile?.UnwindStopClips, _procedural.UnwindStop), Random.Range(0.92f, 1.08f), 0.9f);
            }
            _wasFreewheeling = isFreewheelingNow;
        }

        public void SetAlarmRinging(bool ringing)
        {
            if (_alarmSource == null) EnsureAudioSources();
            if (_alarmSource.clip == null) _alarmSource.clip = _procedural.AlarmBell;

            if (ringing)
            {
                _alarmSource.volume = MasterVolume * 0.55f;
                if (!_alarmSource.isPlaying) _alarmSource.Play();
            }
            else if (_alarmSource.isPlaying)
            {
                _alarmSource.volume = 0.0f;
                _alarmSource.Stop();
            }
        }

        public void PlayPartRemoved(WatchPartKind kind)
        {
            bool isThreaded = kind == WatchPartKind.Screw || kind == WatchPartKind.HandCap;
            AudioClip clip = isThreaded
                ? PickClip(_profile?.ScrewTurnClips, _procedural.Screw)
                : PickClip(_profile?.PartRemoveClips, _procedural.Remove);

            PlaySfx(clip, isThreaded ? 1.08f : GetPitchForKind(kind, isInstall: false));
        }

        public void PlayPartInstalled(WatchPartKind kind)
        {
            bool isThreaded = kind == WatchPartKind.Screw || kind == WatchPartKind.HandCap;
            AudioClip clip = isThreaded
                ? PickClip(_profile?.ScrewTurnClips, _procedural.Screw)
                : PickClip(_profile?.PartInstallClips, _procedural.Install);

            PlaySfx(clip, isThreaded ? 0.94f : GetPitchForKind(kind, isInstall: true));
        }

        public void PlayPartBlocked()
        {
            PlaySfx(PickClip(_profile?.BlockedClips, _procedural.Blocked), Random.Range(0.95f, 1.05f), 0.75f);
        }

        public void PlayDebrisSpawn()
        {
            PlaySfx(PickClip(_profile?.DebrisClips, _procedural.Debris), Random.Range(0.90f, 1.15f), 0.7f);
        }

        public void PlayWindingClick(float fillRatio)
        {
            if (_sfxSource == null) EnsureAudioSources();
            AudioClip clip = PickClip(_profile?.WindingClickClips, _procedural.WindClick);
            if (clip == null) return;

            float windVol = _profile != null ? _profile.WindingVolume : 0.7f;
            _sfxSource.pitch = Mathf.Lerp(0.92f, 1.22f, Mathf.Clamp01(fillRatio)) + Random.Range(-0.02f, 0.02f);
            _sfxSource.PlayOneShot(clip, MasterVolume * windVol);
        }

        public void PlayPusherClick(bool isReset = false)
        {
            PlaySfx(PickClip(_profile?.WindingClickClips, _procedural.WindClick), isReset ? 0.78f : 1.18f, 0.95f);
        }

        public void PlayCrownDetent(bool pulledOut)
        {
            PlaySfx(PickClip(_profile?.PartInstallClips, _procedural.Install), pulledOut ? 1.22f : 0.88f, 0.85f);
        }

        public void PlayTimeSetClick()
        {
            PlaySfx(PickClip(_profile?.WindingClickClips, _procedural.WindClick), Random.Range(1.30f, 1.42f), 0.45f);
        }

        private void Awake()
        {
            EnsureAudioSources();
            if (!_procedural.IsBuilt)
            {
                _procedural.Rebuild(_profile);
                AssignLoopingClips();
            }
        }

        private void OnDestroy()
        {
            StopLoopingSources();
            _procedural.Dispose();
        }

        private void EnsureAudioSources()
        {
            float blend = _profile != null ? _profile.SpatialBlend : 0.0f;
            EnsureSource(ref _tickSource, loop: false, blend);
            EnsureSource(ref _sfxSource, loop: false, blend);
            EnsureSource(ref _whirSource, loop: true, blend);
            EnsureSource(ref _alarmSource, loop: true, blend);
        }

        private void EnsureSource(ref AudioSource source, bool loop, float spatialBlend)
        {
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = loop;
                if (loop) source.volume = 0.0f;
            }
            source.spatialBlend = spatialBlend;
        }

        private void AssignLoopingClips()
        {
            if (_whirSource != null)
            {
                AudioClip whirClip = (_profile != null && _profile.UnwindWhirLoopClip != null)
                    ? _profile.UnwindWhirLoopClip
                    : _procedural.WhirLoop;
                if (_whirSource.clip != whirClip) _whirSource.clip = whirClip;
            }

            if (_alarmSource != null)
            {
                _alarmSource.clip = _procedural.AlarmBell;
            }
        }

        private void StopLoopingSources()
        {
            if (_whirSource != null && _whirSource.isPlaying) _whirSource.Stop();
            if (_alarmSource != null && _alarmSource.isPlaying) _alarmSource.Stop();
        }

        private void PlaySfx(AudioClip clip, float pitch, float volumeScale = 1.0f)
        {
            if (clip == null) return;
            if (_sfxSource == null) EnsureAudioSources();

            float sfxVol = _profile != null ? _profile.InteractionVolume : 0.75f;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, MasterVolume * sfxVol * volumeScale);
        }

        private static float GetPitchForKind(WatchPartKind kind, bool isInstall)
        {
            float basePitch = kind switch
            {
                WatchPartKind.Dial => 0.82f,
                WatchPartKind.SectorPlate => 0.90f,
                WatchPartKind.Hand => 1.25f,
                WatchPartKind.PalletFork => 1.30f,
                WatchPartKind.BalanceWheel => 1.05f,
                _ => 1.00f
            };

            return basePitch * (isInstall ? 1.04f : 0.96f) + Random.Range(-0.03f, 0.03f);
        }

        private static AudioClip PickClip(AudioClip[] overrides, AudioClip fallback)
        {
            if (overrides != null && overrides.Length > 0)
            {
                AudioClip chosen = overrides[Random.Range(0, overrides.Length)];
                if (chosen != null) return chosen;
            }
            return fallback;
        }
    }
}