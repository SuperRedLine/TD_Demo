using System;
using UnityEngine;

public class BulletBehaviour : ObjectPoolBase
{
    private float m_speed;

    private EnemyBehaviour m_target;
    private int m_damage;

    private float m_life;

    private Vector3 m_targetPos;

    private int m_targetGeneration;

    public void Initialize(EnemyBehaviour enemy, int damage,Vector3 pos,Vector3 rotate, float speed = 5f, float lifeTime = 2f)
    {
        m_target = enemy;
        m_damage = damage;
        transform.position = pos;
        transform.eulerAngles = rotate;
        m_speed = speed;
        m_targetPos = enemy.transform.position;
        m_life = lifeTime;
        m_targetGeneration = enemy.Generation;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
    }

    // Update is called once per frame
    void Update()
    {
        if (m_life <= 0)
        {
            if (ObjectPoolManager.Instance != null && ObjectPoolManager.Instance.BulletPool != null)
            {
                ObjectPoolManager.Instance.BulletPool.Push(this);
            }
            return;
        }
        m_life -= Time.deltaTime;
        bool sameTarge = false;
        if (m_target && !m_target.IsPooled && m_targetGeneration == m_target.Generation)
        {
            sameTarge = true;
            m_targetPos = m_target.transform.position;
        }
        if ((transform.position - m_targetPos).sqrMagnitude < 0.2f * 0.2f)
        {
            if (sameTarge)
            {
                EnemyManager.Instance.DamageEnemy(m_target, m_damage);
            }
            if (ObjectPoolManager.Instance != null && ObjectPoolManager.Instance.BulletPool != null)
            {
                ObjectPoolManager.Instance.BulletPool.Push(this);
            }
            return;
        }
        transform.position = Vector3.MoveTowards(transform.position, m_targetPos, m_speed * Time.deltaTime);
    }
}
