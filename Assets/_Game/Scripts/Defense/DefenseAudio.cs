using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    public class DefenseAudio : MonoBehaviour
    {
        public DefenseAudioConfig config;
        [SerializeField] private AudioClip sceneMusic;
        private const float DefenseFadeInSeconds = 0.25f;
        private AudioSource effects, music;
        private AudioClip shot, explosion, warning, miningTrack, defenseTrack;
        private float musicGain = 1f;
        private void Awake()
        {
            effects = gameObject.AddComponent<AudioSource>(); effects.playOnAwake = false; effects.volume = config.effectsVolume;
            music = gameObject.AddComponent<AudioSource>(); music.playOnAwake = false; music.volume = config.musicVolume; music.loop = true;
            shot = config.shot ? config.shot : Tone("shot", new[] { config.shotFrequency }, config.effectSeconds, false);
            explosion = config.explosion ? config.explosion : Tone("explosion", new[] { config.explosionFrequency }, config.effectSeconds, true);
            warning = config.warning ? config.warning : Tone("warning", new[] { config.warningFrequency }, config.effectSeconds, false);
            if (sceneMusic) return;
            if (config.playMiningMusic)
                miningTrack = config.miningMusic ? config.miningMusic : Tone("mining", config.miningNotes, config.musicSeconds, false);
            defenseTrack = config.defenseMusic ? config.defenseMusic : Tone("defense", config.defenseNotes, config.musicSeconds, false);
        }
        private void OnEnable()
        {
            GameEvents.PhaseChanged += Phase;
            GameEvents.WaveWarning += Warn;
            var initialTrack = sceneMusic ? sceneMusic : miningTrack;
            if (initialTrack)
            {
                music.clip = initialTrack;
                musicGain = 0f;
                ApplyMusicVolume();
                music.Play();
            }
        }
        private void OnDisable()
        {
            GameEvents.PhaseChanged -= Phase;
            GameEvents.WaveWarning -= Warn;
            music.Stop();
            AudioListener.pause = false;
        }

        private void Warn(int wave) => effects.PlayOneShot(warning);

        private void Update()
        {
            if (!music.isPlaying) return;
            float fadeSeconds = sceneMusic ? 2f : music.clip == defenseTrack ? DefenseFadeInSeconds : 1f;
            musicGain = Mathf.MoveTowards(musicGain, 1f, Time.unscaledDeltaTime / fadeSeconds);
            ApplyMusicVolume();
        }

        private void ApplyMusicVolume()
        {
            float baseVolume = !sceneMusic && music.clip == miningTrack ? config.miningMusicVolume : config.musicVolume;
            music.volume = musicGain * baseVolume * Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.music", 9) / 10f);
        }

        private void Phase(GamePhase phase)
        {
            if (sceneMusic) return;
            bool defending = phase == GamePhase.Defense;
            var nextTrack = defending ? defenseTrack : phase == GamePhase.Mining ? miningTrack : null;
            // Không phát lại từ đầu nếu bài nền của phase hiện tại đang chạy.
            if (nextTrack && music.clip == nextTrack && music.isPlaying) return;

            music.Stop();
            music.clip = nextTrack;
            if (!music.clip) return;

            if (defending && config.defenseMusic)
            {
                // Bắt đầu ở đoạn nhạc vào rõ, rồi lên âm nhẹ để tránh bật đột ngột giữa bài.
                int start = Mathf.RoundToInt(config.defenseMusicStartSeconds * music.clip.frequency);
                music.timeSamples = Mathf.Clamp(start, 0, music.clip.samples - 1);
            }

            musicGain = 0f;
            ApplyMusicVolume();
            music.Play();
        }
        public void Shot() => effects.PlayOneShot(shot);
        public void Explosion() => effects.PlayOneShot(explosion);
        private AudioClip Tone(string label, float[] notes, float seconds, bool noise)
        {
            const int rate = 22050;
            var data = new float[Mathf.Max(1, Mathf.RoundToInt(seconds * rate))];
            var random = new System.Random(1);
            for (int i = 0; i < data.Length; i++)
            {
                float progress = (float)i / data.Length;
                float noteProgress = progress * notes.Length % 1;
                float frequency = notes[Mathf.Min(notes.Length - 1, (int)(progress * notes.Length))];
                float envelope = Mathf.Min(1, noteProgress * 40) * (1 - noteProgress);
                data[i] = (noise ? (float)random.NextDouble() * 2 - 1 : Mathf.Sin(2 * Mathf.PI * frequency * i / rate)) * envelope;
            }
            var clip = AudioClip.Create(label, data.Length, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        private void OnDestroy()
        {
            foreach (var clip in new[] { shot, explosion, warning, miningTrack, defenseTrack })
                if (clip && !clip.Equals(config.shot) && !clip.Equals(config.explosion) && !clip.Equals(config.warning) && !clip.Equals(config.miningMusic) && !clip.Equals(config.defenseMusic)) Destroy(clip);
        }
    }
}
