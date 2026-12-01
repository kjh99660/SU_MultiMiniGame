using System;
using System.Collections.Generic;

public enum UpdateType
{
    All,
    MenuStateChanged,
    PopUpChanged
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
    public string PopUpMessage;
    public GameUIHelper Views;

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

    public void Tick()
    {
        if (!IsInitialized) return;

        // 프레임 단위 UI 처리 자리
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

    // null이나 빈 문자열이면 팝업을 닫는다.
    public void ShowPopUp(string message)
    {
        if (!IsInitialized) return;

        PopUpMessage = message;
        UpdateRequest<PopUpPresenter>(UpdateType.PopUpChanged);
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
        PopUpMessage = null;

        Views.Shutdown();
        Views = null;
    }
}
