using System.Collections.Generic;
using UnityEngine;

// 소리를 내는 Unity 의존 코드. GameAudioSystem이 소유한다.
// 효과음은 시작할 때 SoundSynth로 모두 합성해 AudioClip으로 만들어 둔다. 합성 목록에 없는 이름은 Resources/Audio/Effects의 WAV를 쓴다.
// 음악은 곡마다 AudioSource를 하나씩 두고, 바꿀 때 이전 곡은 멈춘 자리를 기억했다가 다시 그 자리부터 튼다(프로토타입과 같음).
public sealed class GameAudioHelper
{
    private const string CastlePath = "Audio/castle";
    private const string BattlePath = "Audio/battle";
    private const string EffectPath = "Audio/Effects/";
    // 프로토타입 음악 전환 시간(초)
    private const float FadeIn = 0.12f;
    private const float FadeOut = 0.07f;

    private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private GameObject _root;
    private AudioSource _effects;
    private AudioSource _castle;
    private AudioSource _battle;
    private AudioSource _wheels;
    private AudioListener _listener;
    private float _wheelPitch = 0.5f;

    public void Initialize()
    {
        _root = new GameObject("GameAudio");
        Object.DontDestroyOnLoad(_root);

        _effects = _root.AddComponent<AudioSource>();
        _effects.playOnAwake = false;

        _castle = CreateMusic(CastlePath);
        _battle = CreateMusic(BattlePath);

        _wheels = _root.AddComponent<AudioSource>();
        _wheels.playOnAwake = false;
        _wheels.loop = true;
        _wheels.volume = 0f;
        float[] wheel = SoundSynth.RenderWheels();
        AudioClip wheelClip = AudioClip.Create("cartWheels", wheel.Length, 1, SoundSynth.WheelRate, false);
        wheelClip.SetData(wheel, 0);
        _wheels.clip = wheelClip;

        for (int i = 0; i < SoundSynth.All.Length; i++) CreateClip(SoundSynth.All[i]);

        EnsureListener();
    }

    private AudioSource CreateMusic(string path)
    {
        AudioSource source = _root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
        source.clip = Resources.Load<AudioClip>(path);
        if (source.clip == null) Debug.LogError("Resources/" + path + " 음악을 찾을 수 없습니다.");
        return source;
    }

    private AudioClip CreateClip(string name)
    {
        float[] data = SoundSynth.Render(name);
        AudioClip clip = AudioClip.Create(name, data.Length / 2, 2, SoundSynth.SampleRate, false);
        clip.SetData(data, 0);
        _clips[name] = clip;
        return clip;
    }

    // 합성하지 않는 효과음은 기획 패키지가 준 WAV(Resources/Audio/Effects/이름)를 쓴다.
    private AudioClip LoadEffect(string name)
    {
        if (System.Array.IndexOf(SoundSynth.All, name) >= 0) return null;

        AudioClip clip = Resources.Load<AudioClip>(EffectPath + name);
        if (clip != null) _clips[name] = clip;
        return clip;
    }

    // 씬에 AudioListener가 없을 때만 자기 것을 켠다. 씬 카메라에 있으면 끈다(리스너가 두 개면 경고가 난다).
    public void EnsureListener()
    {
        if (_root == null) return;

        if (_listener == null) _listener = _root.AddComponent<AudioListener>();

        bool sceneHasListener = false;
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != _listener && listeners[i].enabled) sceneHasListener = true;
        }

        _listener.enabled = !sceneHasListener;
    }

    public void Play(string name)
    {
        if (_effects == null) return;

        if (!_clips.TryGetValue(name, out AudioClip clip)) clip = LoadEffect(name) ?? CreateClip(name);
        if (clip != null) _effects.PlayOneShot(clip);
    }

    public void Tick(float deltaTime, MusicTrack track, float volume, float wheels)
    {
        if (_root == null) return;

        FadeMusic(_castle, track == MusicTrack.Castle ? volume : 0f, deltaTime);
        FadeMusic(_battle, track == MusicTrack.Battle ? volume : 0f, deltaTime);
        TickWheels(deltaTime, wheels);
    }

    private static void FadeMusic(AudioSource source, float target, float deltaTime)
    {
        if (source.clip == null) return;

        if (target > 0f && !source.isPlaying)
        {
            // 멈춘 곡은 멈춘 자리부터 다시 튼다.
            if (source.time > 0f) source.UnPause();
            else source.Play();
        }

        // 프로토타입 음량(최대 0.215)을 FadeIn 동안 올리고 FadeOut 동안 내린다.
        float rate = 0.25f / (target > source.volume ? FadeIn : FadeOut);
        source.volume = Mathf.MoveTowards(source.volume, target, rate * deltaTime);
        if (target <= 0f && source.volume <= 0f && source.isPlaying) source.Pause();
    }

    // 프로토타입 cartWheels: 재생 속도 0.5 + 1.13 × 속도, 크기 (0.16 + 0.29 × 속도) × master. 시간 상수 0.16초, 0.19초로 따라간다.
    private void TickWheels(float deltaTime, float speed)
    {
        bool running = speed > 0.01f;
        float targetVolume = running ? (0.16f + 0.29f * speed) * SoundSynth.Master : 0f;
        float volumeTime = running ? 0.19f : 0.05f;
        _wheels.volume += (targetVolume - _wheels.volume) * (1f - Mathf.Exp(-deltaTime / volumeTime));

        if (running)
        {
            _wheelPitch += (0.50f + 1.13f * speed - _wheelPitch) * (1f - Mathf.Exp(-deltaTime / 0.16f));
            _wheels.pitch = _wheelPitch;
            if (!_wheels.isPlaying) _wheels.Play();
        }
        else if (_wheels.isPlaying && _wheels.volume < 0.002f)
        {
            _wheels.Stop();
        }
    }

    public void Shutdown()
    {
        foreach (AudioClip clip in _clips.Values)
        {
            if (clip != null) Object.Destroy(clip);
        }

        _clips.Clear();
        if (_wheels != null && _wheels.clip != null) Object.Destroy(_wheels.clip);
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _effects = null;
        _castle = null;
        _battle = null;
        _wheels = null;
        _listener = null;
    }
}
