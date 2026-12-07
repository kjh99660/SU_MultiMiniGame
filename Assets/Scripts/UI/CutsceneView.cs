using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 인트로·아웃트로 컷씬 화면. 프로토타입 HellIntro의 화면(ci-shell)을 옮겼다. 기준 해상도 1920×1080
// - 그림(Resources/Cutscene)은 화면을 가득 덮는다(비율 유지, 넘치는 쪽은 잘림). 성문 앞 두 장면은 문 그림을 배경으로 깔고 인물 그림을 가운데 액자로 띄운다.
// - 검·지팡이 모형(reveal_models, outro_models)은 그림과 같은 칸에 겹쳐 천천히 떠다닌다.
// - 「리버스 인외!」: 마녀 두 손에 빛이 모이고(0.2초) 두 줄기 빛이 날아가(0.7초) 닿으면(0.995초) 두 사람이 사라진 그림으로 바뀌고 검·지팡이 실루엣이 떠오른다(1.095초).
//   빛줄기 좌표는 프로토타입 그림 좌표(1672×941) 그대로다.
// - 위: 장소, 장면 점, ESC 건너뛰기. 아래: 말하는 사람(색), 대사, 다음 키, 자동 넘김 막대
public sealed class CutsceneView : IUIView<CutsceneModel>
{
    private const float ArtWidth = 1672f;
    private const float ArtHeight = 941f;
    private const int BeamDots = 24;
    private const int SparkCount = 16;

    private static readonly Color Accent = new Color(0.945f, 0.769f, 0.525f, 1f);
    // 장면 넘김 순간 어두운 보라 막(프로토타입 ci-cut-in #21172e, 0.48 → 0, 0.23초)
    private static readonly Color CutInColor = new Color(0.129f, 0.09f, 0.18f, 1f);
    private static readonly Color AccentWand = new Color(0.627f, 0.871f, 0.749f, 1f);
    private static readonly Color AccentWitch = new Color(0.882f, 0.675f, 0.984f, 1f);
    private static readonly Color AccentSword = new Color(1f, 0.6f, 0.45f, 1f);

    private sealed class Beam
    {
        public Vector2 From;
        public Vector2 Bend;
        public Vector2 To;
        public Color Color;
        public float Tilt;
        public Image[] Dots;
        public Image Charge;
        public Image Impact;
        public Image Silhouette;
    }

    private readonly RectTransform _root;
    private readonly RectTransform _stage;
    private readonly Image _backdrop;
    private readonly AspectRatioFitter _backdropFit;
    private readonly RectTransform _plate;
    private readonly Image _plateFrame;
    private readonly RectTransform _artRect;
    private readonly Image _art;
    private readonly AspectRatioFitter _artFit;
    private readonly Image _overlay;
    private readonly Image _darkness;
    private readonly Image _spellFlash;
    private readonly Beam[] _beams;
    private readonly RectTransform[] _tags = new RectTransform[2];
    private readonly Image[] _sparks = new Image[SparkCount];
    private readonly Image _cutIn;

    private readonly RectTransform _header;
    private readonly Text _place;
    private readonly Text _steps;
    private readonly RectTransform _dialog;
    private readonly CanvasGroup _dialogGroup;
    private readonly Text _speaker;
    private readonly Text _line;
    private readonly Text _continue;
    private readonly RectTransform _progress;
    private readonly Image _progressFill;
    private readonly Text _title;
    private readonly Text _titleContinue;
    private readonly Image _fade;

    private int _shown = -1;
    private float _age;

    private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

    public CutsceneView(Transform canvas)
    {
        _root = UIBuild.Fill("Cutscene", canvas);
        UIBuild.Panel(_root, Color.black);

        // 16:9 무대. 화면 비율이 달라도 무대가 화면을 덮는다.
        _stage = UIBuild.Rect("Stage", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        AspectRatioFitter stageFit = _stage.gameObject.AddComponent<AspectRatioFitter>();
        stageFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        stageFit.aspectRatio = 16f / 9f;

        RectTransform backdrop = UIBuild.Rect("Backdrop", _stage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        _backdrop = Picture(backdrop);
        _backdropFit = backdrop.gameObject.AddComponent<AspectRatioFitter>();
        _backdropFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

        // 액자: 성문 앞 장면은 가운데(화면 높이 70%), 나머지는 무대 전체
        _plate = UIBuild.Fill("Plate", _stage);
        _plateFrame = UIBuild.Panel(UIBuild.Fill("Frame", _plate), new Color(0.69f, 0.53f, 0.4f, 1f));
        _plateFrame.raycastTarget = false;
        _artRect = UIBuild.Rect("Art", _plate, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        _art = Picture(_artRect);
        _artFit = _artRect.gameObject.AddComponent<AspectRatioFitter>();
        _artFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

        _overlay = Picture(UIBuild.Fill("Overlay", _artRect));
        _darkness = UIBuild.Panel(UIBuild.Fill("Darkness", _artRect), new Color(0.047f, 0.016f, 0.098f, 0f));
        _darkness.raycastTarget = false;

        _beams = new[]
        {
            new Beam { From = new Vector2(527f, 417f), Bend = new Vector2(418f, 455f), To = new Vector2(285f, 621f), Color = new Color(1f, 0.46f, 0.89f, 1f), Tilt = -0.23f },
            new Beam { From = new Vector2(1123f, 415f), Bend = new Vector2(1245f, 455f), To = new Vector2(1381f, 622f), Color = new Color(0.76f, 0.56f, 1f, 1f), Tilt = 0.22f }
        };
        string[] silhouettes = { "cast_sword", "cast_wand" };
        for (int b = 0; b < _beams.Length; b++)
        {
            Beam beam = _beams[b];
            beam.Dots = new Image[BeamDots];
            for (int i = 0; i < BeamDots; i++) beam.Dots[i] = Glow(_artRect, "Beam");
            beam.Charge = Glow(_artRect, "Charge");
            beam.Impact = Glow(_artRect, "Impact");
            RectTransform shape = ArtPoint("Silhouette", beam.To);
            beam.Silhouette = Picture(shape);
            beam.Silhouette.sprite = Load(silhouettes[b]);
        }

        _spellFlash = UIBuild.Panel(UIBuild.Fill("SpellFlash", _artRect), new Color(1f, 0.85f, 1f, 0f));
        _spellFlash.raycastTarget = false;

        // 처음 모습 이름표(검·지팡이)
        string[] tags = { "1P  검", "2P  지팡이" };
        float[] tagX = { 0.32f, 0.68f };
        for (int i = 0; i < 2; i++)
        {
            RectTransform tag = UIBuild.Rect("Tag", _artRect, new Vector2(tagX[i], 0.05f), new Vector2(tagX[i], 0.05f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(230f, 52f));
            UIBuild.Panel(tag, new Color(0.13f, 0.106f, 0.137f, 0.93f));
            UIBuild.Label(UIBuild.Fill("Text", tag, 4f), 28, i == 0 ? Accent : AccentWand, TextAnchor.MiddleCenter, true);
            UIBuild.Set(tag.GetComponentInChildren<Text>(), tags[i]);
            _tags[i] = tag;
        }

        for (int i = 0; i < SparkCount; i++) _sparks[i] = Glow(_root, "Spark");

        _cutIn = UIBuild.Panel(UIBuild.Fill("CutIn", _root), new Color(CutInColor.r, CutInColor.g, CutInColor.b, 0f));
        _cutIn.raycastTarget = false;

        // 위 띠
        _header = UIBuild.Rect("Header", _root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 76f));
        UIBuild.Panel(_header, new Color(0.07f, 0.05f, 0.09f, 0.72f)).raycastTarget = false;
        _place = UIBuild.Label(UIBuild.Rect("Place", _header, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(0f, 0f)), 32, UIBuild.Gold, TextAnchor.MiddleLeft, true);
        _steps = UIBuild.Label(UIBuild.Rect("Steps", _header, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(0f, 0f)), 26, UIBuild.Paper, TextAnchor.MiddleRight);

        // 아래 대사
        _dialog = UIBuild.Rect("Dialog", _root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 250f));
        UIBuild.Panel(_dialog, new Color(0.13f, 0.094f, 0.18f, 0.9f)).raycastTarget = false;
        UIBuild.Panel(UIBuild.Rect("Edge", _dialog, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f)), new Color(0.69f, 0.55f, 0.44f, 1f)).raycastTarget = false;
        _dialogGroup = _dialog.gameObject.AddComponent<CanvasGroup>();
        _dialogGroup.blocksRaycasts = false;
        _speaker = UIBuild.Label(UIBuild.Rect("Speaker", _dialog, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-180f, 44f)), 34, Accent, TextAnchor.MiddleCenter, true);
        _line = UIBuild.Label(UIBuild.Rect("Line", _dialog, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(-180f, -110f)), 42, UIBuild.Paper, TextAnchor.UpperCenter, true);
        _line.resizeTextForBestFit = true;
        _line.resizeTextMinSize = 26;
        _line.resizeTextMaxSize = 42;
        _continue = UIBuild.Label(UIBuild.Rect("Continue", _dialog, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-90f, 22f), new Vector2(600f, 40f)), 26, UIBuild.Gold, TextAnchor.MiddleRight);
        _progress = UIBuild.Rect("Progress", _dialog, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(0f, 6f));
        _progressFill = UIBuild.Panel(_progress, Accent);
        _progressFill.raycastTarget = false;

        // 끝 제목
        _title = UIBuild.Label(UIBuild.Rect("Title", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1800f, 160f)), 96, Color.white, TextAnchor.MiddleCenter, true);
        _titleContinue = UIBuild.Label(UIBuild.Rect("TitleContinue", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(900f, 40f)), 28, UIBuild.Gold, TextAnchor.MiddleCenter);

        _fade = UIBuild.Panel(UIBuild.Fill("Fade", _root), new Color(0f, 0f, 0f, 0f));
        _fade.raycastTarget = false;

        _root.gameObject.SetActive(false);
    }

    private static Image Picture(RectTransform rect)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = false;
        return image;
    }

    private Image Glow(RectTransform parent, string name)
    {
        RectTransform rect = UIBuild.Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        Image image = Picture(rect);
        image.sprite = Load("glow");
        image.color = new Color(1f, 1f, 1f, 0f);
        return image;
    }

    // 그림 좌표(1672×941, 아래가 +y)의 한 점에 붙은 칸
    private RectTransform ArtPoint(string name, Vector2 point)
    {
        Vector2 anchor = new Vector2(point.x / ArtWidth, 1f - point.y / ArtHeight);
        return UIBuild.Rect(name, _artRect, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
    }

    private static void Place(Image image, Vector2 point, float size, Color color)
    {
        RectTransform rect = image.rectTransform;
        Vector2 anchor = new Vector2(point.x / ArtWidth, 1f - point.y / ArtHeight);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.sizeDelta = new Vector2(size, size);
        image.color = color;
    }

    private static Sprite Load(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (Sprites.TryGetValue(name, out Sprite cached)) return cached;

        string path = "Cutscene/" + name;
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
        {
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture != null) sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        if (sprite == null) Debug.LogWarning("Resources/" + path + " 그림을 찾을 수 없습니다.");
        Sprites[name] = sprite;
        return sprite;
    }

    private static void SetSprite(Image image, AspectRatioFitter fit, string name)
    {
        Sprite sprite = Load(name);
        image.sprite = sprite;
        image.enabled = sprite != null;
        if (fit != null && sprite != null) fit.aspectRatio = sprite.rect.width / sprite.rect.height;
    }

    private static Color RoleColor(string role)
    {
        switch (role)
        {
            case "sword": return AccentSword;
            case "wand": return AccentWand;
            case "witch": return AccentWitch;
            default: return Accent;
        }
    }

    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

    // rect를 그 안의 한 점(왼쪽 위 기준 비율, CSS transform-origin)을 중심으로 scale배 하고 offset(비율)만큼 옮긴다.
    private static void Zoom(RectTransform rect, float scale, Vector2 origin, Vector2 offset)
    {
        Vector2 size = rect.rect.size;
        rect.localScale = new Vector3(scale, scale, 1f);
        Vector2 center = new Vector2((origin.x - 0.5f) * size.x, (0.5f - origin.y) * size.y);
        rect.anchoredPosition = (1f - scale) * center + new Vector2(offset.x * size.x, -offset.y * size.y);
    }

    // 장면별 화면 움직임(프로토타입 CSS 애니메이션)
    // - 성문 앞: 배경 1.045배 → 1, 왼쪽 0.5% → 0(8초, ci-bg-wind), 인물 1.085배 → 1(3.8초, ci-portrait-wide)
    // - 왕좌의 마녀: 어둡게(0.58) → 밝게(1.8초, ci-throne-light)
    // - 돌격: 0.99배·아래 1.2% → 1.035배·위 0.2%(41%) → 1.012배(1.4초, ci-charge-in)
    // - 마녀의 도발: 1.085배 → 1(4초)
    // - 리버스 인외!: 빛이 닿은 순간 액자가 0.38초 덜컹(ci-jolt)
    private void CameraMoves(string shot, float t)
    {
        switch (shot)
        {
            case "swordsman":
            case "mage":
            {
                float wind = EaseOut(Clamp01(t / 8f));
                Zoom(_backdrop.rectTransform, Mathf.Lerp(1.045f, 1f, wind), new Vector2(0.5f, 0.5f), new Vector2(-0.005f * (1f - wind), 0f));
                float wide = EaseOut(Clamp01(t / 3.8f));
                Zoom(_artRect, Mathf.Lerp(1.085f, 1f, wide), shot == "swordsman" ? new Vector2(0.41f, 0.34f) : new Vector2(0.61f, 0.33f), Vector2.zero);
                break;
            }
            case "witch-taunt":
                Zoom(_artRect, Mathf.Lerp(1.085f, 1f, EaseOut(Clamp01(t / 4f))), new Vector2(0.5f, 0.42f), Vector2.zero);
                break;
            case "throne":
            {
                float light = Mathf.Lerp(0.58f, 1f, EaseOut(Clamp01(t / 1.8f)));
                _art.color = new Color(light, light, light, 1f);
                break;
            }
            case "charge":
            {
                float k = Clamp01(t / 1.4f);
                float scale;
                float y;
                if (k < 0.41f)
                {
                    float e = EaseOut(k / 0.41f);
                    scale = Mathf.Lerp(0.99f, 1.035f, e);
                    y = Mathf.Lerp(0.012f, -0.002f, e);
                }
                else
                {
                    float e = EaseOut((k - 0.41f) / 0.59f);
                    scale = Mathf.Lerp(1.035f, 1.012f, e);
                    y = Mathf.Lerp(-0.002f, 0f, e);
                }

                Zoom(_artRect, scale, new Vector2(0.5f, 0.66f), new Vector2(0f, y));
                break;
            }
            case "cast":
            {
                float k = (t - CutsceneFlow.SpellImpact) / 0.38f;
                Vector2 jolt = Vector2.zero;
                if (k > 0f && k < 1f)
                {
                    // 0% 제자리, 20% (-1%, 0.8%), 40% (0.55%, -0.4%), 62% (-0.35%, 0.2%), 100% 제자리
                    float[] at = { 0f, 0.2f, 0.4f, 0.62f, 1f };
                    Vector2[] pose = { Vector2.zero, new Vector2(-0.01f, 0.008f), new Vector2(0.0055f, -0.004f), new Vector2(-0.0035f, 0.002f), Vector2.zero };
                    for (int i = 0; i < at.Length - 1; i++)
                    {
                        if (k > at[i + 1]) continue;
                        jolt = Vector2.Lerp(pose[i], pose[i + 1], EaseOut((k - at[i]) / (at[i + 1] - at[i])));
                        break;
                    }
                }

                Vector2 size = _plate.rect.size;
                _plate.anchoredPosition = new Vector2(jolt.x * size.x, -jolt.y * size.y);
                break;
            }
        }
    }
    private static float Progress(float t, float a, float b) => Clamp01((t - a) / (b - a));

    public void Show(CutsceneModel model)
    {
        if (_root.gameObject.activeSelf != model.Visible) _root.gameObject.SetActive(model.Visible);
        if (!model.Visible)
        {
            _shown = -1;
            return;
        }

        if (model.ShotKey != _shown) Enter(model);
        _age += Time.unscaledDeltaTime;
        float t = model.Elapsed;
        bool title = model.Title != null;

        // 장면 넘김 어두운 막(0.23초), 대사 떠오름(아래 4에서, 0.22초)
        _cutIn.color = new Color(CutInColor.r, CutInColor.g, CutInColor.b, model.Page > 0 && !title ? 0.48f * (1f - EaseOut(Clamp01(_age / 0.23f))) : 0f);
        float lineIn = EaseOut(Clamp01(_age / 0.22f));
        Color lineColor = _line.color;
        lineColor.a = lineIn;
        _line.color = lineColor;
        _line.rectTransform.anchoredPosition = new Vector2(0f, -14f - 4f * (1f - lineIn));
        _progress.sizeDelta = new Vector2(_dialog.rect.width * Clamp01(model.Progress), 6f);
        _fade.color = new Color(0f, 0f, 0f, Clamp01(model.Fade));

        if (title)
        {
            _title.color = new Color(1f, 1f, 1f, Clamp01(_age / 0.54f));
            _title.rectTransform.anchoredPosition = new Vector2(0f, 20f - 12f * (1f - Clamp01(_age / 0.54f)));
            return;
        }

        // 겹친 모형은 천천히 떠다닌다.
        if (_overlay.enabled) _overlay.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Sin(_age * 1.6f) * 7f);
        CameraMoves(model.ShotId, t);

        Sparks();
        if (model.Spell) Spell(t);
    }

    private void Enter(CutsceneModel model)
    {
        _shown = model.ShotKey;
        _age = 0f;
        bool title = model.Title != null;

        _header.gameObject.SetActive(!title);
        _dialog.gameObject.SetActive(!title);
        _stage.gameObject.SetActive(!title);
        _title.gameObject.SetActive(title);
        _titleContinue.gameObject.SetActive(title);
        for (int i = 0; i < _sparks.Length; i++) _sparks[i].gameObject.SetActive(!title);
        if (title)
        {
            UIBuild.Set(_title, model.Title);
            UIBuild.Set(_titleContinue, model.Continue);
            return;
        }

        bool framed = !string.IsNullOrEmpty(model.Backdrop);
        SetSprite(_backdrop, _backdropFit, framed ? model.Backdrop : model.Art);
        _backdrop.color = framed ? new Color(0.55f, 0.5f, 0.62f, 1f) : Color.white;
        // 액자 장면: 가운데 높이 70% 칸에 그림 비율대로(가로 = 높이 × 비율), 금빛 테두리 6
        Sprite art = Load(model.Art);
        if (framed && art != null)
        {
            float ratio = art.rect.width / art.rect.height;
            _plate.anchorMin = new Vector2(0.5f, 0.5f);
            _plate.anchorMax = new Vector2(0.5f, 0.5f);
            _plate.sizeDelta = new Vector2(756f * ratio + 12f, 756f + 12f);
            _plate.anchoredPosition = new Vector2(0f, 60f);
            _artRect.anchorMin = Vector2.zero;
            _artRect.anchorMax = Vector2.one;
            _artRect.offsetMin = new Vector2(6f, 6f);
            _artRect.offsetMax = new Vector2(-6f, -6f);
            _artFit.enabled = false;
            _plateFrame.enabled = true;
        }
        else
        {
            _plate.anchorMin = Vector2.zero;
            _plate.anchorMax = Vector2.one;
            _plate.offsetMin = Vector2.zero;
            _plate.offsetMax = Vector2.zero;
            _artRect.anchorMin = new Vector2(0.5f, 0.5f);
            _artRect.anchorMax = new Vector2(0.5f, 0.5f);
            _artRect.anchoredPosition = Vector2.zero;
            _artFit.enabled = true;
            _plateFrame.enabled = false;
        }

        SetSprite(_art, _artFit, model.Art);
        SetSprite(_overlay, null, model.Overlay);
        // 장면별 움직임을 처음 자리로
        _art.color = Color.white;
        _artRect.localScale = Vector3.one;
        _artRect.anchoredPosition = Vector2.zero;
        _backdrop.rectTransform.localScale = Vector3.one;
        _backdrop.rectTransform.anchoredPosition = Vector2.zero;
        _overlay.rectTransform.anchoredPosition = Vector2.zero;
        bool reveal = model.ShotId == "reveal";
        _tags[0].gameObject.SetActive(reveal);
        _tags[1].gameObject.SetActive(reveal);

        Color accent = RoleColor(model.Role);
        _speaker.color = accent;
        _progressFill.color = accent;
        UIBuild.Set(_place, model.Place);
        UIBuild.Set(_speaker, model.Speaker);
        UIBuild.Set(_line, model.Line);
        UIBuild.Set(_continue, model.Continue);
        System.Text.StringBuilder steps = new System.Text.StringBuilder();
        for (int i = 0; i < model.PageCount; i++) steps.Append(i <= model.Page ? "● " : "○ ");
        steps.Append("   ESC 건너뛰기");
        UIBuild.Set(_steps, steps.ToString());

        // 주문 장면이 아니면 효과를 감춘다.
        _darkness.color = new Color(0.047f, 0.016f, 0.098f, 0f);
        _spellFlash.color = new Color(1f, 0.85f, 1f, 0f);
        for (int b = 0; b < _beams.Length; b++)
        {
            Beam beam = _beams[b];
            for (int i = 0; i < beam.Dots.Length; i++) beam.Dots[i].color = Color.clear;
            beam.Charge.color = Color.clear;
            beam.Impact.color = Color.clear;
            beam.Silhouette.color = Color.clear;
        }
    }

    // 떠다니는 불티(프로토타입 ci-atmos)
    private void Sparks()
    {
        Rect area = _root.rect;
        for (int i = 0; i < _sparks.Length; i++)
        {
            float phase = (_age / (4f + i % 5) + i * 0.377f) % 1f;
            float x = ((i * 67 + 9) % 99) / 99f;
            float y = ((i * 43 + 13) % 89 + 7) / 100f;
            RectTransform rect = _sparks[i].rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(x * area.width + Mathf.Sin(_age + i) * 12f, (y + phase * 0.12f) * area.height);
            rect.sizeDelta = new Vector2(18f, 18f);
            _sparks[i].color = new Color(1f, 0.85f, 0.6f, 0.55f * Mathf.Sin(phase * Mathf.PI));
        }
    }

    // 「리버스 인외!」 빛줄기. 프로토타입 castSpell(ms)을 초로 옮겼다.
    private void Spell(float t)
    {
        bool hit = t >= CutsceneFlow.SpellImpact;
        if (hit && _art.sprite != Load("intro_witch_cast_cleared"))
        {
            SetSprite(_art, _artFit, "intro_witch_cast_cleared");
            if (!_plateFrame.enabled) SetSprite(_backdrop, _backdropFit, "intro_witch_cast_cleared");
        }

        float charge = Progress(t, CutsceneFlow.SpellCharge, CutsceneFlow.SpellFire);
        float darkness = 0.26f * charge * (1f - Progress(t, CutsceneFlow.SpellFire, CutsceneFlow.SpellSpawn)) + 0.13f * Progress(t, CutsceneFlow.SpellSpawn, CutsceneFlow.SpellSettled);
        _darkness.color = new Color(0.047f, 0.016f, 0.098f, darkness);

        float scale = _artRect.rect.width / ArtWidth;
        float travel = Progress(t, CutsceneFlow.SpellFire, CutsceneFlow.SpellImpact);
        float beamAlpha = 1f - Progress(t, CutsceneFlow.SpellImpact + 0.035f, CutsceneFlow.SpellSpawn + 0.28f);
        float chargeAlpha = charge * (1f - Progress(t, CutsceneFlow.SpellImpact - 0.03f, CutsceneFlow.SpellSpawn + 0.215f));
        float age = Progress(t, CutsceneFlow.SpellImpact, CutsceneFlow.SpellSettled - 0.035f);
        bool revealed = t >= CutsceneFlow.SpellSpawn;

        for (int b = 0; b < _beams.Length; b++)
        {
            Beam beam = _beams[b];
            for (int i = 0; i < beam.Dots.Length; i++)
            {
                float u = travel * (i + 1) / beam.Dots.Length;
                float inv = 1f - u;
                float ripple = Mathf.Sin(43f * u - t * 1000f / 36f) * Mathf.Sin(Mathf.PI * u) * 7f;
                Vector2 point = inv * inv * beam.From + 2f * inv * u * beam.Bend + u * u * beam.To + new Vector2(ripple, -ripple * 0.6f);
                Color color = beam.Color;
                color.a = travel > 0f ? beamAlpha * 0.8f : 0f;
                Place(beam.Dots[i], point, 58f * scale, color);
            }

            Color glow = beam.Color;
            glow.a = chargeAlpha * 0.96f;
            Place(beam.Charge, beam.From, (36f + 42f * charge) * 2f * scale, glow);

            Color impact = beam.Color;
            impact.a = hit && age < 1f ? (1f - age) * 0.94f : 0f;
            Place(beam.Impact, beam.To, (118f + 96f * age) * 2f * scale, impact);

            // 실루엣: 떠오르며 커지고 기울기가 바로잡힌다.
            if (revealed)
            {
                float leave = Progress(t, CutsceneFlow.SpellSpawn, CutsceneFlow.SpellSpawn + 0.365f);
                float ease = 1f - (1f - leave) * (1f - leave) * (1f - leave);
                float size = 0.63f + 0.37f * ease + 0.11f * Mathf.Sin(leave * Mathf.PI);
                RectTransform rect = beam.Silhouette.rectTransform;
                rect.sizeDelta = new Vector2(220f, 380f) * scale * size;
                rect.anchoredPosition = new Vector2(0f, 17f * ease * scale);
                rect.localRotation = Quaternion.Euler(0f, 0f, -(beam.Tilt + 0.18f * (1f - ease) * Mathf.Sign(beam.Tilt)) * Mathf.Rad2Deg);
                beam.Silhouette.color = new Color(1f, 1f, 1f, 0.78f + 0.22f * ease);
            }
            else
            {
                beam.Silhouette.color = Color.clear;
            }
        }

        float flash = Progress(t, CutsceneFlow.SpellImpact - 0.03f, CutsceneFlow.SpellImpact + 0.032f) * (1f - Progress(t, CutsceneFlow.SpellImpact + 0.032f, CutsceneFlow.SpellSpawn + 0.16f));
        _spellFlash.color = new Color(1f, 0.855f, 0.996f, flash * 0.31f);
    }
}
