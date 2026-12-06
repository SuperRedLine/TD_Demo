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

    private GameObject m_curRoad;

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
            if (m_roadID < RoadManager.Instance.m_Road.Count)
            {
                m_curRoad = RoadManager.Instance.m_Road[m_roadID];
                m_target = m_curRoad.GetComponent<Transform>().position;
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
            EnemyManager.Instance.ReleaseEnemy(this);
        }
    }

    private void ReachedGoal()
    {
        EnemyManager.Instance.ReleaseEnemy(this);
    }
}
