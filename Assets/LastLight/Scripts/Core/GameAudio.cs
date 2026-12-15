using UnityEngine;

namespace LastLight
{
    /// <summary>Procedurally synthesised sound effects and a simple looping melody (no audio files needed).</summary>
    public class GameAudio : MonoBehaviour
    {
        public enum Sfx { Click, Coin, Success, Error, Open, LevelUp, Build }

        private static GameAudio instance;
        private AudioSource sfxSource, musicSource;
        private AudioClip[] clips;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            instance = null;
        }

        public static void Create(Transform parent)
        {
            if (instance != null)
            {
                return;
            }

            GameObject go = new GameObject("GameAudio");
            go.transform.SetParent(parent, false);
            instance = go.AddComponent<GameAudio>();
            instance.Init();
        }

        private void Init()
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.volume = 0.18f;

            clips = new AudioClip[7];
            clips[(int)Sfx.Click] = Tone("click", new[] { 660f }, 0.05f);
            clips[(int)Sfx.Coin] = Tone("coin", new[] { 988f, 1319f }, 0.09f);
            clips[(int)Sfx.Success] = Tone("success", new[] { 523f, 659f, 784f }, 0.09f);
            clips[(int)Sfx.Error] = Tone("error", new[] { 220f, 174f }, 0.12f);
            clips[(int)Sfx.Open] = Tone("open", new[] { 440f, 554f }, 0.05f);
            clips[(int)Sfx.LevelUp] = Tone("levelup", new[] { 523f, 659f, 784f, 1047f }, 0.13f);
            clips[(int)Sfx.Build] = Tone("build", new[] { 196f, 262f }, 0.08f);

            float[] melody = { 262, 330, 392, 330, 294, 349, 440, 349, 262, 330, 392, 523, 494, 392, 330, 294 };
            musicSource.clip = Tone("music", melody, 0.42f, 0.5f);
            ApplySettings();
        }

        private static AudioClip Tone(string name, float[] freqs, float noteSeconds, float amplitude = 0.35f)
        {
            const int rate = 22050;
            int perNote = Mathf.RoundToInt(rate * noteSeconds);
            float[] samples = new float[perNote * freqs.Length];
            for (int freqIndex = 0; freqIndex < freqs.Length; freqIndex++)
            {
                for (int index = 0; index < perNote; index++)
                {
                    float time = index / (float)rate;
                    float env = Mathf.Clamp01(1f - index / (float)perNote);
                    env *= Mathf.Clamp01(index / 200f);
                    samples[freqIndex * perNote + index] = Mathf.Sin(2f * Mathf.PI * freqs[freqIndex] * time) * env * amplitude;
                }
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public static void Play(Sfx sfx)
        {
            if (instance == null || GameState.Data == null || !GameState.Data.sfxOn)
            {
                return;
            }

            instance.sfxSource.PlayOneShot(instance.clips[(int)sfx], 0.6f);
        }

        public static void ApplySettings()
        {
            if (instance == null || GameState.Data == null)
            {
                return;
            }

            if (GameState.Data.musicOn && !instance.musicSource.isPlaying)
            {
                instance.musicSource.Play();
            }
            else if (!GameState.Data.musicOn && instance.musicSource.isPlaying)
            {
                instance.musicSource.Pause();
            }
        }
    }
}
