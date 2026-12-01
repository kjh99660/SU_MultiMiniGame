using UnityEngine;

// 표시 항목이 정해지면 필드를 추가한다.
public struct SidePanelModel
{
}

// 런 내내 화면 왼쪽에 고정되는 정보 영역. 프리팹은 Resources/UI/SidePanel에 있다.
public sealed class SidePanelView : MonoBehaviour, IUIView<SidePanelModel>
{
    private ICommandQueue _commands;

    public void Initialize(ICommandQueue commands)
    {
        _commands = commands;
    }

    public void Show(SidePanelModel model)
    {
        gameObject.SetActive(true);
    }
}
