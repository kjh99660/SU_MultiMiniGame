using System.Collections.Generic;
using UnityEngine;

// 미니게임 맵 프리팹을 생성하고 맵의 프랍과 바닥 자리 표시를 그리는 Unity 의존 코드. GameFlowSystem이 소유한다.
// 마녀의 회전 결계에서는 칸마다 SlotSpacing만큼 떨어뜨려 세 맵을 한 씬에 놓는다.
public sealed class GameRunHelper
{
    // 맵 번호 순서의 Resources 경로. 0 광산, 1 대장간, 2 지하 감옥, 3 아케이드 관문(ArcadeFlow.StageRoom), 4 아케이드 최종전(ArcadeFlow.BossRoom)
    // 맵 프리팹에 하늘(MinigameStage.Sky)이 비어 있을 때 쓰는 하늘. RoomPaths와 같은 순서
    // 광산: 자수정 빛 보라 심연, 대장간: 아래에서 불씨가 올라오는 붉은 밤, 지하 감옥·마녀: 달빛 푸른 안개
    private static readonly string[] DefaultSkies = { "sky_mine", "sky_forge", "sky_prison", "sky_mine", "sky_prison" };
    public const string OverviewSky = "sky_prison";

    private static readonly string[] RoomPaths =
    {
        "Minigames/Minigame1",
        "Minigames/Minigame2",
        "Minigames/Minigame3",
        "Minigames/Arcade",
        "Minigames/ArcadeBoss"
    };

    private const string FormPathPrefix = "Forms/";
    private const string VisualPathPrefix = "Visuals/";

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
    // 칸별, 모델 이름별 오브젝트 풀
    private readonly List<Dictionary<string, List<GameObject>>> _visuals = new List<Dictionary<string, List<GameObject>>>();
    private readonly Dictionary<string, GameObject> _visualModels = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, int> _visualUsed = new Dictionary<string, int>();
    private readonly HashSet<string> _missingModels = new HashSet<string>();
    // 칸별 화살표 풀. 화살표마다 메시를 하나씩 갖고 길이에 맞춰 다시 만든다.
    private readonly List<List<MeshFilter>> _arrows = new List<List<MeshFilter>>();

    // 칸별 히트박스 풀. 상자 하나는 모서리 12개(얇은 막대)로 그린다.
    private readonly List<List<Transform[]>> _hitboxes = new List<List<Transform[]>>();
    private const float HitboxEdge = 0.035f;

    // 화살표 모양(평평한 띠): 몸통 너비, 머리 너비와 길이
    private const float ArrowShaft = 0.14f;
    private const float ArrowHeadWidth = 0.46f;
    private const float ArrowHeadLength = 0.42f;
    // 화살표가 플레이어와 대상에 파묻히지 않도록 양 끝을 줄인다.
    private const float ArrowTrim = 0.35f;
    private MaterialPropertyBlock _block;
    private Material _markerMaterial;
    private Mesh _ringMesh;

    // 맵 바닥(Floor, Unity 기본 Plane)에 씌우는 텍스처(Resources/Floors). RoomPaths와 같은 순서. 한 장이 바닥 FloorTile 단위마다 반복된다.
    private static readonly string[] FloorTextures = { "floor_mine", "floor_forge", "floor_prison", "floor_arcade", "floor_arcade_boss" };
    private const string FloorPathPrefix = "Floors/";
    private const float FloorTile = 4f;
    private readonly Dictionary<string, Material> _floorMaterials = new Dictionary<string, Material>();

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
        // 광산 맵(광차)은 선로 양옆에 서 있던 프랍을 놓지 않는다(2026-12-12). 맵 장식은 CartRule이 그린다.
        if (room != 0) SpawnProps(stage);
        DressFloor(stage, room);
        // 맵(바닥 등)도 툰 셰이더로. 외곽선은 없음(프랍은 SpawnProps에서 따로)
        ToonLook.Apply(stage.gameObject, false);

        while (_slots.Count <= slot) _slots.Add(null);
        _slots[slot] = stage;

        return new StageInfo
        {
            IsValid = true,
            Name = string.IsNullOrEmpty(stage.DisplayName) ? stage.name : stage.DisplayName,
            View = stage.View,
            Origin = new WorldPosition(origin.x, origin.y, origin.z),
            Sky = !string.IsNullOrEmpty(stage.Sky) ? stage.Sky : room < DefaultSkies.Length ? DefaultSkies[room] : null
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
            ToonLook.Apply(prop, true);
        }
    }

    // 맵 프리팹의 Floor(기본 Plane)에 방별 바닥 텍스처를 씌운다. 반복 횟수는 바닥 크기에 맞춘다(Plane 한 변 10).
    private void DressFloor(MinigameStage stage, int room)
    {
        if (room < 0 || room >= FloorTextures.Length) return;

        Transform floor = stage.transform.Find("Floor");
        MeshRenderer body = floor != null ? floor.GetComponent<MeshRenderer>() : null;
        if (body == null) return;

        Vector3 size = floor.lossyScale * 10f;
        string key = FloorTextures[room] + "@" + size.x.ToString("0.##") + "x" + size.z.ToString("0.##");
        if (!_floorMaterials.TryGetValue(key, out Material material))
        {
            Texture2D texture = Resources.Load<Texture2D>(FloorPathPrefix + FloorTextures[room]);
            if (texture == null)
            {
                Debug.LogError("Resources/" + FloorPathPrefix + FloorTextures[room] + " 텍스처를 찾을 수 없습니다.");
                return;
            }

            material = new Material(body.sharedMaterial) { name = key };
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", new Vector2(size.x / FloorTile, size.z / FloorTile));
            material.SetColor(BaseColorId, Color.white);
            material.SetFloat("_Smoothness", 0.12f);
            _floorMaterials[key] = material;
        }

        body.sharedMaterial = material;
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
            marker.transform.localScale = new Vector3(size, 1f, size);

            int color = data.Player < 0 || data.Player >= MarkerColors.Length - 1 ? MarkerColors.Length - 1 : data.Player;
            SetColor(marker, data.Active ? ActiveColor : MarkerColors[color]);
        }

        for (int i = markers.Count; i < pool.Count; i++)
        {
            if (pool[i] != null) pool[i].SetActive(false);
        }
    }

    // 칸의 3D 오브젝트를 visuals로 맞춘다. 모델별로 풀을 두고, 이번 프레임에 쓰지 않은 것은 숨긴다.
    public void ShowVisuals(int slot, WorldPosition origin, List<RuleVisual> visuals)
    {
        FireLight.Flicker();
        while (_visuals.Count <= slot) _visuals.Add(new Dictionary<string, List<GameObject>>());
        Dictionary<string, List<GameObject>> pools = _visuals[slot];
        _visualUsed.Clear();

        for (int i = 0; i < visuals.Count; i++)
        {
            RuleVisual data = visuals[i];
            if (string.IsNullOrEmpty(data.Model)) continue;

            if (!pools.TryGetValue(data.Model, out List<GameObject> pool))
            {
                pool = new List<GameObject>();
                pools[data.Model] = pool;
            }

            _visualUsed.TryGetValue(data.Model, out int used);
            if (used >= pool.Count)
            {
                GameObject created = CreateVisual(data.Model);
                if (created == null) continue;
                pool.Add(created);
            }

            _visualUsed[data.Model] = used + 1;
            GameObject item = pool[used];
            if (!item.activeSelf) item.SetActive(true);
            item.transform.SetPositionAndRotation(
                new Vector3(origin.X + data.Position.X, origin.Y + data.Position.Y, origin.Z + data.Position.Z),
                Quaternion.Euler(data.Pitch, data.Yaw, 0f));
            float scale = data.Scale <= 0f ? 1f : data.Scale;
            if (data.Model.StartsWith(LightPrefix, System.StringComparison.Ordinal))
            {
                // 내장 조명: Scale이 밝기
                Light light = item.GetComponent<Light>();
                if (light != null) light.intensity = scale;
            }
            else
            {
                item.transform.localScale = new Vector3(scale, scale, scale);
            }
        }

        foreach (KeyValuePair<string, List<GameObject>> pair in pools)
        {
            _visualUsed.TryGetValue(pair.Key, out int used);
            for (int i = used; i < pair.Value.Count; i++)
            {
                if (pair.Value[i] != null && pair.Value[i].activeSelf) pair.Value[i].SetActive(false);
            }
        }
    }

    // 칸의 화살표를 arrows로 맞춘다. 1P 주황, 2P 민트, 지금 누르면 맞는 대상은 금색
    public void ShowArrows(int slot, WorldPosition origin, List<RuleArrow> arrows)
    {
        while (_arrows.Count <= slot) _arrows.Add(new List<MeshFilter>());
        List<MeshFilter> pool = _arrows[slot];

        int used = 0;
        for (int i = 0; i < arrows.Count; i++)
        {
            RuleArrow data = arrows[i];
            Vector3 from = new Vector3(origin.X + data.From.X, origin.Y + data.From.Y, origin.Z + data.From.Z);
            Vector3 to = new Vector3(origin.X + data.To.X, origin.Y + data.To.Y, origin.Z + data.To.Z);
            Vector3 direction = to - from;
            float length = direction.magnitude - ArrowTrim * 2f;
            if (length < 0.2f) continue;

            if (used >= pool.Count) pool.Add(CreateArrow());
            MeshFilter arrow = pool[used++];
            if (arrow == null) continue;

            if (!arrow.gameObject.activeSelf) arrow.gameObject.SetActive(true);
            Vector3 forward = direction.normalized;
            arrow.transform.SetPositionAndRotation(from + forward * ArrowTrim, Quaternion.LookRotation(forward, Vector3.up));
            BuildArrow(arrow.sharedMesh, length);

            int color = data.Player < 0 || data.Player >= MarkerColors.Length - 1 ? MarkerColors.Length - 1 : data.Player;
            SetColor(arrow.gameObject, data.Ready ? ActiveColor : MarkerColors[color]);
        }

        for (int i = used; i < pool.Count; i++)
        {
            if (pool[i] != null && pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }
    }

    // 1P 칼날 궤적: 반지름 1(안쪽 0.72), 앞(+z)을 중심으로 좌우 25도인 평평한 호. 위아래 양면
    private GameObject CreateSlash()
    {
        if (_slashMesh == null)
        {
            const int segments = 10;
            const float half = 25f * Mathf.Deg2Rad;
            Vector3[] ring = new Vector3[(segments + 1) * 2];
            for (int i = 0; i <= segments; i++)
            {
                float angle = -half + 2f * half * i / segments;
                Vector3 direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                ring[i * 2] = direction * 0.72f;
                ring[i * 2 + 1] = direction;
            }

            Vector3[] vertices = new Vector3[ring.Length * 2];
            Vector3[] normals = new Vector3[vertices.Length];
            for (int i = 0; i < ring.Length; i++)
            {
                vertices[i] = ring[i];
                vertices[i + ring.Length] = ring[i];
                normals[i] = Vector3.up;
                normals[i + ring.Length] = Vector3.down;
            }

            int[] triangles = new int[segments * 12];
            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                // 위에서 볼 때 시계 방향이 앞면(위쪽 법선)
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                triangles[t++] = b; triangles[t++] = d; triangles[t++] = c;
                int o = ring.Length;
                triangles[t++] = o + a; triangles[t++] = o + c; triangles[t++] = o + b;
                triangles[t++] = o + b; triangles[t++] = o + c; triangles[t++] = o + d;
            }

            _slashMesh = new Mesh { name = "Slash" };
            _slashMesh.vertices = vertices;
            _slashMesh.normals = normals;
            _slashMesh.triangles = triangles;
            _slashMesh.RecalculateBounds();
        }

        GameObject slash = new GameObject(SlashKey);
        slash.AddComponent<MeshFilter>().sharedMesh = _slashMesh;
        MeshRenderer body = slash.AddComponent<MeshRenderer>();
        Material material = MarkerMaterial();
        if (material != null) body.sharedMaterial = material;
        SetColor(slash, SlashColor);
        return slash;
    }

    // 칸의 히트박스를 boxes로 맞춘다. 판정 범위의 모서리만 그려 안쪽의 표적이 가려지지 않는다.
    // 1P 주황, 2P 민트, 지금 누르면 맞거나 방금 맞혔으면 금색
    public void ShowHitboxes(int slot, WorldPosition origin, List<RuleHitbox> boxes)
    {
        while (_hitboxes.Count <= slot) _hitboxes.Add(new List<Transform[]>());
        List<Transform[]> pool = _hitboxes[slot];

        for (int i = 0; i < boxes.Count; i++)
        {
            if (i >= pool.Count) pool.Add(CreateHitbox());

            Transform[] edges = pool[i];
            RuleHitbox box = boxes[i];
            Vector3 center = new Vector3(origin.X + box.Center.X, origin.Y + box.Center.Y, origin.Z + box.Center.Z);
            float hx = box.SizeX * 0.5f;
            float hy = box.SizeY * 0.5f;
            float hz = box.SizeZ * 0.5f;
            int color = box.Player < 0 || box.Player >= MarkerColors.Length - 1 ? MarkerColors.Length - 1 : box.Player;
            Color tint = box.Active ? ActiveColor : MarkerColors[color];

            int e = 0;
            for (int a = -1; a <= 1; a += 2)
            {
                for (int b = -1; b <= 1; b += 2)
                {
                    PlaceEdge(edges[e++], center + new Vector3(0f, a * hy, b * hz), new Vector3(box.SizeX + HitboxEdge, HitboxEdge, HitboxEdge), tint);
                    PlaceEdge(edges[e++], center + new Vector3(a * hx, 0f, b * hz), new Vector3(HitboxEdge, box.SizeY + HitboxEdge, HitboxEdge), tint);
                    PlaceEdge(edges[e++], center + new Vector3(a * hx, b * hy, 0f), new Vector3(HitboxEdge, HitboxEdge, box.SizeZ + HitboxEdge), tint);
                }
            }
        }

        for (int i = boxes.Count; i < pool.Count; i++)
        {
            Transform[] edges = pool[i];
            if (edges[0] != null && edges[0].parent.gameObject.activeSelf) edges[0].parent.gameObject.SetActive(false);
        }
    }

    private void PlaceEdge(Transform edge, Vector3 position, Vector3 scale, Color tint)
    {
        if (edge == null) return;

        GameObject root = edge.parent.gameObject;
        if (!root.activeSelf) root.SetActive(true);
        edge.position = position;
        edge.localScale = scale;
        SetColor(edge.gameObject, tint);
    }

    private Transform[] CreateHitbox()
    {
        GameObject root = new GameObject("RuleHitbox");
        Transform[] edges = new Transform[12];
        Material material = MarkerMaterial();
        for (int i = 0; i < edges.Length; i++)
        {
            GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edge.name = "Edge";
            Collider collider = edge.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            Renderer body = edge.GetComponent<Renderer>();
            if (body != null && material != null) body.sharedMaterial = material;
            edge.transform.SetParent(root.transform, false);
            edges[i] = edge.transform;
        }

        return edges;
    }

    private MeshFilter CreateArrow()
    {
        GameObject arrow = new GameObject("RuleArrow");
        MeshFilter filter = arrow.AddComponent<MeshFilter>();
        filter.sharedMesh = new Mesh { name = "RuleArrow" };
        MeshRenderer body = arrow.AddComponent<MeshRenderer>();
        Material material = MarkerMaterial();
        if (material != null) body.sharedMaterial = material;
        return filter;
    }

    // 로컬 +z 방향으로 length만큼 뻗은 평평한 화살표. 위아래 양면을 만든다.
    private static void BuildArrow(Mesh mesh, float length)
    {
        float head = Mathf.Min(ArrowHeadLength, length * 0.6f);
        float shaft = length - head;
        float s = ArrowShaft * 0.5f;
        float h = ArrowHeadWidth * 0.5f;
        Vector3[] top =
        {
            new Vector3(-s, 0f, 0f), new Vector3(s, 0f, 0f), new Vector3(s, 0f, shaft), new Vector3(-s, 0f, shaft),
            new Vector3(-h, 0f, shaft), new Vector3(h, 0f, shaft), new Vector3(0f, 0f, length)
        };

        Vector3[] vertices = new Vector3[top.Length * 2];
        Vector3[] normals = new Vector3[vertices.Length];
        for (int i = 0; i < top.Length; i++)
        {
            vertices[i] = top[i];
            vertices[i + top.Length] = top[i];
            normals[i] = Vector3.up;
            normals[i + top.Length] = Vector3.down;
        }

        int b = top.Length;
        int[] triangles =
        {
            0, 3, 2, 0, 2, 1, 4, 6, 5,
            b + 0, b + 1, b + 2, b + 0, b + 2, b + 3, b + 4, b + 5, b + 6
        };

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    // 코드로 만드는 내장 모델. 이름이 @로 시작한다.
    private const string SlashKey = "@slash";
    private static readonly Color SlashColor = new Color(1f, 0.74f, 0.45f, 1f);
    private Mesh _slashMesh;

    // 내장 조명(@light_fire: 불빛 주황, @light_witch: 마녀 보라). RuleVisual.Scale이 밝기
    private const string LightPrefix = "@light_";

    private static GameObject CreateLight(string key)
    {
        GameObject item = new GameObject(key);
        Light light = item.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        bool witch = key == LightPrefix + "witch";
        light.color = witch ? new Color(0.72f, 0.42f, 1f) : new Color(1f, 0.55f, 0.22f);
        light.range = witch ? 6f : 3.6f;
        return item;
    }

    private GameObject CreateVisual(string key)
    {
        if (key == SlashKey) return CreateSlash();
        if (key.StartsWith(LightPrefix, System.StringComparison.Ordinal)) return CreateLight(key);

        if (!_visualModels.TryGetValue(key, out GameObject model))
        {
            model = Resources.Load<GameObject>(VisualPathPrefix + key);
            _visualModels[key] = model;
        }

        if (model == null)
        {
            if (_missingModels.Add(key)) Debug.LogError("Resources/" + VisualPathPrefix + key + " 모델을 찾을 수 없습니다.");
            return null;
        }

        GameObject item = Object.Instantiate(model);
        item.name = key;
        float glow = GlowOf(key, out string glowMaterial);
        ToonLook.Apply(item, HasOutline(key), glow, glowMaterial, 1.2f, IsUnlit(key));
        // 횃불·등불·불꽃에는 점광원(일렁임)
        FireLight.Attach(item, key);
        return item;
    }

    // ---- 툰 셰이더: 외곽선과 발광(2026-12-12) ----

    // 외곽선을 그리지 않는 시각 모델(바닥·배경·판 위 표식·이펙트). 나머지(바위, 갱목, 적, 소품, 결계 마녀 등)는 외곽선
    private static readonly string[] NoOutlinePrefixes =
    {
        "fx_", "ov_", "cart_", "mine_floor", "ch_backdrop", "runaway_warn", "runaway_rail", "runaway_chasm", "spectral_bolt", "wand_bolt",
        "forge_seg", "forge_dot", "forge_mark", "forge_spark", "forge_smoke", "forge_steam", "forge_flame", "forge_plate_mark", "forge_gate", "forge_pointer",
        "prison_cell", "prison_rune", "prison_note", "prison_rail", "prison_curb", "prison_notch", "prison_pin", "prison_trail", "prison_wisp", "prison_cross",
        "boss_seal", "weak_point"
    };

    // 조명·그늘·후처리 색감에 묻히면 안 되는 판 위 색 표식(대장간 모루판 목표 호·바늘·주인 표식). 바탕색 그대로 그린다.
    private static bool IsUnlit(string key)
    {
        return key.StartsWith("forge_gate", System.StringComparison.Ordinal)
            || key.StartsWith("forge_pointer", System.StringComparison.Ordinal)
            || key.StartsWith("forge_plate_mark", System.StringComparison.Ordinal);
    }

    private static bool HasOutline(string key)
    {
        for (int i = 0; i < NoOutlinePrefixes.Length; i++)
        {
            if (key.StartsWith(NoOutlinePrefixes[i], System.StringComparison.Ordinal)) return false;
        }

        return true;
    }

    // 스스로 빛나는 시각 모델과 세기(바탕색 × 세기). Bloom 임계값 1을 넘을 만큼 밝게 해 빛 번짐이 생긴다.
    // material이 있으면 그 이름이 든 머티리얼만 빛난다(광산등 유리 등).
    private static float GlowOf(string key, out string material)
    {
        material = null;
        switch (key)
        {
            case "mine_timber": material = "lamp_glass"; return 2.2f;
            case "amethyst_01":
            case "amethyst_02":
            case "amethyst_03":
            case "amethyst_04": return 0.7f;
            case "forge_flame": return 2.4f;
            case "forge_spark": return 3f;
            case "forge_blade_hot": return 1.3f;
            case "forge_blade_over": return 1.8f;
            case "forge_blade_warm": return 0.6f;
            case "forge_blade_gold":
            case "forge_seg_heat":
            case "forge_seg_bandon":
            case "forge_mark": return 0.9f;
            case "forge_plate_mark_sword":
            case "forge_plate_mark_wand": return 0.2f;
            case "forge_seg_over": return 1.3f;
            case "forge_dot_on": return 1.6f;
            // 모루판 목표 호·바늘: 바탕색 그대로(IsUnlit) 조금 더 밝게. 함께 멈출 수 있을 때(ready)는 흰빛으로 번진다.
            case "forge_gate_ready": return 0.9f;
            case "forge_gate_sword":
            case "forge_gate_wand":
            case "forge_pointer_sword":
            case "forge_pointer_wand": return 0.2f;
            case "ov_orb": return 2.2f;
            case "ov_beam": return 1.6f;
            case "ov_wedge_glow": return 1.3f;
            case "ov_pointer": return 0.8f;
            case "prison_wisp": return 2.2f;
            case "prison_rune_gold":
            case "prison_rune_sword":
            case "prison_rune_wand":
            case "prison_rune_pip":
            case "prison_note_0":
            case "prison_note_1":
            case "prison_note_2":
            case "prison_trail_sword":
            case "prison_trail_wand":
            case "prison_trail_done":
            case "prison_rail_gold":
            case "prison_cell_cursor":
            case "prison_cell_hit": return 1f;
            case "prison_bell_gold":
            case "prison_ghost":
            case "prison_key": return 0.5f;
            case "prison_ghost_gold": return 0.9f;
            case "spectral_bolt":
            case "wand_bolt": return 1.6f;
            case "cart_jump_mark":
            case "runaway_warn": return 1.6f;
            case "cart_stop_arrow":
            case "weak_point":
            case "boss_seal": return 1f;
            case "fx_finish": return 1.6f;
            case "ch_prop_crystal": return 1f;
            default: return FireLight.Glow(key, out material);
        }
    }

    // 바닥 자리 표시: 납작한 원기둥 대신 테두리가 도톰한 고리(지름 1, 안쪽 0.72)와 가운데 작은 점
    private GameObject CreateMarker()
    {
        GameObject marker = new GameObject("RuleMarker");
        marker.AddComponent<MeshFilter>().sharedMesh = RingMesh();
        MeshRenderer body = marker.AddComponent<MeshRenderer>();
        body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Material material = MarkerMaterial();
        if (material != null) body.sharedMaterial = material;
        return marker;
    }

    private Mesh RingMesh()
    {
        if (_ringMesh != null) return _ringMesh;

        const int segments = 48;
        const float outer = 0.5f;
        const float inner = 0.36f;
        const float height = 0.025f;
        const float dot = 0.07f;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        // 윗면(고리), 바깥 옆면, 안쪽 옆면
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            vertices.Add(dir * outer + Vector3.up * height); normals.Add(Vector3.up);
            vertices.Add(dir * inner + Vector3.up * height); normals.Add(Vector3.up);
            vertices.Add(dir * outer + Vector3.up * height); normals.Add(dir);
            vertices.Add(dir * outer); normals.Add(dir);
            vertices.Add(dir * inner + Vector3.up * height); normals.Add(-dir);
            vertices.Add(dir * inner); normals.Add(-dir);
        }

        for (int i = 0; i < segments; i++)
        {
            int a = i * 6;
            int b = a + 6;
            Quad(triangles, a, b, b + 1, a + 1);
            Quad(triangles, a + 2, a + 3, b + 3, b + 2);
            Quad(triangles, a + 4, b + 4, b + 5, a + 5);
        }

        // 가운데 점(납작한 원판)
        int center = vertices.Count;
        vertices.Add(Vector3.up * height); normals.Add(Vector3.up);
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            vertices.Add(new Vector3(Mathf.Cos(a) * dot, height, Mathf.Sin(a) * dot)); normals.Add(Vector3.up);
        }

        for (int i = 0; i < segments; i++)
        {
            triangles.Add(center);
            triangles.Add(center + 2 + i);
            triangles.Add(center + 1 + i);
        }

        _ringMesh = new Mesh { name = "RuleMarkerRing" };
        _ringMesh.SetVertices(vertices);
        _ringMesh.SetNormals(normals);
        _ringMesh.SetTriangles(triangles, 0);
        _ringMesh.RecalculateBounds();
        return _ringMesh;
    }

    // a-b-c-d를 위에서 보아 시계 방향(Unity 앞면)으로 잇는다.
    private static void Quad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(c); triangles.Add(b);
        triangles.Add(a); triangles.Add(d); triangles.Add(c);
    }

    // 기본 머티리얼 대신 플레이어 프리팹과 같은 URP 머티리얼을 쓴다.
    private Material MarkerMaterial()
    {
        // 툰 셰이더가 있으면 자기 색으로 은은하게 빛나는 머티리얼(Bloom과 맞물림)
        if (_markerMaterial == null) _markerMaterial = ToonLook.Glow("RuleMarkerGlow", 0.9f);
        if (_markerMaterial == null)
        {
            PlayerUnit player = Resources.Load<PlayerUnit>("Prefabs/Player1");
            MeshRenderer source = player != null ? player.GetComponent<MeshRenderer>() : null;
            if (source != null) _markerMaterial = source.sharedMaterial;
        }

        return _markerMaterial;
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

        for (int i = 0; i < _visuals.Count; i++)
        {
            foreach (List<GameObject> pool in _visuals[i].Values)
            {
                for (int j = 0; j < pool.Count; j++)
                {
                    if (pool[j] != null) Object.Destroy(pool[j]);
                }
            }
        }

        _visuals.Clear();

        for (int i = 0; i < _arrows.Count; i++)
        {
            for (int j = 0; j < _arrows[i].Count; j++)
            {
                if (_arrows[i][j] == null) continue;
                Object.Destroy(_arrows[i][j].sharedMesh);
                Object.Destroy(_arrows[i][j].gameObject);
            }
        }

        _arrows.Clear();

        for (int i = 0; i < _hitboxes.Count; i++)
        {
            for (int j = 0; j < _hitboxes[i].Count; j++)
            {
                Transform[] edges = _hitboxes[i][j];
                if (edges[0] != null) Object.Destroy(edges[0].parent.gameObject);
            }
        }

        _hitboxes.Clear();
    }

    // 기획 패키지의 원정 규칙(Resources/CoopHell/rules.json). 형식이 맞지 않으면 예외로 알린다.
    public CoopHell.Rules LoadStoryRules()
    {
        TextAsset asset = Resources.Load<TextAsset>("CoopHell/rules");
        if (asset == null) throw new System.InvalidOperationException("Resources/CoopHell/rules.json 이 없습니다.");
        CoopHell.Rules rules = JsonUtility.FromJson<CoopHell.Rules>(asset.text);
        rules.Validate();
        return rules;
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
