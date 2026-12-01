using System;
using System.Collections.Generic;

public enum GameObjectType
{
    Player
}

public interface IGameDataObject
{
    Guid GetId();
    GameObjectType GetObjectType();
    void Release();
}

public interface IGameObjectFactory
{
    GameObjectType ObjectType { get; }
    IGameDataObject Create(Guid id, Action<Guid> onDestroyed);
}

public sealed class GameDataSystem
{
    public bool IsInitialized;

    private readonly Dictionary<Guid, IGameDataObject> _objects = new Dictionary<Guid, IGameDataObject>();
    private readonly Dictionary<GameObjectType, IGameObjectFactory> _factories = new Dictionary<GameObjectType, IGameObjectFactory>();

    public int ObjectCount => _objects.Count;

    public void Initialize()
    {
        if (IsInitialized) return;

        AddFactory(new PlayerDataFactory());
        IsInitialized = true;
    }

    private void AddFactory(IGameObjectFactory factory)
    {
        _factories[factory.ObjectType] = factory;
    }

    public IGameDataObject Create(GameObjectType type)
    {
        if (!IsInitialized) return null;
        if (!_factories.TryGetValue(type, out IGameObjectFactory factory)) return null;

        Guid id = Guid.NewGuid();
        while (id == Guid.Empty || _objects.ContainsKey(id))
        {
            id = Guid.NewGuid();
        }

        IGameDataObject instance = factory.Create(id, OnObjectDestroyed);
        if (instance == null) return null;

        if (instance.GetId() != id || instance.GetObjectType() != type)
        {
            instance.Release();
            return null;
        }

        _objects[id] = instance;
        return instance;
    }

    public bool TryGet(Guid id, out IGameDataObject instance)
    {
        instance = null;
        if (!IsInitialized) return false;

        return _objects.TryGetValue(id, out instance);
    }

    public bool Register(IGameDataObject instance)
    {
        if (!IsInitialized || instance == null) return false;

        Guid id = instance.GetId();
        if (id == Guid.Empty || _objects.ContainsKey(id)) return false;

        _objects[id] = instance;
        return true;
    }

    // 등록된 참조가 같을 때만 해제한다.
    public bool Unregister(Guid id, IGameDataObject instance)
    {
        if (!_objects.TryGetValue(id, out IGameDataObject registered)) return false;
        if (!ReferenceEquals(registered, instance)) return false;

        return _objects.Remove(id);
    }

    public bool Remove(Guid id)
    {
        if (!_objects.TryGetValue(id, out IGameDataObject instance)) return false;

        _objects.Remove(id);
        instance.Release();
        return true;
    }

    public void Clear()
    {
        Guid[] ids = new Guid[_objects.Count];
        _objects.Keys.CopyTo(ids, 0);

        for (int i = 0; i < ids.Length; i++)
        {
            Remove(ids[i]);
        }
    }

    // 객체가 스스로 Release된 경우 등록부에서 뺀다.
    private void OnObjectDestroyed(Guid id)
    {
        _objects.Remove(id);
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        Clear();
        _factories.Clear();
        IsInitialized = false;
    }
}
