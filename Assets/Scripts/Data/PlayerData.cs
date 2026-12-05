using System;

// 플레이어 한 명의 런 상태: 형태(무기 또는 프랍)와 강화 레벨
public sealed class PlayerData : IGameDataObject
{
    private readonly Guid _id;
    private Action<Guid> _onDestroyed;

    public int PlayerIndex;
    public string FormId;
    // 0 ~ FormCatalog.MaxLevel
    public int Level;

    public PlayerData(Guid id, Action<Guid> onDestroyed)
    {
        _id = id;
        _onDestroyed = onDestroyed;
    }

    public FormDefinition Form => FormCatalog.Get(FormId);

    // 기본 무기로 되돌리고 강화를 없앤다.
    public void ResetForm()
    {
        FormId = FormCatalog.BaseForms[PlayerIndex].Id;
        Level = 0;
    }

    public void SetForm(string formId, bool keepLevel)
    {
        FormId = formId;
        if (!keepLevel) Level = 0;
    }

    public void Upgrade()
    {
        if (Level < FormCatalog.MaxLevel) Level++;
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
