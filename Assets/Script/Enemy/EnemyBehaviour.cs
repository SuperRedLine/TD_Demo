using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyBehaviour : ObjectPoolBase
{
    public enum EnemyState 
    {
        Idle,
        Moving,
        ReachedGoal,
        Dead,
        Error,
    };

    private int m_roadID;
    private Vector3 m_target;

    private EnemyState m_state;

    public float m_speed;

    public int m_index;

    private int m_health;

    public EnemyState State { get => m_state; }
    public int Health { get => m_health;
        set 
        {
            if (m_health == value)
            {
                return;
            }
            m_health = value;
            HealthChangedAction?.Invoke();
        } 
    }

    private event Action HealthChangedAction;

    public string m_enemyTag = "Enemy";

    private void OnEnable()
    {
        HealthChangedAction += HealthChanged;
    }

    private void OnDisable()
    {
        HealthChangedAction -= HealthChanged;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        if (m_state == EnemyState.Error)
        {
            return;
        }
        else if (m_state == EnemyState.Idle)
        {
            // RoadManager 负责选择路点来源。索引超出范围时，敌人进入到达终点状态。
            if (RoadManager.Instance.TryGetWaypointPosition(m_roadID, out m_target))
            {
                m_state = EnemyState.Moving;
            }
            else
            {
                m_state = EnemyState.ReachedGoal;
                ReachedGoal();
            }
        }
        else if (m_state == EnemyState.Moving)
        {
            Vector3 curPos = transform.position;
            Vector3 distance = m_target - curPos;
            if (distance.sqrMagnitude > 0.05f * 0.05f)
            {
                transform.position = Vector3.MoveTowards(curPos, m_target, Time.deltaTime * m_speed);
            }
            else
            {
                transform.position = m_target;
                // 到达当前目标后，下一次进入 Idle 时再读取下一个路点。
                m_roadID++;
                m_state = EnemyState.Idle;
            }
        }
        else if (m_state == EnemyState.Dead)
        {

        }
        else if (m_state == EnemyState.ReachedGoal)
        {

        }
    }


    public void Initialize(int index,Vector3 pos,Vector3 rotate, int health) 
    {
        m_index = index;
        transform.position = pos;
        transform.eulerAngles = rotate;
        m_health = health;
        tag = m_enemyTag;

        if (RoadManager.Instance == null )
        {
            Debug.LogError("未找到道路");
            m_state = EnemyState.Error;
            return;
        }
        m_roadID = 0;
        m_state = EnemyState.Idle;
    }


    private void HealthChanged() 
    {
        //Debug.Log(m_index + ".." + m_health);
        if (m_health == 0)
        {
            m_state = EnemyState.Dead;

            // 击杀回收：不扣生命，因此 leaked 传 false。
            // 管理器会以「非漏怪」处理，控制器不会扣血。
            if (EnemyManager.Instance != null)
            {
                EnemyManager.Instance.ReleaseEnemy(this, false);
            }
        }
    }

    /// <summary>
    /// 走到最后一个路点之后触发。
    /// 这条路径代表「漏怪」：必须显式告诉管理器 leaked = true，
    /// 由控制器扣 1 点生命，再判断是否失败。
    /// </summary>
    private void ReachedGoal()
    {
        if (EnemyManager.Instance != null)
        {
            EnemyManager.Instance.ReleaseEnemy(this, true);
        }
    }
}
