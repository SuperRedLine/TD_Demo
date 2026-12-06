using UnityEngine;

public class ObjectPoolBase : MonoBehaviour
{
    private bool m_isPooled;

    public bool IsPooled { get => m_isPooled; }

    private int m_generation;

    public int Generation => m_generation;

    private void Awake()
    {
        m_generation = 0;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void MarkPooled(bool isPooled) 
    {
        m_isPooled = isPooled;
        m_generation++;
    }
}
