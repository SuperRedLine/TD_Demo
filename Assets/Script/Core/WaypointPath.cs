using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WaypointPath : MonoBehaviour
{
    // 第 0 位对应 Unity 的 Default Layer，用于筛选可点击的地面。
    [SerializeField] private LayerMask groundLayers = 1;
    // 数组下标对应子节点的排列顺序，坐标以路径根节点为参照。
    [SerializeField, HideInInspector] private Vector3[] localPositions = Array.Empty<Vector3>();

    public LayerMask GroundLayers => groundLayers;

    // 用根节点当前的变换计算世界坐标，让路径跟随根节点移动、旋转和缩放。
    public Vector3[] GetWorldPositions()
    {
        var worldPositions = new Vector3[localPositions.Length];
        for (int i = 0; i < localPositions.Length; i++)
        {
            worldPositions[i] = transform.TransformPoint(localPositions[i]);
        }

        return worldPositions;
    }

    // 敌人每次只需要一个目标点，按下标读取可以省去分配整个数组。
    public bool TryGetWorldPosition(int index, out Vector3 position)
    {
        if (index >= 0 && index < localPositions.Length)
        {
            position = transform.TransformPoint(localPositions[index]);
            return true;
        }

        position = default;
        return false;
    }
}
