// 배경 음악 곡. 파일은 Assets/Resources/Audio에 있다(MintoDog, CC0).
public enum MusicTrack
{
    None,
    // 「Castle Stage」 방과 연출
    Castle,
    // 「8bit Action Boss Battle」 보스
    Battle
}

// 배경 음악과 효과음을 관리한다. Unity 의존 코드는 GameAudioHelper에 있다.
// 효과음은 SoundSynth가 프로토타입과 같은 방식으로 합성한 소리다. 이름은 SoundId 참고
// 음량은 프로토타입 값이다: 효과음 master 0.55, 음악 Castle 0.165, Battle 0.215
public sealed class GameAudioSystem
{
    public const float CastleVolume = 0.165f;
    public const float BattleVolume = 0.215f;

    public bool IsInitialized;
    public bool Muted;
    public GameAudioHelper Speaker;
    public MusicTrack Track;
    private float _duck;

    private float _wheels;

    public void Initialize()
    {
        if (IsInitialized) return;

        Speaker = new GameAudioHelper();
        Speaker.Initialize();
        IsInitialized = true;
    }

    // 씬이 바뀌면 AudioListener가 하나 있는지 확인한다.
    public void BindScene()
    {
        if (!IsInitialized) return;

        Speaker.EnsureListener();
    }

    public void Play(string sound)
    {
        if (!IsInitialized || Muted || string.IsNullOrEmpty(sound)) return;

        Speaker.Play(sound);
    }

    public void PlayMusic(MusicTrack track)
    {
        if (!IsInitialized) return;

        Track = track;
    }

    // 광차 바퀴 소리. 0이면 멈춘다. 1이 최고 속도
    // 음악을 time초 동안 낮춘다(유령 섞기 같은 긴장 구간).
    public void Duck(float time)
    {
        if (time > _duck) _duck = time;
    }

    public void SetWheels(float speed)
    {
        _wheels = speed < 0f ? 0f : speed;
    }

    public void ToggleMute()
    {
        Muted = !Muted;
    }

    // Main이 매 프레임 Flow 다음에 호출한다. 음악 전환과 바퀴 소리를 부드럽게 바꾼다.
    public void Tick(float deltaTime)
    {
        if (!IsInitialized) return;

        float volume = Track == MusicTrack.Battle ? BattleVolume : Track == MusicTrack.Castle ? CastleVolume : 0f;
        if (_duck > 0f)
        {
            _duck -= deltaTime;
            volume *= 0.35f;
        }

        // ESC 일시정지 중에는 음악과 바퀴 소리를 멈춘다(다시 열면 멈춘 자리부터).
        bool paused = Main.Instance.UI != null && Main.Instance.UI.IsMenuOpen;
        bool silent = Muted || paused;
        Speaker.Tick(deltaTime, silent ? MusicTrack.None : Track, volume, silent ? 0f : _wheels);
    }

    public void Stop()
    {
        _wheels = 0f;
        Track = MusicTrack.None;
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Speaker.Shutdown();
        Speaker = null;
        IsInitialized = false;
    }
}
