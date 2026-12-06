using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Pipeline.Scripting;
using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    public static EnemyManager Instance { get; private set; }

    private List<GameObject> m_enemiesObjList = new List<GameObject>();

    private List<EnemyBehaviour> m_enemiesList = new List<EnemyBehaviour>();

    public List<EnemyBehaviour> EnemiesList => m_enemiesList;

    public string m_enemyTag = "Enemy";

    private int m_nextIndex;

    public float m_interval;

    public int m_enemyNum;

    [Min(10)]public int m_enemyHealth;

    public EnemyBehaviour enemyPre;

    public Vector3 m_spawnPoint;

    public Vector3 m_spawnRotate;

    private WaitForSeconds m_wait;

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
        m_wait = new WaitForSeconds(m_interval);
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

    private IEnumerator CreateEnemies() 
    {
        if (ObjectPoolManager.Instance == null || ObjectPoolManager.Instance.EnemyPool == null)
            yield break;
        for (int i = 0; i < m_enemyNum; i++)
        {
            EnemyBehaviour enemy = ObjectPoolManager.Instance.EnemyPool.Pop();
            enemy.Initialize(m_nextIndex,m_spawnPoint,m_spawnRotate, m_enemyHealth);
            m_nextIndex++; 
            AddEnemy(enemy);
            yield return m_wait;
        }
    }

    public void ReleaseEnemy(EnemyBehaviour enemy) 
    {
        if (ObjectPoolManager.Instance != null && ObjectPoolManager.Instance.EnemyPool != null)
        {
            ObjectPoolManager.Instance.EnemyPool.Push(enemy);
        }
        DeleteEnemy(enemy);
    }
}
