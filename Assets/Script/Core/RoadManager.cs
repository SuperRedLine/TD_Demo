using System.Collections.Generic;
using UnityEngine;

public class RoadManager : MonoBehaviour
{
    public static RoadManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // 可选的新路径。字段留空时继续使用场景原先配置的 m_Road。
    [SerializeField] private WaypointPath waypointPath;

    public List<GameObject> m_Road = new List<GameObject>();

    public bool TryGetWaypointPosition(int index, out Vector3 position)
    {
        if (waypointPath != null)
        {
            return waypointPath.TryGetWorldPosition(index, out position);
        }

        // 旧场景保存的是物体引用，直接读取对应物体的世界坐标。
        if (index >= 0 && index < m_Road.Count)
        {
            position = m_Road[index].transform.position;
            return true;
        }

        position = default;
        return false;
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
