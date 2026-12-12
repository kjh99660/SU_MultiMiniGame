using System.Collections.Generic;
using UnityEngine;

// 플레이어 프리팹을 불러와 배치하고 외형을 바꾸는 Unity 의존 코드.
// 유닛은 활성 씬에 생성되므로 씬이 언로드되면 함께 사라진다.
public sealed class GameUnitHelper
{
    // 플레이어 번호(0 = 1P) 순서의 Resources 경로
    private static readonly string[] PlayerPrefabPaths =
    {
        "Prefabs/Player1",
        "Prefabs/Player2"
    };

    private const string FormPathPrefix = "Forms/";

    // 플레이어 번호 순서의 얼굴(빌보드 눈) 이름. Resources/Faces/<이름>_face, _face_hurt, _face_cry
    private static readonly string[] FaceKeys = { "sword", "wand" };
    private static readonly string[] MoodSuffixes = { "_face", "_face_hurt", "_face_cry" };
    private const string FacePathPrefix = "Faces/";
    private readonly Dictionary<int, Sprite[]> _faces = new Dictionary<int, Sprite[]>();

    // 칸마다 플레이어 번호 순서의 유닛. 배치에 실패한 자리는 null
    private readonly List<PlayerUnit[]> _slots = new List<PlayerUnit[]>();

    // 배치한 유닛 수를 돌려준다.
    public int Spawn(int slot, string[] formIds)
    {
        if (slot < 0) return 0;

        while (_slots.Count <= slot) _slots.Add(null);
        Despawn(slot);

        int count = formIds == null ? 0 : formIds.Length;
        PlayerUnit[] units = new PlayerUnit[count];
        int spawned = 0;

        for (int i = 0; i < count; i++)
        {
            PlayerUnit unit = Create(i);
            if (unit == null) continue;

            unit.SetFaces(LoadFaces(i));
            unit.ApplyForm(LoadForm(formIds[i]), IsBaseForm(formIds[i]));
            units[i] = unit;
            spawned++;
        }

        _slots[slot] = units;
        return spawned;
    }

    private static PlayerUnit Create(int playerIndex)
    {
        if (playerIndex >= PlayerPrefabPaths.Length)
        {
            Debug.LogError((playerIndex + 1) + "P의 프리팹 경로가 없습니다.");
            return null;
        }

        string path = PlayerPrefabPaths[playerIndex];
        PlayerUnit prefab = Resources.Load<PlayerUnit>(path);
        if (prefab == null)
        {
            Debug.LogError("Resources/" + path + " 프리팹을 찾을 수 없습니다.");
            return null;
        }

        PlayerUnit unit = Object.Instantiate(prefab);
        unit.name = prefab.name;
        unit.Initialize(playerIndex);
        return unit;
    }

    // 기본 무기(검, 지팡이)는 Resources/Forms/sword·wand 모델이 있으면 그 모델, 없으면 null(프리팹 원래 외형).
    // 프랍이면 Resources/Forms의 모델
    private static GameObject LoadForm(string formId)
    {
        if (string.IsNullOrEmpty(formId)) return null;
        if (FormCatalog.IsBase(formId)) return Resources.Load<GameObject>(FormPathPrefix + formId);

        GameObject model = Resources.Load<GameObject>(FormPathPrefix + formId);
        if (model == null) Debug.LogError("Resources/" + FormPathPrefix + formId + " 모델을 찾을 수 없습니다.");
        return model;
    }

    private static bool IsBaseForm(string formId)
    {
        return string.IsNullOrEmpty(formId) || FormCatalog.IsBase(formId);
    }

    // 표정 스프라이트를 FaceMood 순서로 불러온다. 스프라이트로 임포트되지 않았으면 텍스처로 만든다.
    private Sprite[] LoadFaces(int playerIndex)
    {
        if (_faces.TryGetValue(playerIndex, out Sprite[] cached)) return cached;

        Sprite[] moods = new Sprite[MoodSuffixes.Length];
        if (playerIndex < FaceKeys.Length)
        {
            for (int i = 0; i < MoodSuffixes.Length; i++)
            {
                string path = FacePathPrefix + FaceKeys[playerIndex] + MoodSuffixes[i];
                Sprite sprite = Resources.Load<Sprite>(path);
                if (sprite == null)
                {
                    Texture2D texture = Resources.Load<Texture2D>(path);
                    if (texture != null) sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
                }

                if (sprite == null && i == 0) Debug.LogError("Resources/" + path + " 얼굴 이미지를 찾을 수 없습니다.");
                moods[i] = sprite;
            }
        }

        _faces[playerIndex] = moods;
        return moods;
    }

    // playerIndex가 -1이면 두 사람 모두. duration초 뒤 기본 표정(0이면 유지)
    public void SetMood(int playerIndex, FaceMood mood, float duration)
    {
        for (int slot = 0; slot < _slots.Count; slot++)
        {
            PlayerUnit[] units = _slots[slot];
            if (units == null) continue;

            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] != null && (playerIndex < 0 || playerIndex == i)) units[i].SetMood(mood, duration);
            }
        }
    }

    // playerIndex가 -1이면 두 사람 모두. hurt면 움찔, 아니면 통통 튐
    public void Pulse(int playerIndex, bool hurt)
    {
        for (int slot = 0; slot < _slots.Count; slot++)
        {
            PlayerUnit[] units = _slots[slot];
            if (units == null) continue;

            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] != null && (playerIndex < 0 || playerIndex == i)) units[i].Pulse(hurt);
            }
        }
    }

    // 매 프레임: 얼굴 빌보드가 카메라를 보게 하고 표정 시간을 줄인다.
    public void Tick(float deltaTime)
    {
        Camera view = Camera.main;
        for (int slot = 0; slot < _slots.Count; slot++)
        {
            PlayerUnit[] units = _slots[slot];
            if (units == null) continue;

            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] != null) units[i].TickFace(deltaTime, view);
            }
        }
    }

    public void Place(int slot, int playerIndex, float x, float y, float z)
    {
        PlayerUnit unit = Get(slot, playerIndex);
        if (unit == null) return;

        unit.Place(new Vector3(x, y, z));
    }

    public void ApplyForm(int playerIndex, string formId)
    {
        GameObject model = LoadForm(formId);
        for (int slot = 0; slot < _slots.Count; slot++)
        {
            PlayerUnit unit = Get(slot, playerIndex);
            if (unit != null) unit.ApplyForm(model, IsBaseForm(formId));
        }
    }

    // 플레이어 모습의 범위(월드). 없으면 false
    public bool TryGetBounds(int slot, int playerIndex, out Bounds bounds)
    {
        bounds = default;
        PlayerUnit unit = Get(slot, playerIndex);
        return unit != null && unit.gameObject.activeInHierarchy && unit.TryGetBounds(out bounds);
    }

    private PlayerUnit Get(int slot, int playerIndex)
    {
        if (slot < 0 || slot >= _slots.Count) return null;

        PlayerUnit[] units = _slots[slot];
        if (units == null || playerIndex < 0 || playerIndex >= units.Length) return null;

        return units[playerIndex];
    }

    private void Despawn(int slot)
    {
        PlayerUnit[] units = _slots[slot];
        if (units == null) return;

        for (int i = 0; i < units.Length; i++)
        {
            if (units[i] != null) Object.Destroy(units[i].gameObject);
        }

        _slots[slot] = null;
    }

    public void DespawnAll()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            Despawn(i);
        }

        _slots.Clear();
    }
}
