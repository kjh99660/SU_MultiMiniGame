public sealed class SidePanelPresenter : IPresenter
{
    private IUIView<SidePanelModel> _view;

    public void Initialize()
    {
        _view = Main.Instance.UI.Views.SidePanel;
        UpdateRequest(UpdateType.All);
    }

    public void UpdateRequest(UpdateType type)
    {
        if (_view == null) return;
        if (type != UpdateType.All) return;

        _view.Show(new SidePanelModel());
    }

    public void Shutdown()
    {
        _view = null;
    }
}
