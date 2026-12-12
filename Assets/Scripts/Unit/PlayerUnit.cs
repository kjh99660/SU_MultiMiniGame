using UnityEngine;

// 플레이어 유닛 프리팹의 루트 컴포넌트. 위치는 미니게임 규칙이 정하고 GameUnitHelper가 Place로 옮긴다.
// 외형은 Resources/Forms의 모델을 자식으로 붙인다(기본 무기는 검·지팡이 모델, 없으면 자기 메시).
// 얼굴(눈)은 외형과 따로 붙은 빌보드라서 프랍으로 바뀌어도 그대로 남는다. 위치는 GameUnitHelper.Tick이 맞춘다.
public sealed class PlayerUnit : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public Color BodyColor = Color.white;
    // 바닥에서 프리팹 기준점까지의 높이. 캡슐은 1, 큐브는 0.5
    public float HeightOffset = 1f;
    // 프랍 모델(높이 1로 정규화됨)의 크기 배율. 임시값
    public float FormScale = 1.4f;

    // 얼굴 빌보드. 기본 무기일 때 높이(모델 높이에 대한 비율), 프랍일 때 높이 비율, 가로 크기(월드), 카메라 쪽으로 띄우는 거리
    public float FaceHeight = 0.5f;
    public float FacePropHeight = 0.6f;
    public float FaceSize = 0.4f;
    public float FaceForward = 0.12f;
    // 기본 무기일 때 얼굴판을 모델 어느 부분보다도 카메라 쪽에 낸다(지팡이처럼 얼굴 자리가 두꺼운 모델). 1P(검)는 끈다.
    public bool FaceInFront;
    // 기본 무기일 때 얼굴을 화면 가로로 옮기는 거리(월드, 음수면 왼쪽)
    public float FaceShiftX;

    public int PlayerIndex;

    private MeshRenderer _renderer;
    private GameObject _form;
    private Renderer[] _formRenderers;
    private bool _baseForm = true;

    private SpriteRenderer _face;
    private Sprite[] _moods;
    private FaceMood _mood;
    private float _moodTime;

    // 행동·실수 반응(통통 튐, 움찔). 외형 모델과 얼굴을 같이 움직인다.
    private const float PulseTime = 0.3f;
    private float _pulseLeft;
    private bool _pulseHurt;

    public void Initialize(int playerIndex)
    {
        PlayerIndex = playerIndex;
        _renderer = GetComponent<MeshRenderer>();
        SetColor(BodyColor);
    }

    // 지금 보이는 모습(무기 모델, 없으면 몸)의 범위. 튜토리얼 배지 자리(HudView)에 쓴다.
    public bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        if (_formRenderers != null)
        {
            for (int i = 0; i < _formRenderers.Length; i++)
            {
                Renderer item = _formRenderers[i];
                if (item == null || !item.enabled || !item.gameObject.activeInHierarchy) continue;
                if (!found) bounds = item.bounds;
                else bounds.Encapsulate(item.bounds);
                found = true;
            }
        }

        if (!found && _renderer != null && _renderer.enabled)
        {
            bounds = _renderer.bounds;
            found = true;
        }

        return found;
    }

    // position은 바닥 위의 발 위치다.
    public void Place(Vector3 position)
    {
        transform.position = position + Vector3.up * HeightOffset;
    }

    // model이 null이면 원래 외형으로 되돌린다. baseForm은 기본 무기(검, 지팡이) 여부(얼굴 높이가 다르다)
    public void ApplyForm(GameObject model, bool baseForm)
    {
        if (_form != null) Destroy(_form);
        _form = null;
        _formRenderers = null;
        _baseForm = baseForm;

        if (_renderer != null) _renderer.enabled = model == null;
        if (model == null) return;

        _form = Instantiate(model, transform);
        _form.name = model.name;
        _form.transform.localPosition = Vector3.down * HeightOffset / Mathf.Max(0.0001f, transform.localScale.y);
        _form.transform.localRotation = Quaternion.identity;
        _form.transform.localScale = Vector3.one * FormScale / Mathf.Max(0.0001f, transform.localScale.y);
        // 툰 셰이더 + 외곽선, 횃불·랜턴이면 불 부분 발광과 점광원(2026-12-12)
        float glow = FireLight.Glow(model.name, out string glowMaterials);
        ToonLook.Apply(_form, true, glow, glowMaterials);
        FireLight.Attach(_form, model.name);
        _formRenderers = _form.GetComponentsInChildren<Renderer>();
    }

    // 표정 스프라이트(FaceMood 순서). 처음 받으면 얼굴 빌보드를 만든다.
    public void SetFaces(Sprite[] moods)
    {
        _moods = moods;
        if (moods == null || moods.Length == 0 || moods[0] == null) return;

        if (_face == null)
        {
            GameObject face = new GameObject("Face");
            face.transform.SetParent(transform, false);
            _face = face.AddComponent<SpriteRenderer>();
            _face.sortingOrder = 10;
        }

        ShowMood(FaceMood.Normal);
    }

    // hurt면 움찔(좌우 떨림과 기울기), 아니면 통통 튐
    public void Pulse(bool hurt)
    {
        _pulseLeft = PulseTime;
        _pulseHurt = hurt;
    }

    // 지금 반응의 월드 이동량과 기울기(도)
    private Vector3 PulseOffset(out float tilt)
    {
        tilt = 0f;
        if (_pulseLeft <= 0f) return Vector3.zero;

        float k = _pulseLeft / PulseTime;
        if (_pulseHurt)
        {
            tilt = Mathf.Sin(_pulseLeft * 45f) * 10f * k;
            return Vector3.right * (Mathf.Sin(_pulseLeft * 70f) * 0.09f * k);
        }

        return Vector3.up * (Mathf.Sin(Mathf.PI * (1f - k)) * 0.28f);
    }

    // duration초 뒤 기본 표정으로 돌아간다. 0이면 계속 유지한다.
    public void SetMood(FaceMood mood, float duration)
    {
        _moodTime = duration;
        ShowMood(mood);
    }

    private void ShowMood(FaceMood mood)
    {
        _mood = mood;
        if (_face == null || _moods == null) return;

        int index = (int)mood;
        Sprite sprite = index < _moods.Length && _moods[index] != null ? _moods[index] : _moods[0];
        _face.sprite = sprite;
    }

    // GameUnitHelper.Tick이 매 프레임 호출한다(Update 없음). 표정 시간을 줄이고 얼굴이 카메라를 보게 한다.
    // 프랍이면 모델 앞면에, 기본 무기면 모델 높이 비율 자리에 둔다.
    public void TickFace(float deltaTime, Camera view)
    {
        if (_moodTime > 0f && _mood != FaceMood.Normal)
        {
            _moodTime -= deltaTime;
            if (_moodTime <= 0f) ShowMood(FaceMood.Normal);
        }

        if (_pulseLeft > 0f) _pulseLeft = Mathf.Max(0f, _pulseLeft - deltaTime);
        Vector3 pulse = PulseOffset(out float tilt);
        if (_form != null)
        {
            float scaleY = Mathf.Max(0.0001f, transform.localScale.y);
            _form.transform.localPosition = (Vector3.down * HeightOffset + pulse) / scaleY;
            _form.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        if (_face == null || _face.sprite == null || view == null) return;

        Transform cameraTransform = view.transform;
        Vector3 toCamera = -cameraTransform.forward;
        Vector3 feet = transform.position - Vector3.up * HeightOffset;
        Vector3 anchor;
        float forward = FaceForward;

        if (_form == null)
        {
            anchor = feet + Vector3.up * HeightOffset * 1.5f;
        }
        else if (_formRenderers == null || _formRenderers.Length == 0)
        {
            anchor = feet + Vector3.up * FormScale * FaceHeight;
        }
        else
        {
            Bounds bounds = _formRenderers[0].bounds;
            for (int i = 1; i < _formRenderers.Length; i++)
            {
                if (_formRenderers[i] != null) bounds.Encapsulate(_formRenderers[i].bounds);
            }

            // 모델 겉면까지의 거리(카메라 쪽). 얼굴을 그보다 앞에 두어야 모델에 파묻히지 않는다.
            Vector3 extents = bounds.extents;
            float surface = Mathf.Abs(extents.x * toCamera.x) + Mathf.Abs(extents.z * toCamera.z) + 0.05f;
            if (_baseForm)
            {
                // 기본 무기: 모델 높이 비율 자리. FaceInFront면 얼굴판이 모델 어느 부분보다도 카메라 쪽에 오도록 낸다
                // (지팡이 머리처럼 두꺼운 곳에 두면 모델 속에 파묻혀 안 보였다).
                anchor = feet + Vector3.up * FormScale * FaceHeight + cameraTransform.right * FaceShiftX;
                if (FaceInFront) forward = Mathf.Max(FaceForward, FrontOf(bounds, anchor, toCamera) + 0.05f);
            }
            else
            {
                anchor = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * FacePropHeight, bounds.center.z);
                forward = surface;
            }
        }

        Transform faceTransform = _face.transform;
        faceTransform.SetPositionAndRotation(anchor + pulse + toCamera * forward, cameraTransform.rotation);

        float width = Mathf.Max(0.0001f, _face.sprite.bounds.size.x);
        float parentScale = Mathf.Max(0.0001f, transform.lossyScale.x);
        faceTransform.localScale = Vector3.one * (FaceSize / width / parentScale);
    }

    // anchor에서 dir 쪽으로 bounds의 가장 먼 꼭짓점까지 거리
    private static float FrontOf(Bounds bounds, Vector3 anchor, Vector3 dir)
    {
        Vector3 min = bounds.min - anchor;
        Vector3 max = bounds.max - anchor;
        return Mathf.Max(min.x * dir.x, max.x * dir.x) + Mathf.Max(min.y * dir.y, max.y * dir.y) + Mathf.Max(min.z * dir.z, max.z * dir.z);
    }

    // 공유 머티리얼을 건드리지 않도록 프로퍼티 블록으로 색을 바꾼다.
    private void SetColor(Color color)
    {
        if (_renderer == null) return;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        _renderer.SetPropertyBlock(block);
    }
}
