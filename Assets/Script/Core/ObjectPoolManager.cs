using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObjectPoolManager : MonoBehaviour
{
    public static ObjectPoolManager Instance { get; private set; }
    public ObjectPool<BulletBehaviour> BulletPool { get => m_bulletPool;  }
    public ObjectPool<EnemyBehaviour> EnemyPool { get => m_enemyPool; }

    private ObjectPool<BulletBehaviour> m_bulletPool;

    private ObjectPool<EnemyBehaviour> m_enemyPool;

    public BulletBehaviour _bulletPre;

    public EnemyBehaviour _enemyPre;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (_bulletPre == null || _enemyPre == null)
        {
            Debug.LogError("对象池预制体未赋值");
            return;
        }
        m_bulletPool = new ObjectPool<BulletBehaviour>();
        m_enemyPool = new ObjectPool<EnemyBehaviour>();
        m_bulletPool._Pre = _bulletPre;
        m_enemyPool._Pre = _enemyPre;

        Instance = this;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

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
}


public class ObjectPool<T> where T : ObjectPoolBase 
{
    public T _Pre;

    private Vector3 max = new Vector3(9999, 9999, 9999);

    private Stack<T> m_pool = new Stack<T>();

    public void Push(T item)
    {
        if (item == null || item.IsPooled) return;
        item.StopAllCoroutines();
        item.MarkPooled(true);
        item.gameObject.SetActive(false);
        m_pool.Push(item);
    }

    public T Pop() 
    {
        if (m_pool.Count > 0)
        {
            T item = m_pool.Pop();
            item.gameObject.SetActive(true);
            item.MarkPooled(false);
            return item;
        }
        else
        {
            T item = GameObject.Instantiate(_Pre, max, Quaternion.identity);
            return item;
        }
    }
}