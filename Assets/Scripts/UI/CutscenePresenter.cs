// 인트로·아웃트로 컷씬 화면. 매 프레임 Flow의 CutsceneFlow를 읽어 CutsceneModel을 만든다.
public sealed class CutscenePresenter : IPresenter
{
    private IUIView<CutsceneModel> _view;

    public void Initialize()
    {
        _view = Main.Instance.UI.Views?.Cutscene;
        UpdateRequest(UpdateType.All);
    }

    public void UpdateRequest(UpdateType type)
    {
        if (_view == null) return;
        if (type != UpdateType.All && type != UpdateType.Frame) return;

        _view.Show(Build());
    }

    public void Shutdown()
    {
        _view = null;
    }

    public static CutsceneModel Build()
    {
        CutsceneModel model = default;
        GameFlowSystem flow = Main.Instance.Flow;
        if (flow == null || !flow.IsInitialized || flow.Phase != GamePhase.Cutscene) return model;

        CutsceneFlow cutscene = flow.Cutscene;
        CutsceneShot shot = cutscene.Shot;
        if (shot == null) return model;

        CutsceneShot[] shots = cutscene.Shots;
        model.Visible = true;
        model.ShotKey = (int)cutscene.Kind * 100 + cutscene.Page;
        model.ShotId = shot.Id;
        model.Art = shot.Art;
        model.Backdrop = shot.Backdrop;
        model.Overlay = shot.Overlay;
        model.Place = shot.Scene;
        model.Speaker = shot.Who;
        model.Role = shot.Role;
        model.Line = shot.Line;
        model.Title = shot.Title != null && !string.IsNullOrEmpty(cutscene.Subtitle) ? shot.Title + "\n" + cutscene.Subtitle : shot.Title;
        model.Page = cutscene.Page;
        model.PageCount = shots.Length;
        model.Progress = cutscene.Progress;
        model.Elapsed = cutscene.Elapsed;
        model.Fade = cutscene.Fade >= 0f ? cutscene.Fade / CutsceneFlow.TitleFade : 0f;
        model.Spell = cutscene.IsCast;
        if (shot.Title != null) model.Continue = "SPACE / ENTER  처음으로";
        else if (cutscene.IsCast && cutscene.Elapsed < CutsceneFlow.SpellSpawn) model.Continue = "SPACE / ENTER  변신 보기";
        else model.Continue = cutscene.Page == shots.Length - 1 ? "SPACE / ENTER  출발" : "SPACE / ENTER  다음";
        return model;
    }
}
