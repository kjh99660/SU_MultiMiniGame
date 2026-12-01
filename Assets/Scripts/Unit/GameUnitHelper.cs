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

    // 배치에 실패한 자리는 null로 남겨 플레이어 번호와 인덱스를 맞춘다.
    private readonly List<PlayerUnit> _players = new List<PlayerUnit>();

    public int PlayerCount => _players.Count;

    // 배치한 유닛 수를 돌려준다. 배치 위치는 각 프리팹의 Transform 위치다.
    public int Spawn(int count)
    {
        int spawned = 0;

        for (int i = 0; i < count; i++)
        {
            PlayerUnit unit = Create(i);
            _players.Add(unit);
            if (unit != null) spawned++;
        }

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

    public void Move(int playerIndex, float x, float y, bool onGround, float deltaTime)
    {
        PlayerUnit unit = Get(playerIndex);
        if (unit == null) return;

        unit.Move(x, y, onGround, deltaTime);
    }

    public void Interact(int playerIndex)
    {
        PlayerUnit unit = Get(playerIndex);
        if (unit == null) return;

        unit.Interact();
    }

    private PlayerUnit Get(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= _players.Count) return null;

        return _players[playerIndex];
    }

    public void Despawn()
    {
        for (int i = 0; i < _players.Count; i++)
        {
            if (_players[i] != null) Object.Destroy(_players[i].gameObject);
        }

        _players.Clear();
    }
}
