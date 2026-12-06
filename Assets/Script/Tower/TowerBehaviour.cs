using System;
using UnityEngine;

public class TowerBehaviour : MonoBehaviour
{
    private enum TowerState 
    {
      Idle,
      Attack,
    };

    public float m_attackRange;

    public float m_attackSpeed;

    public int m_attack;

    private TowerState m_state;
    private float m_attackInterval;

    public Transform m_firePoint;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        m_state = TowerState.Idle;
        m_attackInterval = 0;
    }

    // Update is called once per frame
    void Update()
    {
        if (m_state == TowerState.Idle)
        {
            m_attackInterval = 0;
            if (EnemyManager.Instance == null) return;
            EnemyBehaviour enemy = EnemyManager.Instance.GetNearestEnemy(gameObject, m_attackRange);
            if (enemy != null)
            {
                InitBullet(enemy, m_attack);
                m_state = TowerState.Attack;
            }

        }
        else if (m_state == TowerState.Attack)
        {
            m_attackInterval += Time.deltaTime;
            if (m_attackInterval >= m_attackSpeed)
            {
                m_state = TowerState.Idle;
            }
        }
    }

    private void InitBullet(EnemyBehaviour target,int damage) 
    {
        if (target == null || damage < 0 || ObjectPoolManager.Instance == null || ObjectPoolManager.Instance.BulletPool == null) return;
        BulletBehaviour bullet = ObjectPoolManager.Instance.BulletPool.Pop();
        bullet.Initialize(target, damage,m_firePoint.position,m_firePoint.eulerAngles);
    }
}
