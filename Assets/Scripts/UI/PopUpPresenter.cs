public sealed class PopUpPresenter : IPresenter
{
    private IUIView<PopUpModel> _view;

    public void Initialize()
    {
        _view = Main.Instance.UI.Views.PopUp;
        UpdateRequest(UpdateType.All);
    }

    public void UpdateRequest(UpdateType type)
    {
        if (_view == null) return;
        if (type != UpdateType.All && type != UpdateType.PopUpChanged) return;

        _view.Show(new PopUpModel { Message = Main.Instance.UI.PopUpMessage });
    }

    public void Shutdown()
    {
        _view = null;
    }
}
