using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Pipeline.Scripting;
using UnityEngine;

/// <summary>
/// 敌人管理器：负责敌人的生成、存活列表维护、索敌查询与回收。
///
/// 在原有「进场自动刷一波压测敌人」的基础上，额外对外提供三个能力，
/// 供 <see cref="DemoRoundController"/> 判定胜负：
/// 1) 手动开一波：<see cref="TryStartWave"/>；
/// 2) 两个独立状态：<see cref="IsSpawning"/> / <see cref="AllSpawned"/> 与 <see cref="AliveCount"/>；
/// 3) 回收事件：<see cref="EnemyReleased"/>，携带「是否漏怪」。
///
/// 兼容性约定：
/// - 场景里没有 <see cref="DemoRoundController"/> 时，保持原有自动刷怪行为不变（压测用）。
/// - 场景里存在控制器时，进场不刷怪，完全由控制器手动开波。
/// </summary>
public class EnemyManager : MonoBehaviour
{
    /// <summary>单例，场景内唯一。</summary>
    public static EnemyManager Instance { get; private set; }

    // 存活敌人的 GameObject 列表，与 m_enemiesList 一一对应，用于快速的存在性判断。
    private List<GameObject> m_enemiesObjList = new List<GameObject>();

    // 存活敌人的行为列表。索敌与存活计数都以这份列表为准。
    private List<EnemyBehaviour> m_enemiesList = new List<EnemyBehaviour>();

    /// <summary>当前存活敌人列表（只读用途：索敌、UI 统计）。</summary>
    public List<EnemyBehaviour> EnemiesList => m_enemiesList;

    public string m_enemyTag = "Enemy";

    // 下一次生成时使用的敌人序号，用于排查问题。
    private int m_nextIndex;

    /// <summary>生成间隔（秒）。压测模式与手动开波共用。</summary>
    public float m_interval;

    /// <summary>压测模式的单波数量（仅自动刷怪时使用）。</summary>
    public int m_enemyNum;

    /// <summary>敌人初始血量。</summary>
    [Min(10)] public int m_enemyHealth;

    /// <summary>敌人预制体来源（实际从对象池取，这里用于池的初始化与判空）。</summary>
    public EnemyBehaviour enemyPre;

    /// <summary>出生点。</summary>
    public Vector3 m_spawnPoint;

    /// <summary>出生朝向。</summary>
    public Vector3 m_spawnRotate;

    // 缓存生成间隔对象，避免每次生成都分配一个新的 WaitForSeconds。
    private WaitForSeconds m_wait;

    /// <summary>
    /// 进场后是否自动开刷（原有压测行为）。默认 true，保证没有控制器的场景行为不变。
    /// 只要场景里存在 <see cref="DemoRoundController"/>，即使为 true 也不会自动刷怪。
    /// </summary>
    [SerializeField] private bool autoSpawn = true;

    // 本波生成协程是否还在跑。
    private bool m_isSpawning;

    // 本波是否已经把配置的敌人全部生成完毕。
    // 注意：这与「场上是否还有存活」是两个独立状态，不能互相推导。
    private bool m_allSpawned;

    // 是否被要求停止后续生成（终局时由控制器调用）。
    private bool m_stopRequested;

    /// <summary>本波是否正在生成中。</summary>
    public bool IsSpawning => m_isSpawning;

    /// <summary>
    /// 本波是否已全部生成完毕。
    /// 生成完毕不代表场上已清空：刷怪过程中场上可能是空的，但不等于打完了。
    /// </summary>
    public bool AllSpawned => m_allSpawned;

    /// <summary>当前存活敌人数量。与「是否生成完毕」相互独立。</summary>
    public int AliveCount => m_enemiesList.Count;

    /// <summary>
    /// 敌人被回收时触发。第一个参数是被回收的敌人，第二个参数表示它是否属于「漏怪」（走到终点）。
    ///
    /// 触发时机固定在该敌人已经从存活列表移除之后，因此订阅方在事件里读到的
    /// <see cref="AliveCount"/> 已经是移除之后的最新值。
    /// </summary>
    public event Action<EnemyBehaviour, bool> EnemyReleased;

    /// <summary>
    /// 本波全部生成完毕时触发。
    /// 用于覆盖「最后一只生成完时场上已经空了」这类边界：此时不会再有回收事件来驱动判定。
    /// </summary>
    public event Action WaveSpawnFinished;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        m_nextIndex = 0;
        if (enemyPre == null)
            return;

        // 两种情况跳过自动刷怪：
        // 1) 手动关掉了 autoSpawn；
        // 2) 场景里存在可玩控制器——由它手动开波，进场不能刷怪。
        // 其余情况保持原有压测行为完全不变。
        if (!autoSpawn || DemoRoundController.HasActiveController)
            return;

        StartCoroutine(CreateEnemies());
    }

    // Update is called once per frame
    void Update()
    {

    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// 由控制器调用：手动开始一波生成。
    ///
    /// 启动协程之前先做前置校验，避免两类静默错误：
    /// 1) 对象池缺失时，SpawnOne 会逐只跳过，场上一只敌人都没有，
    ///    最终被误判成「全部生成完毕且已清空」→ 直接判胜；
    /// 2) 路径为空时，EnemyBehaviour 第一次取路点就失败并走「到达终点」，
    ///    于是每一只都变成漏怪，生命被瞬间扣光 → 直接判负。
    ///
    /// 配置非法时一律返回 false，由控制器回滚到 Ready 状态，并打印明确原因。
    /// </summary>
    /// <param name="count">本波数量。</param>
    /// <returns>false 表示没有真正开始（配置非法 / 正在生成中）。</returns>
    public bool TryStartWave(int count)
    {
        // 没有配置敌人预制体，无法生成。
        if (enemyPre == null)
        {
            Debug.LogError("[EnemyManager] 开波失败：未配置敌人预制体 enemyPre。", this);
            return false;
        }

        // 已经在生成中：连续点击不会重复开波（这是正常拦截，不打印错误）。
        if (m_isSpawning)
            return false;

        // 空出生配置：不启动协程。这里不把 AllSpawned 置位，
        // 避免留下「已全部生成」的假状态被后续判定误用。
        if (count <= 0)
        {
            Debug.LogError($"[EnemyManager] 开波失败：波次数量 {count} 非法，必须大于 0。", this);
            return false;
        }

        // 对象池未就绪：一开波就会静默跳过所有敌人，最后被判成胜利。
        if (ObjectPoolManager.Instance == null || ObjectPoolManager.Instance.EnemyPool == null)
        {
            Debug.LogError("[EnemyManager] 开波失败：对象池未就绪（ObjectPoolManager 或其 EnemyPool 为空）。", this);
            return false;
        }

        // 路径未就绪：每只敌人一出场就会被当成漏怪。
        if (RoadManager.Instance == null)
        {
            Debug.LogError("[EnemyManager] 开波失败：场景中没有 RoadManager。", this);
            return false;
        }

        // 用「索引 0 能否取到世界坐标」来判断路径上至少有一个可用路点。
        // 这样不必改动 RoadManager / WaypointPath 的接口。
        if (!RoadManager.Instance.TryGetWaypointPosition(0, out _))
        {
            Debug.LogError("[EnemyManager] 开波失败：路径上没有可用路点（至少需要一个）。", this);
            return false;
        }

        EnsureWait();
        StartCoroutine(SpawnWaveRoutine(count));
        return true;
    }

    /// <summary>
    /// 要求停止后续生成。终局时调用，避免结算之后还有敌人被补出来。
    /// 已经生成的敌人不会被影响。
    /// </summary>
    public void StopSpawning()
    {
        m_stopRequested = true;
    }

    public bool AddEnemy(EnemyBehaviour enemy)
    {
        if (enemy == null || enemy.tag != m_enemyTag || m_enemiesObjList.Contains(enemy.gameObject) || m_enemiesList.Contains(enemy))
        {
            return false;
        }
        m_enemiesObjList.Add(enemy.gameObject);
        m_enemiesList.Add(enemy);
        return true;
    }

    public bool ContainsEnemy(EnemyBehaviour enemy)
    {
        if (enemy == null || enemy.tag != m_enemyTag)
        {
            return false;
        }
        return m_enemiesList.Contains(enemy);
    }

    public bool DeleteEnemy(EnemyBehaviour enemy)
    {
        if (enemy == null || enemy.tag != m_enemyTag || !m_enemiesObjList.Contains(enemy.gameObject) || !m_enemiesList.Contains(enemy))
        {
            return false;
        }
        m_enemiesObjList.Remove(enemy.gameObject);
        m_enemiesList.Remove(enemy);
        return true;
    }

    public void DamageEnemy(EnemyBehaviour enemy, int damage)
    {
        if (enemy == null || damage < 0 || enemy.State == EnemyBehaviour.EnemyState.Dead)
            return;

        int before = enemy.Health;
        enemy.Health = Mathf.Max(0, enemy.Health - damage);

        //Debug.Log($"命中 idx={enemy.m_index} 血 {before}->{enemy.Health} " +
        //          $"可见={enemy.gameObject.activeInHierarchy} 在列表={ContainsEnemy(enemy)}");
    }

    public EnemyBehaviour GetNearestEnemy(GameObject obj,float range) 
    {
        EnemyBehaviour enemy = null;
        float distance = float.MaxValue;
        Vector3 origin = obj.transform.position;
        foreach (var item in m_enemiesList)
        {
            float temp = (item.transform.position - origin).sqrMagnitude;
            if (temp < range * range && temp < distance)
            {
                enemy = item;
                distance = temp;
            }
        }
        return enemy;
    }

    /// <summary>
    /// 压测模式的自动刷怪入口：沿用原有字段 m_enemyNum，行为与改造前一致。
    /// </summary>
    private IEnumerator CreateEnemies()
    {
        yield return SpawnWaveRoutine(m_enemyNum);
    }

    /// <summary>
    /// 一波生成的实际流程。
    /// 每只之间等待 m_interval；最后一只之后不再等待，
    /// 否则 <see cref="AllSpawned"/> 会被推迟一个间隔，可能出现
    /// 「场上已经清空但还没判胜」的空档。
    /// </summary>
    /// <param name="count">本波数量。</param>
    private IEnumerator SpawnWaveRoutine(int count)
    {
        m_isSpawning = true;
        m_allSpawned = false;
        m_stopRequested = false;

        for (int i = 0; i < count; i++)
        {
            // 终局后不再补人。
            if (m_stopRequested)
            {
                m_isSpawning = false;
                yield break;
            }

            SpawnOne();

            // 最后一只不等待，让「生成完毕」及时置位。
            if (i < count - 1)
                yield return EnsureWait();
        }

        m_isSpawning = false;
        m_allSpawned = true;

        // 生成完毕时可能场上已经没有敌人（例如全部被秒或全部漏掉），
        // 这种情况没有回收事件来驱动判定，必须在这里主动通知一次。
        WaveSpawnFinished?.Invoke();
    }

    /// <summary>
    /// 从对象池取一只敌人并初始化。池或预制体缺失时静默跳过，
    /// 保证生成流程不会因为单个对象取不到而整体中断。
    /// </summary>
    private void SpawnOne()
    {
        if (ObjectPoolManager.Instance == null || ObjectPoolManager.Instance.EnemyPool == null)
            return;

        EnemyBehaviour enemy = ObjectPoolManager.Instance.EnemyPool.Pop();
        if (enemy == null)
            return;

        enemy.Initialize(m_nextIndex, m_spawnPoint, m_spawnRotate, m_enemyHealth);
        m_nextIndex++;
        AddEnemy(enemy);
    }

    /// <summary>惰性创建间隔对象，避免每次生成都分配。</summary>
    private WaitForSeconds EnsureWait()
    {
        if (m_wait == null)
            m_wait = new WaitForSeconds(Mathf.Max(0f, m_interval));

        return m_wait;
    }

    /// <summary>兼容旧调用：不区分漏怪时按「击杀」处理，不扣生命。</summary>
    public void ReleaseEnemy(EnemyBehaviour enemy)
    {
        ReleaseEnemy(enemy, false);
    }

    /// <summary>
    /// 回收敌人。执行顺序固定为：移出存活列表 → 入池 → 抛事件。
    ///
    /// 这个顺序是胜负判定的关键：
    /// - 先移除，保证订阅方在事件里读到的最新 <see cref="AliveCount"/> 已经扣除该敌人；
    /// - 再抛事件，保证「漏怪扣血」发生在「判断场上是否清空」之前，
    ///   从而让「最后一只正好漏怪」时先判失败、而不是先判胜利。
    /// </summary>
    /// <param name="enemy">要回收的敌人。</param>
    /// <param name="leaked">是否属于漏怪（走到终点）。击杀传 false。</param>
    public void ReleaseEnemy(EnemyBehaviour enemy, bool leaked)
    {
        if (enemy == null)
            return;

        // 只有仍在存活列表里的敌人才算一次有效回收。
        // 直接忽略重复回收，避免重复入池和重复结算。
        if (!DeleteEnemy(enemy))
            return;

        if (ObjectPoolManager.Instance != null && ObjectPoolManager.Instance.EnemyPool != null)
        {
            ObjectPoolManager.Instance.EnemyPool.Push(enemy);
        }

        EnemyReleased?.Invoke(enemy, leaked);
    }
}
