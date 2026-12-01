using System;

// 팩토리 등록 예시용 런타임 데이터. 필드는 게임 규칙이 정해지면 채운다.
public sealed class PlayerData : IGameDataObject
{
    private readonly Guid _id;
    private Action<Guid> _onDestroyed;

    public PlayerData(Guid id, Action<Guid> onDestroyed)
    {
        _id = id;
        _onDestroyed = onDestroyed;
    }

    public Guid GetId()
    {
        return _id;
    }

    public GameObjectType GetObjectType()
    {
        return GameObjectType.Player;
    }

    public void Release()
    {
        Action<Guid> onDestroyed = _onDestroyed;
        _onDestroyed = null;
        onDestroyed?.Invoke(_id);
    }
}

public sealed class PlayerDataFactory : IGameObjectFactory
{
    public GameObjectType ObjectType => GameObjectType.Player;

    public IGameDataObject Create(Guid id, Action<Guid> onDestroyed)
    {
        return new PlayerData(id, onDestroyed);
    }
}
