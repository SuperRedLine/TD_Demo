using System.Collections.Generic;
using UnityEngine;

public class EnemyBehaviour : MonoBehaviour
{
    private enum EnemyState 
    {
        Idle,
        Moving,
        ReachedGoal,
        Dead,
        Error,
    };

    private List<GameObject> m_roadList;
    private Vector3 m_target;

    private EnemyState m_state;

    private GameObject m_curRoad;

    private Transform m_transform;

    public Vector3 m_start;

    public float m_speed;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        m_transform = GetComponent<Transform>();
        m_transform.position = m_start;
        GameObject roadManager = GameObject.Find("RoadManager");
        RoadManager rManager = null;
        if (roadManager == null|| !roadManager.TryGetComponent(out rManager))
        {
            Debug.LogError("未找到道路");
            m_state = EnemyState.Error;
            return;
        }
        m_roadList = new List<GameObject>(rManager.m_Road);
        m_state = EnemyState.Idle;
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
            if (m_roadList.Count > 0)
            {
                m_curRoad = m_roadList[0];
                m_target = m_curRoad.GetComponent<Transform>().position;
                m_state = EnemyState.Moving;
            }
            else
            {
                m_state = EnemyState.ReachedGoal;
            }
        }
        else if (m_state == EnemyState.Moving)
        {
            Vector3 curPos = m_transform.position;
            Vector3 distance = m_target - curPos;
            if (distance.sqrMagnitude > 0.05f * 0.05f)
            {
                //Vector3 nextPos = curPos + distance.normalized * Time.deltaTime * m_speed;
                //if (Vector3.Dot(distance,nextPos - m_target) > 0)
                //{
                //    nextPos = m_target;
                //}
                //m_transform.position = nextPos;

                m_transform.position = Vector3.MoveTowards(curPos, m_target, Time.deltaTime * m_speed);
            }
            else
            {
                m_transform.position = m_target;
                m_roadList.Remove(m_curRoad);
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
}
