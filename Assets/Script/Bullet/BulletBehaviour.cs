using UnityEngine;

public class BulletBehaviour : MonoBehaviour
{
    private float m_speed;
    private float m_lifeTime;

    private EnemyBehaviour m_target;
    private int m_damage;

    private float m_life;

    private Vector3 m_targetPos;

    public void Initialize(EnemyBehaviour enemy, int damage, float speed = 5f, float lifeTime = 2f)
    {
        m_target = enemy;
        m_damage = damage;
        m_speed = speed;
        m_lifeTime = lifeTime;
        m_targetPos = enemy.transform.position;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        m_life = m_lifeTime;
    }

    // Update is called once per frame
    void Update()
    {
        if (m_life <= 0 || (m_target == null && (transform.position - m_targetPos).sqrMagnitude < 0.2f * 0.2f))
        {
            Destroy(gameObject);
            return;
        }
        m_life -= Time.deltaTime;
        if (m_target)
        {
            m_targetPos = m_target.transform.position;
        }
        if ((transform.position - m_targetPos).sqrMagnitude < 0.2f * 0.2f)
        {
            if (m_target)
            {
                EnemyManager.Instance.DamageEnemy(m_target, m_damage);
            }
            Destroy(gameObject);
        }
        transform.position = Vector3.MoveTowards(transform.position, m_targetPos, m_speed * Time.deltaTime);
    }
}
