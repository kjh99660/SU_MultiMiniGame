using System;
using System.Collections.Generic;

public enum UpdateType
{
    All,
    MenuStateChanged,
    // 매 프레임(Tick). HUD와 잠깐 띄우는 문구가 쓴다.
    Frame
}

public interface IPresenter
{
    void Initialize();
    void UpdateRequest(UpdateType type);
    void Shutdown();
}

public interface IUIView<TModel>
{
    void Show(TModel model);
}

public sealed class GameUISystem
{
    public bool IsInitialized;
    public bool IsMenuOpen;
    public GameUIHelper Views;
    // 잠깐 띄우는 문구(소개, 큰 글자, 말풍선, 아케이드 기록). Flow가 표시를 요청한다.
    public readonly UIFeed Feed = new UIFeed();

    private readonly Dictionary<Type, IPresenter> _presenters = new Dictionary<Type, IPresenter>();

    public void Initialize()
    {
        if (IsInitialized) return;

        Views = new GameUIHelper();
        Views.Initialize();

        // 같은 어셈블리의 Presenter를 한 번 탐색해 전부 등록한 뒤에 초기화한다.
        Type[] types = typeof(GameUISystem).Assembly.GetTypes();
        for (int i = 0; i < types.Length; i++)
        {
            Type type = types[i];
            if (type.IsAbstract || type.IsInterface) continue;
            if (!typeof(IPresenter).IsAssignableFrom(type)) continue;
            if (type.GetConstructor(Type.EmptyTypes) == null) continue;

            _presenters[type] = (IPresenter)Activator.CreateInstance(type);
        }

        IsInitialized = true;

        foreach (IPresenter presenter in _presenters.Values)
        {
            presenter.Initialize();
        }
    }

    public T GetPresenter<T>() where T : class, IPresenter
    {
        if (!IsInitialized) return null;

        return _presenters.TryGetValue(typeof(T), out IPresenter presenter) ? (T)presenter : null;
    }

    public void UpdateRequest<T>(UpdateType type) where T : class, IPresenter
    {
        GetPresenter<T>()?.UpdateRequest(type);
    }

    private void UpdateRequestAll(UpdateType type)
    {
        if (!IsInitialized) return;

        foreach (IPresenter presenter in _presenters.Values)
        {
            presenter.UpdateRequest(type);
        }
    }

    public void Tick(float deltaTime)
    {
        if (!IsInitialized) return;

        // 일시정지(메뉴) 중에는 문구 타이머도 멈춘다.
        if (!IsMenuOpen) Feed.Tick(deltaTime);
        UpdateRequestAll(UpdateType.Frame);
    }

    public void ToggleMenu()
    {
        if (!IsInitialized) return;

        IsMenuOpen = !IsMenuOpen;
        UpdateRequestAll(UpdateType.MenuStateChanged);
    }

    public void UnbindScene()
    {
        if (!IsInitialized || !IsMenuOpen) return;

        IsMenuOpen = false;
        UpdateRequestAll(UpdateType.MenuStateChanged);
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        foreach (IPresenter presenter in _presenters.Values)
        {
            presenter.Shutdown();
        }

        _presenters.Clear();
        IsInitialized = false;
        IsMenuOpen = false;
        Feed.Clear();

        Views.Shutdown();
        Views = null;
    }
}
