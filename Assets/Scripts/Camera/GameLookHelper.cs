using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 방별 화면 후처리(URP Volume). 값은 2026-12-12 피드백(과함)으로 절반 가까이 낮춤. GameCameraHelper가 소유한다(Unity 의존).
// 코드로 만든 전역 Volume(우선순위 10)이 씬의 기본 볼륨(SampleSceneProfile) 위에 덮인다.
// - 톤 매핑 ACES, Bloom(발광 머티리얼이 번짐), 색 보정(방별 색 필터·대비·채도), 스플릿 토닝(그늘·밝은 곳 색), 비네트
// - 방 분위기는 하늘 이름(sky_mine, sky_forge, sky_prison)을 따른다. 바뀌면 0.6초에 걸쳐 옮겨 간다.
// - 결계(boss)는 비네트를 보라로 진하게, 위험(danger 0~1: 광차 체력 1, 남은 시간 10초 이하)은 붉게 맥박친다.
public sealed class GameLookHelper
{
    private struct Look
    {
        public Color Filter;
        public float Exposure;
        public float Contrast;
        public float Saturation;
        public Color Shadows;
        public Color Highlights;
        public float Balance;
        public Color Vignette;
        public float VignetteAmount;
        public Color BloomTint;
        public float BloomAmount;
    }

    // 광산: 자수정 보라 그늘, 따뜻한 등불 빛
    private static readonly Look Mine = new Look
    {
        Filter = new Color(0.98f, 0.965f, 1f), Exposure = 0.2f, Contrast = 7f, Saturation = 6f,
        Shadows = new Color(0.46f, 0.41f, 0.56f), Highlights = new Color(0.61f, 0.56f, 0.5f), Balance = -15f,
        Vignette = new Color(0.06f, 0.01f, 0.1f), VignetteAmount = 0.2f, BloomTint = new Color(0.9f, 0.8f, 1f), BloomAmount = 0.5f
    };

    // 대장간: 남색 그늘, 주황 불빛
    private static readonly Look Forge = new Look
    {
        Filter = new Color(1f, 0.975f, 0.95f), Exposure = 0.2f, Contrast = 8f, Saturation = 7f,
        Shadows = new Color(0.41f, 0.41f, 0.54f), Highlights = new Color(0.64f, 0.55f, 0.46f), Balance = -10f,
        Vignette = new Color(0.12f, 0.03f, 0f), VignetteAmount = 0.2f, BloomTint = new Color(1f, 0.78f, 0.55f), BloomAmount = 0.6f
    };

    // 지하 감옥: 차가운 청회색, 달빛
    private static readonly Look Prison = new Look
    {
        Filter = new Color(0.96f, 0.98f, 1f), Exposure = 0.2f, Contrast = 6f, Saturation = -2f,
        Shadows = new Color(0.43f, 0.47f, 0.55f), Highlights = new Color(0.53f, 0.55f, 0.59f), Balance = -5f,
        Vignette = new Color(0.01f, 0.04f, 0.09f), VignetteAmount = 0.22f, BloomTint = new Color(0.8f, 0.9f, 1f), BloomAmount = 0.45f
    };

    // 그 밖(하늘 없음 등)
    private static readonly Look Neutral = new Look
    {
        Filter = Color.white, Exposure = 0.2f, Contrast = 5f, Saturation = 4f,
        Shadows = new Color(0.5f, 0.5f, 0.5f), Highlights = new Color(0.5f, 0.5f, 0.5f), Balance = 0f,
        Vignette = Color.black, VignetteAmount = 0.15f, BloomTint = Color.white, BloomAmount = 0.45f
    };

    private static readonly Color BossVignette = new Color(0.22f, 0.04f, 0.32f);
    private static readonly Color DangerVignette = new Color(0.55f, 0f, 0.04f);
    private const float BlendTime = 0.6f;

    private GameObject _root;
    private VolumeProfile _profile;
    private ColorAdjustments _color;
    private SplitToning _split;
    private Vignette _vignette;
    private Bloom _bloom;

    private Look _from = Neutral;
    private Look _to = Neutral;
    private float _blend = 1f;
    private float _boss;
    private float _bossTarget;
    private float _danger;
    private float _dangerTarget;
    private float _clock;

    public void Initialize()
    {
        _root = new GameObject("GameLook");
        Object.DontDestroyOnLoad(_root);
        Volume volume = _root.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;

        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _profile.name = "GameLookProfile";
        volume.sharedProfile = _profile;

        Tonemapping tonemapping = _profile.Add<Tonemapping>(false);
        tonemapping.mode.Override(TonemappingMode.ACES);

        _bloom = _profile.Add<Bloom>(false);
        _bloom.threshold.Override(1.1f);
        _bloom.intensity.Override(0.5f);
        _bloom.scatter.Override(0.55f);
        _bloom.tint.Override(Color.white);
        _bloom.highQualityFiltering.Override(true);

        _color = _profile.Add<ColorAdjustments>(false);
        _color.postExposure.Override(0f);
        _color.contrast.Override(0f);
        _color.saturation.Override(0f);
        _color.colorFilter.Override(Color.white);

        _split = _profile.Add<SplitToning>(false);
        _split.shadows.Override(Color.grey);
        _split.highlights.Override(Color.grey);
        _split.balance.Override(0f);

        _vignette = _profile.Add<Vignette>(false);
        _vignette.color.Override(Color.black);
        _vignette.intensity.Override(0.2f);
        _vignette.smoothness.Override(0.45f);
        _vignette.rounded.Override(false);

        Write(Neutral, 0f, 0f);
    }

    // 하늘 이름으로 방 분위기를 고른다.
    public void SetSky(string sky)
    {
        Look target = sky == "sky_mine" ? Mine : sky == "sky_forge" ? Forge : sky == "sky_prison" ? Prison : Neutral;
        _from = Current();
        _to = target;
        _blend = 0f;
    }

    // boss: 결계 중인지, danger: 위험 정도(0~1)
    public void SetMood(bool boss, float danger)
    {
        _bossTarget = boss ? 1f : 0f;
        _dangerTarget = Mathf.Clamp01(danger);
    }

    public void Tick(float deltaTime)
    {
        if (_profile == null) return;

        _clock += deltaTime;
        _blend = Mathf.Min(1f, _blend + deltaTime / BlendTime);
        _boss = Mathf.MoveTowards(_boss, _bossTarget, deltaTime * 2f);
        _danger = Mathf.MoveTowards(_danger, _dangerTarget, deltaTime * 3f);
        Write(Current(), _boss, _danger);
    }

    private Look Current()
    {
        float t = _blend * _blend * (3f - 2f * _blend);
        return new Look
        {
            Filter = Color.Lerp(_from.Filter, _to.Filter, t),
            Exposure = Mathf.Lerp(_from.Exposure, _to.Exposure, t),
            Contrast = Mathf.Lerp(_from.Contrast, _to.Contrast, t),
            Saturation = Mathf.Lerp(_from.Saturation, _to.Saturation, t),
            Shadows = Color.Lerp(_from.Shadows, _to.Shadows, t),
            Highlights = Color.Lerp(_from.Highlights, _to.Highlights, t),
            Balance = Mathf.Lerp(_from.Balance, _to.Balance, t),
            Vignette = Color.Lerp(_from.Vignette, _to.Vignette, t),
            VignetteAmount = Mathf.Lerp(_from.VignetteAmount, _to.VignetteAmount, t),
            BloomTint = Color.Lerp(_from.BloomTint, _to.BloomTint, t),
            BloomAmount = Mathf.Lerp(_from.BloomAmount, _to.BloomAmount, t)
        };
    }

    private void Write(Look look, float boss, float danger)
    {
        _color.colorFilter.value = look.Filter;
        _color.postExposure.value = look.Exposure;
        _color.contrast.value = look.Contrast;
        _color.saturation.value = look.Saturation;
        _split.shadows.value = look.Shadows;
        _split.highlights.value = look.Highlights;
        _split.balance.value = look.Balance;
        _bloom.tint.value = look.BloomTint;
        _bloom.intensity.value = look.BloomAmount;

        Color vignette = Color.Lerp(look.Vignette, BossVignette, boss * 0.6f);
        float amount = look.VignetteAmount + boss * 0.08f;
        if (danger > 0f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_clock * 6f);
            vignette = Color.Lerp(vignette, DangerVignette, danger * (0.45f + 0.3f * pulse));
            amount += danger * (0.06f + 0.05f * pulse);
        }

        _vignette.color.value = vignette;
        _vignette.intensity.value = Mathf.Clamp01(amount);
    }

    // 카메라가 후처리를 그리도록 켠다(코드로 만든 분할 카메라 포함). 계단 현상은 렌더 파이프라인 에셋의 MSAA 4x가 맡는다.
    public static void Prepare(Camera camera)
    {
        if (camera == null) return;

        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        if (data == null) return;

        data.renderPostProcessing = true;
        camera.allowMSAA = true;
        camera.allowHDR = true;
    }

    public void Shutdown()
    {
        if (_profile != null) Object.Destroy(_profile);
        if (_root != null) Object.Destroy(_root);
        _profile = null;
        _root = null;
    }
}
