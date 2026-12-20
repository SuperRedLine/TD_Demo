using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 最小可玩闭环的回合控制器。
///
/// 只负责核心逻辑：生命值、回合状态、手动开一波、胜负判定、重开场景。
/// 不负责部署塔、开始按钮和 UI——这些由外部通过下面的公开成员接入：
/// - <see cref="TryStartRound"/>：放塔成功后调用，返回是否真的开始；
/// - <see cref="State"/>：判断当前处于 Ready / Running / Won / Lost；
/// - <see cref="Life"/>：显示剩余生命；
/// - <see cref="RestartRound"/>：结算后重开。
///
/// 判定规则（顺序不可调换）：
/// 1) 漏怪扣 1 点，击杀不扣；
/// 2) 生命归零立即失败；
/// 3) 「全部生成完毕」且「场上无存活」且生命大于 0 才判胜利；
/// 4) 结算只触发一次，结束后不再刷怪。
/// </summary>
public sealed class DemoRoundController : MonoBehaviour
{
    /// <summary>回合状态。</summary>
    public enum RoundState
    {
        /// <summary>已就绪，尚未开波。</summary>
        Ready,

        /// <summary>进行中。</summary>
        Running,

        /// <summary>胜利（已结算，不会再变化）。</summary>
        Won,

        /// <summary>失败（已结算，不会再变化）。</summary>
        Lost,
    }

    /// <summary>初始生命值。默认 3，可在 Inspector 调整。</summary>
    [SerializeField] private int initialLife = 3;

    /// <summary>单波敌人数量。默认 5，可在 Inspector 调整。</summary>
    [SerializeField] private int waveSize = 5;

    // 当前生命值。
    private int m_life;

    // 当前回合状态。
    private RoundState m_state = RoundState.Ready;

    /// <summary>当前回合状态。</summary>
    public RoundState State => m_state;

    /// <summary>当前剩余生命。</summary>
    public int Life => m_life;

    /// <summary>本局单波数量（供 UI 显示）。</summary>
    public int WaveSize => waveSize;

    /// <summary>是否处于可开始状态。是否已经放塔由外层自行判断。</summary>
    public bool CanStart => m_state == RoundState.Ready;

    // 场景内当前生效的控制器。
    // EnemyManager 用它判断「是可玩场景还是压测场景」，从而决定进场要不要自动刷怪。
    private static DemoRoundController s_active;

    /// <summary>
    /// 场景内是否存在可玩控制器。
    /// 存在时 EnemyManager 进场不刷怪，必须由本控制器手动开波。
    /// </summary>
    public static bool HasActiveController => s_active != null;

    private void Awake()
    {
        s_active = this;
        m_life = Mathf.Max(0, initialLife);
        m_state = RoundState.Ready;
    }

    private void Start()
    {
        // EnemyManager.Instance 在它自己的 Awake 里赋值，
        // 而 Start 一定晚于所有 Awake，所以在这里订阅最稳妥。
        Subscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();

        if (s_active == this)
        {
            s_active = null;
        }
    }

    /// <summary>
    /// 开始本局。
    /// </summary>
    /// <returns>
    /// false 表示没有开始：已在进行中或已结算、波次数量非法、场景里没有敌人管理器、
    /// 或者管理器拒绝开波（例如预制体缺失 / 已经在生成中）。
    /// </returns>
    public bool TryStartRound()
    {
        if (m_state != RoundState.Ready)
            return false;

        // 空波没有可玩内容，直接拒绝，避免开始后立刻判胜。
        if (waveSize <= 0)
        {
            Debug.LogError($"[DemoRoundController] 无法开始：waveSize = {waveSize} 非法，必须大于 0。", this);
            return false;
        }

        EnemyManager manager = EnemyManager.Instance;
        if (manager == null)
        {
            Debug.LogError("[DemoRoundController] 无法开始：场景中没有 EnemyManager。", this);
            return false;
        }

        // 先切状态再开波：开波过程可能同步触发「生成完毕」事件，
        // 如果此时状态还是 Ready，那些事件会被判定逻辑忽略。
        m_state = RoundState.Running;

        if (!manager.TryStartWave(waveSize))
        {
            // 开波失败（预制体 / 对象池 / 路径等前置条件不满足）：
            // 回滚到 Ready，保证「配置非法时保持 Ready」，具体原因见 EnemyManager 的日志。
            m_state = RoundState.Ready;

            Debug.LogError("[DemoRoundController] 开波失败，已回滚到 Ready。原因见 EnemyManager 输出的错误日志。", this);

            return false;
        }

        return true;
    }

    /// <summary>
    /// 重开：重新加载当前场景。
    /// 重载后回到「可放塔、生命初始值、未刷怪」的状态。
    /// </summary>
    public void RestartRound()
    {
        Scene scene = SceneManager.GetActiveScene();

        // 场景在 Build Settings 里时用 buildIndex，否则退回用场景名。
        if (scene.buildIndex >= 0)
        {
            SceneManager.LoadScene(scene.buildIndex);
        }
        else
        {
            SceneManager.LoadScene(scene.name);
        }
    }

    /// <summary>订阅敌人管理器的回收与生成完毕事件。</summary>
    private void Subscribe()
    {
        EnemyManager manager = EnemyManager.Instance;
        if (manager == null)
            return;

        manager.EnemyReleased += HandleEnemyReleased;
        manager.WaveSpawnFinished += HandleWaveSpawnFinished;
    }

    /// <summary>退订，避免场景重载或对象销毁后残留回调。</summary>
    private void Unsubscribe()
    {
        EnemyManager manager = EnemyManager.Instance;
        if (manager == null)
            return;

        manager.EnemyReleased -= HandleEnemyReleased;
        manager.WaveSpawnFinished -= HandleWaveSpawnFinished;
    }

    /// <summary>
    /// 敌人被回收。
    /// 事件触发时该敌人已经从存活列表移除，所以这里可以立刻判定本波是否清空。
    /// </summary>
    /// <param name="enemy">被回收的敌人。</param>
    /// <param name="leaked">true 表示漏怪（走到终点），false 表示被击杀。</param>
    private void HandleEnemyReleased(EnemyBehaviour enemy, bool leaked)
    {
        if (m_state != RoundState.Running)
            return;

        // 只有漏怪扣生命，击杀不扣。
        if (leaked)
        {
            m_life = Mathf.Max(0, m_life - 1);
        }

        Evaluate();
    }

    /// <summary>
    /// 本波生成完毕。
    /// 覆盖「最后一只生成完时场上已经空了」的边界：没有回收事件可以驱动判定。
    /// </summary>
    private void HandleWaveSpawnFinished()
    {
        Evaluate();
    }

    /// <summary>
    /// 统一判定。顺序不可调换：
    /// 1) 先看生命是否归零 → 立即失败；
    /// 2) 再看「全部生成」且「场上无存活」→ 胜利。
    ///
    /// 只有 Running 状态才结算，保证终局只触发一次、不会重复结算。
    /// </summary>
    private void Evaluate()
    {
        if (m_state != RoundState.Running)
            return;

        if (m_life <= 0)
        {
            Finish(RoundState.Lost);
            return;
        }

        EnemyManager manager = EnemyManager.Instance;
        if (manager == null)
            return;

        // 两个条件必须同时满足：
        // - AllSpawned：本波已经全部生成完毕（排除「刷怪间隔中场上暂时为空」的假清空）；
        // - AliveCount == 0：场上确实没有存活敌人。
        if (manager.AllSpawned && manager.AliveCount == 0)
        {
            Finish(RoundState.Won);
        }
    }

    /// <summary>结算：锁定状态，并停止后续刷怪。</summary>
    /// <param name="result">结算结果，只允许 Won 或 Lost。</param>
    private void Finish(RoundState result)
    {
        if (m_state != RoundState.Running)
            return;

        m_state = result;

        EnemyManager manager = EnemyManager.Instance;
        if (manager != null)
        {
            manager.StopSpawning();
        }
    }
}
