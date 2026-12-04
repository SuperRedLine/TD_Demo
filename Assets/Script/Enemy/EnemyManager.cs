using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    public static EnemyManager Instance { get; private set; }

    private List<GameObject> m_enemiesObjList = new List<GameObject>();

    private List<EnemyBehaviour> m_enemiesList = new List<EnemyBehaviour>();

    public List<EnemyBehaviour> EnemiesList => m_enemiesList;

    public string m_enemyTag = "Enemy";

    private int m_nextIndex;
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(Instance);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        m_nextIndex = 0;
        GameObject.FindGameObjectsWithTag(m_enemyTag, m_enemiesObjList);
        EnemyBehaviour enemy;
        foreach (var item in m_enemiesObjList)
        {
            if (item.TryGetComponent<EnemyBehaviour>(out enemy))
            {
                m_enemiesList.Add(enemy);
                enemy.Initialize(m_nextIndex);
                m_nextIndex++;
            }
        }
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
        enemy.Health = Mathf.Max(0, enemy.Health - damage);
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
}
