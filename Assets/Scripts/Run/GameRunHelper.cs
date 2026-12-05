using System.Collections.Generic;
using UnityEngine;

// 미니게임 맵 프리팹을 생성하고 맵의 프랍과 바닥 자리 표시를 그리는 Unity 의존 코드. GameFlowSystem이 소유한다.
// 마녀의 회전 결계에서는 칸마다 SlotSpacing만큼 떨어뜨려 세 맵을 한 씬에 놓는다.
public sealed class GameRunHelper
{
    // 맵 번호 순서의 Resources 경로. 0 광산, 1 대장간, 2 지하 감옥, 3 아케이드 관문(ArcadeFlow.StageRoom), 4 아케이드 최종전(ArcadeFlow.BossRoom)
    private static readonly string[] RoomPaths =
    {
        "Minigames/Minigame1",
        "Minigames/Minigame2",
        "Minigames/Minigame3",
        "Minigames/Arcade",
        "Minigames/ArcadeBoss"
    };

    private const string FormPathPrefix = "Forms/";

    // 임시값. 칸끼리 카메라에 서로 보이지 않을 만큼 떨어뜨린다.
    private const float SlotSpacing = 100f;
    private const float MarkerHeight = 0.02f;

    private static readonly Color[] MarkerColors =
    {
        new Color(1f, 0.6f, 0.34f, 1f),
        new Color(0.47f, 0.96f, 0.85f, 1f),
        new Color(0.85f, 0.85f, 0.85f, 1f)
    };

    private static readonly Color ActiveColor = new Color(1f, 0.86f, 0.44f, 1f);
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<MinigameStage> _slots = new List<MinigameStage>();
    private readonly List<List<GameObject>> _markers = new List<List<GameObject>>();
    private MaterialPropertyBlock _block;
    private Material _markerMaterial;

    public StageInfo Spawn(int room, int slot)
    {
        if (room < 0 || room >= RoomPaths.Length)
        {
            Debug.LogError((room + 1) + "번째 방의 프리팹 경로가 없습니다.");
            return default;
        }

        string path = RoomPaths[room];
        MinigameStage prefab = Resources.Load<MinigameStage>(path);
        if (prefab == null)
        {
            Debug.LogError("Resources/" + path + " 프리팹을 찾을 수 없습니다.");
            return default;
        }

        Vector3 origin = new Vector3(slot * SlotSpacing, 0f, 0f);
        MinigameStage stage = Object.Instantiate(prefab, origin, Quaternion.identity);
        stage.name = prefab.name;
        SpawnProps(stage);

        while (_slots.Count <= slot) _slots.Add(null);
        _slots[slot] = stage;

        return new StageInfo
        {
            IsValid = true,
            Name = string.IsNullOrEmpty(stage.DisplayName) ? stage.name : stage.DisplayName,
            View = stage.View,
            Origin = new WorldPosition(origin.x, origin.y, origin.z)
        };
    }

    // PropSpot 자리에 Resources/Forms의 프랍 모델을 놓는다.
    private static void SpawnProps(MinigameStage stage)
    {
        PropSpot[] spots = stage.GetComponentsInChildren<PropSpot>();
        for (int i = 0; i < spots.Length; i++)
        {
            string key = spots[i].PropKey;
            if (string.IsNullOrEmpty(key)) continue;

            GameObject model = Resources.Load<GameObject>(FormPathPrefix + key);
            if (model == null)
            {
                Debug.LogError("Resources/" + FormPathPrefix + key + " 모델을 찾을 수 없습니다.");
                continue;
            }

            GameObject prop = Object.Instantiate(model, spots[i].transform, false);
            prop.name = key;
        }
    }

    // 칸의 바닥 자리 표시를 markers로 맞춘다. 비어 있으면 모두 숨긴다.
    public void ShowMarkers(int slot, WorldPosition origin, List<RuleMarker> markers)
    {
        while (_markers.Count <= slot) _markers.Add(new List<GameObject>());
        List<GameObject> pool = _markers[slot];

        for (int i = 0; i < markers.Count; i++)
        {
            if (i >= pool.Count) pool.Add(CreateMarker());

            GameObject marker = pool[i];
            if (marker == null) continue;

            RuleMarker data = markers[i];
            marker.SetActive(true);
            marker.transform.position = new Vector3(origin.X + data.Position.X, origin.Y + data.Position.Y + MarkerHeight, origin.Z + data.Position.Z);
            float size = data.Radius * 2f;
            marker.transform.localScale = new Vector3(size, 0.01f, size);

            int color = data.Player < 0 || data.Player >= MarkerColors.Length - 1 ? MarkerColors.Length - 1 : data.Player;
            SetColor(marker, data.Active ? ActiveColor : MarkerColors[color]);
        }

        for (int i = markers.Count; i < pool.Count; i++)
        {
            if (pool[i] != null) pool[i].SetActive(false);
        }
    }

    private GameObject CreateMarker()
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = "RuleMarker";
        Collider collider = marker.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);

        // 기본 머티리얼 대신 플레이어 프리팹과 같은 URP 머티리얼을 쓴다.
        if (_markerMaterial == null)
        {
            PlayerUnit player = Resources.Load<PlayerUnit>("Prefabs/Player1");
            MeshRenderer source = player != null ? player.GetComponent<MeshRenderer>() : null;
            if (source != null) _markerMaterial = source.sharedMaterial;
        }

        Renderer body = marker.GetComponent<Renderer>();
        if (body != null && _markerMaterial != null) body.sharedMaterial = _markerMaterial;
        return marker;
    }

    private void SetColor(GameObject marker, Color color)
    {
        Renderer body = marker.GetComponent<Renderer>();
        if (body == null) return;

        if (_block == null) _block = new MaterialPropertyBlock();
        body.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, color);
        body.SetPropertyBlock(_block);
    }

    public void DespawnAll()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i] != null) Object.Destroy(_slots[i].gameObject);
        }

        _slots.Clear();

        for (int i = 0; i < _markers.Count; i++)
        {
            for (int j = 0; j < _markers[i].Count; j++)
            {
                if (_markers[i][j] != null) Object.Destroy(_markers[i][j]);
            }
        }

        _markers.Clear();
    }

    public void Log(string message)
    {
        Debug.Log("[Run] " + message);
    }

    public void LogError(string message)
    {
        Debug.LogError("[Flow] " + message);
    }
}
