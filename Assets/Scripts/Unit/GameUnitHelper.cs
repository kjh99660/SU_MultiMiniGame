using System.Collections.Generic;
using UnityEngine;

// 플레이어 프리팹을 불러와 배치하고 움직이는 Unity 의존 코드.
// 유닛은 활성 씬에 생성되므로 씬이 언로드되면 함께 사라진다.
public sealed class GameUnitHelper
{
    // 플레이어 번호(0 = 1P) 순서의 Resources 경로
    private static readonly string[] PlayerPrefabPaths =
    {
        "Prefabs/Player1",
        "Prefabs/Player2"
    };

    private const string PropPathPrefix = "Props/";

    // 칸마다 플레이어 번호 순서의 유닛. 배치에 실패한 자리는 null
    private readonly List<PlayerUnit[]> _slots = new List<PlayerUnit[]>();

    // 배치한 유닛 수를 돌려준다.
    public int Spawn(int slot, WorldPosition[] positions, string[] propKeys)
    {
        if (slot < 0) return 0;

        while (_slots.Count <= slot) _slots.Add(null);
        Despawn(slot);

        int count = propKeys == null ? 0 : propKeys.Length;
        PlayerUnit[] units = new PlayerUnit[count];
        int spawned = 0;

        for (int i = 0; i < count; i++)
        {
            Vector3 position = positions != null && i < positions.Length
                ? new Vector3(positions[i].X, positions[i].Y, positions[i].Z)
                : Vector3.zero;

            PlayerUnit unit = Create(i, position);
            if (unit == null) continue;

            PropObject prop = LoadProp(propKeys[i]);
            if (prop != null) unit.ApplyProp(prop);

            units[i] = unit;
            spawned++;
        }

        _slots[slot] = units;
        return spawned;
    }

    private static PlayerUnit Create(int playerIndex, Vector3 position)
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

        PlayerUnit unit = Object.Instantiate(prefab, position, prefab.transform.rotation);
        unit.name = prefab.name;
        unit.Initialize(playerIndex);
        return unit;
    }

    private static PropObject LoadProp(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;

        PropObject prop = Resources.Load<PropObject>(PropPathPrefix + key);
        if (prop == null) Debug.LogError("Resources/" + PropPathPrefix + key + " 프랍을 찾을 수 없습니다.");
        return prop;
    }

    public void Move(int slot, int playerIndex, float x, float y, bool onGround, float deltaTime)
    {
        PlayerUnit unit = Get(slot, playerIndex);
        if (unit == null) return;

        unit.Move(x, y, onGround, deltaTime);
    }

    public void Interact(int slot, int playerIndex)
    {
        PlayerUnit unit = Get(slot, playerIndex);
        if (unit == null) return;

        unit.Interact();
    }

    // propKey가 null이면 원래 외형으로 되돌린다.
    public void ApplyAppearance(int playerIndex, string propKey)
    {
        PropObject prop = LoadProp(propKey);

        for (int slot = 0; slot < _slots.Count; slot++)
        {
            PlayerUnit unit = Get(slot, playerIndex);
            if (unit == null) continue;

            if (prop != null) unit.ApplyProp(prop);
            else unit.ResetBody();
        }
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
