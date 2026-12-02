using System.Collections.Generic;
using UnityEngine;

// 미니게임 프리팹을 생성하고 맵의 프랍을 배치하는 Unity 의존 코드. GameFlowSystem이 소유한다.
// 마녀의 집에서는 칸마다 SlotSpacing만큼 떨어뜨려 세 미니게임을 한 씬에 놓는다.
public sealed class GameRunHelper
{
    // 미니게임 번호(0부터) 순서의 Resources 경로
    private static readonly string[] MinigamePaths =
    {
        "Minigames/Minigame1",
        "Minigames/Minigame2",
        "Minigames/Minigame3"
    };

    private const string PropPathPrefix = "Props/";

    // 임시값. 칸끼리 카메라에 서로 보이지 않을 만큼 떨어뜨린다.
    private const float SlotSpacing = 100f;

    private readonly List<MinigameStage> _slots = new List<MinigameStage>();

    public StageInfo Spawn(int minigameIndex, int slot)
    {
        if (minigameIndex < 0 || minigameIndex >= MinigamePaths.Length)
        {
            Debug.LogError((minigameIndex + 1) + "번째 미니게임 프리팹 경로가 없습니다.");
            return default;
        }

        string path = MinigamePaths[minigameIndex];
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

        StageInfo info = new StageInfo
        {
            IsValid = true,
            Name = string.IsNullOrEmpty(stage.DisplayName) ? stage.name : stage.DisplayName,
            View = stage.View,
            Duration = stage.Duration,
            Origin = ToWorld(origin),
            Spawns = new WorldPosition[stage.PlayerSpawns == null ? 0 : stage.PlayerSpawns.Length]
        };

        for (int i = 0; i < info.Spawns.Length; i++)
        {
            Transform spawn = stage.PlayerSpawns[i];
            info.Spawns[i] = ToWorld(spawn != null ? spawn.position : origin);
        }

        return info;
    }

    // PropSpot 자리에 Resources/Props의 프랍을 생성한다.
    private static void SpawnProps(MinigameStage stage)
    {
        PropSpot[] spots = stage.GetComponentsInChildren<PropSpot>();
        for (int i = 0; i < spots.Length; i++)
        {
            string key = spots[i].PropKey;
            if (string.IsNullOrEmpty(key)) continue;

            PropObject prefab = Resources.Load<PropObject>(PropPathPrefix + key);
            if (prefab == null)
            {
                Debug.LogError("Resources/" + PropPathPrefix + key + " 프랍을 찾을 수 없습니다.");
                continue;
            }

            PropObject prop = Object.Instantiate(prefab, spots[i].transform, false);
            prop.name = key;
            prop.Key = key;
            prop.ApplyTint();
        }
    }

    public List<string> GetTransformablePropKeys(int slot)
    {
        List<string> keys = new List<string>();
        if (slot < 0 || slot >= _slots.Count || _slots[slot] == null) return keys;

        PropObject[] props = _slots[slot].GetComponentsInChildren<PropObject>();
        for (int i = 0; i < props.Length; i++)
        {
            if (props[i].CanTransformInto && !string.IsNullOrEmpty(props[i].Key)) keys.Add(props[i].Key);
        }

        return keys;
    }

    public void DespawnAll()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i] != null) Object.Destroy(_slots[i].gameObject);
        }

        _slots.Clear();
    }

    public void Log(string message)
    {
        Debug.Log("[Run] " + message);
    }

    public void LogError(string message)
    {
        Debug.LogError("[Flow] " + message);
    }

    private static WorldPosition ToWorld(Vector3 value)
    {
        return new WorldPosition(value.x, value.y, value.z);
    }
}
