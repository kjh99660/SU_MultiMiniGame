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

            unit.ApplyForm(LoadForm(formIds[i]));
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

    // 기본 무기면 null(프리팹 원래 외형), 프랍이면 Resources/Forms의 모델
    private static GameObject LoadForm(string formId)
    {
        if (string.IsNullOrEmpty(formId) || FormCatalog.IsBase(formId)) return null;

        GameObject model = Resources.Load<GameObject>(FormPathPrefix + formId);
        if (model == null) Debug.LogError("Resources/" + FormPathPrefix + formId + " 모델을 찾을 수 없습니다.");
        return model;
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
            if (unit != null) unit.ApplyForm(model);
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
