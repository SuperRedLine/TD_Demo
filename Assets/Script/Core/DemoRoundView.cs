using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>把塔位点击、HUD 和回合控制器连接起来。塔位与界面引用由可玩场景提供。</summary>
[DisallowMultipleComponent]
public sealed class DemoRoundView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private DemoRoundController roundController;
    [SerializeField] private TowerBehaviour tower;
    [SerializeField] private Renderer slotRenderer;
    [SerializeField] private Collider slotCollider;
    [SerializeField] private Text lifeLabel;
    [SerializeField] private Text statusLabel;
    [SerializeField] private Button actionButton;
    [SerializeField] private Text actionLabel;

    private bool towerPlaced;
    private int displayedLife = -1;
    private DemoRoundController.RoundState displayedState;

    // 场景里的塔初始隐藏。部署时直接启用这一座，保留原有的炮口、索敌和投射物逻辑。
    private void Start()
    {
        actionButton.onClick.AddListener(OnActionClicked);
        RefreshHud();
    }

    // 回合只在状态或生命变化时刷新文字，避免每帧拼接 HUD 字符串。
    private void LateUpdate()
    {
        if (displayedLife != roundController.Life || displayedState != roundController.State)
        {
            RefreshHud();
        }
    }

    private void OnDestroy()
    {
        if (actionButton != null)
        {
            actionButton.onClick.RemoveListener(OnActionClicked);
        }
    }

    /// <summary>由相机的物理射线接收塔位点击。只响应左键。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            TryPlaceTower();
        }
    }

    /// <summary>准备阶段只允许部署一次。部署完成后隐藏塔位并开放开波按钮。</summary>
    public bool TryPlaceTower()
    {
        if (towerPlaced || roundController.State != DemoRoundController.RoundState.Ready)
        {
            return false;
        }

        towerPlaced = true;
        slotCollider.enabled = false;
        slotRenderer.enabled = false;
        tower.gameObject.SetActive(true);
        RefreshHud();
        return true;
    }

    // 同一个按钮先开波、结算后重开。逻辑再检查一次状态，防止连点或外部调用绕过 UI。
    private void OnActionClicked()
    {
        switch (roundController.State)
        {
            case DemoRoundController.RoundState.Ready when towerPlaced:
                roundController.TryStartRound();
                RefreshHud();
                break;
            case DemoRoundController.RoundState.Won:
            case DemoRoundController.RoundState.Lost:
                actionButton.interactable = false;
                roundController.RestartRound();
                break;
        }
    }

    // 塔位先于波次开放。只有准备完毕或已经结算时，主按钮才接受操作。
    private void RefreshHud()
    {
        displayedLife = roundController.Life;
        displayedState = roundController.State;
        lifeLabel.text = $"BASE LIFE  {displayedLife}";
        switch (displayedState)
        {
            case DemoRoundController.RoundState.Ready:
                statusLabel.text = towerPlaced ? "Tower ready. Start the wave." : "Click the blue tile to deploy a tower.";
                actionLabel.text = "Start wave";
                actionButton.interactable = towerPlaced;
                break;
            case DemoRoundController.RoundState.Running:
                statusLabel.text = "Wave in progress";
                actionLabel.text = "Wave in progress";
                actionButton.interactable = false;
                break;
            default:
                // 结算后立即停塔，避免上一局还往残留的目标继续开火。
                tower.enabled = false;
                statusLabel.text = displayedState == DemoRoundController.RoundState.Won ? "Victory" : "Defeat";
                actionLabel.text = "Play again";
                actionButton.interactable = true;
                break;
        }
    }
}
