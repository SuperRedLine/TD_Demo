using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class WaypointEditMode
{
    private const string MenuPath = "Tools/路点/编辑模式";
    private const string EnableAction = "开启路点编辑";
    private const string CreateAction = "创建路点";
    private const string MoveAction = "移动路点";
    private const string DeleteAction = "删除路点";

    // 编辑目标在开启模式时固定，选中子路点后仍然操作同一条路径。
    private static WaypointPath activePath;
    private static bool wasToolsHidden;
    private static int dragUndoGroup = -1;

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        if (activePath != null)
        {
            Stop();
            return;
        }

        if (!CanEdit(Selection.activeGameObject))
        {
            return;
        }

        GameObject root = Selection.activeGameObject;
        // 把首次添加组件和导入已有子节点合为一次撤销。
        int undoGroup = BeginUndo(EnableAction);
        activePath = root.GetComponent<WaypointPath>();
        if (activePath == null)
        {
            activePath = Undo.AddComponent<WaypointPath>(root);
        }

        WaypointPathInspector.SyncFromChildren(activePath);
        EndUndo(undoGroup);

        // 编辑时使用自定义手柄，退出时恢复 Unity 原有的工具显示状态。
        wasToolsHidden = Tools.hidden;
        Tools.hidden = true;
        SceneView.duringSceneGui += OnSceneGUI;
        Selection.selectionChanged += SceneView.RepaintAll;
        Undo.undoRedoPerformed += OnUndoRedo;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.hierarchyChanged += CheckActivePath;
        AssemblyReloadEvents.beforeAssemblyReload += Stop;
        Menu.SetChecked(MenuPath, true);
        SceneView.RepaintAll();
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateToggle()
    {
        Menu.SetChecked(MenuPath, activePath != null);
        return activePath != null || CanEdit(Selection.activeGameObject);
    }

    private static bool CanEdit(GameObject root)
    {
        return root != null && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorUtility.IsPersistent(root) && root.scene.IsValid() && root.scene.isLoaded &&
            StageUtility.GetStageHandle(root) == StageUtility.GetMainStageHandle();
    }

    private static void Stop()
    {
        FinishDrag();
        // 解除订阅，避免退出后继续处理 Scene 视图输入。
        SceneView.duringSceneGui -= OnSceneGUI;
        Selection.selectionChanged -= SceneView.RepaintAll;
        Undo.undoRedoPerformed -= OnUndoRedo;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.hierarchyChanged -= CheckActivePath;
        AssemblyReloadEvents.beforeAssemblyReload -= Stop;
        Tools.hidden = wasToolsHidden;
        activePath = null;
        Menu.SetChecked(MenuPath, false);
        SceneView.RepaintAll();
    }

    private static void CheckActivePath()
    {
        if (activePath == null)
        {
            Stop();
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            Stop();
        }
    }

    private static void OnUndoRedo()
    {
        // 撤销和重做会同时恢复层级和序列化数组，这里只重置拖拽状态并刷新视图。
        dragUndoGroup = -1;
        if (activePath == null)
        {
            Stop();
        }
        else
        {
            SceneView.RepaintAll();
        }
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        if (activePath == null || !CanEdit(activePath.gameObject) ||
            StageUtility.GetCurrentStageHandle() != StageUtility.GetMainStageHandle())
        {
            Stop();
            return;
        }

        Event guiEvent = Event.current;
        EventType rawType = guiEvent.rawType;
        Transform root = activePath.transform;
        Transform selected = Selection.activeTransform;
        if (selected != null && selected.parent != root)
        {
            selected = null;
        }

        if (selected != null && HandleDelete(guiEvent, selected))
        {
            return;
        }

        if (guiEvent.alt || Tools.viewToolActive)
        {
            if (rawType == EventType.MouseUp || GUIUtility.hotControl == 0)
            {
                FinishDrag();
            }
            return;
        }

        // 注册背景控件作为兜底。路点标记和移动手柄优先接收点击。
        int backgroundControl = GUIUtility.GetControlID(FocusType.Passive);
        if (guiEvent.type == EventType.Layout)
        {
            HandleUtility.AddDefaultControl(backgroundControl);
        }

        for (int i = 0; i < root.childCount; i++)
        {
            // 编号取自当前子节点下标，所以删除路点后会自动重排。
            Transform point = root.GetChild(i);
            Vector3 position = point.position;
            float size = HandleUtility.GetHandleSize(position);
            using (new Handles.DrawingScope(point == selected ? Color.yellow : Color.cyan))
            {
                Handles.Label(position + Vector3.up * (size * 0.15f), (i + 1).ToString());
                if (point != selected && Handles.Button(position, Quaternion.identity,
                    size * 0.07f, size * 0.1f, Handles.SphereHandleCap))
                {
                    Selection.activeGameObject = point.gameObject;
                }
            }
        }

        if (selected != null)
        {
            DrawMoveHandle(selected);
        }

        if (rawType == EventType.MouseUp || GUIUtility.hotControl == 0)
        {
            FinishDrag();
        }

        if (guiEvent.type != EventType.MouseDown || guiEvent.button != 0 ||
            guiEvent.shift || guiEvent.control || guiEvent.command ||
            GUIUtility.hotControl != 0 || HandleUtility.nearestControl != backgroundControl)
        {
            return;
        }

        Ray ray = HandleUtility.GUIPointToWorldRay(guiEvent.mousePosition);
        guiEvent.Use();
        // 射线检测前同步物理变换，让刚移动过的地面 Collider 使用最新位置。
        Physics.SyncTransforms();
        if (root.gameObject.scene.GetPhysicsScene().Raycast(ray.origin, ray.direction,
            out RaycastHit hit, Mathf.Infinity, activePath.GroundLayers, QueryTriggerInteraction.Ignore))
        {
            CreatePoint(root, hit.point);
        }
    }

    private static void DrawMoveHandle(Transform point)
    {
        EditorGUI.BeginChangeCheck();
        Vector3 position = Handles.PositionHandle(point.position, Quaternion.identity);
        if (!EditorGUI.EndChangeCheck())
        {
            return;
        }

        if (dragUndoGroup < 0)
        {
            // 一次拖拽会触发多次位置变化，只在第一次变化时开启撤销组。
            dragUndoGroup = BeginUndo(MoveAction);
        }

        // 先记录 Transform 的旧值，再移动路点。数组更新也会加入同一个撤销组。
        Undo.RecordObject(point, MoveAction);
        point.position = position;
        PrefabUtility.RecordPrefabInstancePropertyModifications(point);
        WaypointPathInspector.SyncFromChildren(activePath);
    }

    private static bool HandleDelete(Event guiEvent, Transform point)
    {
        // Unity 可能把删除传成按键事件，也可能传成编辑命令。
        bool deleteCommand = guiEvent.commandName == "Delete" || guiEvent.commandName == "SoftDelete";
        if (guiEvent.type == EventType.ValidateCommand && deleteCommand)
        {
            guiEvent.Use();
            return true;
        }

        if (!(guiEvent.type == EventType.ExecuteCommand && deleteCommand) &&
            !(guiEvent.type == EventType.KeyDown && guiEvent.keyCode == KeyCode.Delete))
        {
            return false;
        }

        guiEvent.Use();
        if (GUIUtility.hotControl != 0)
        {
            return true;
        }

        if (PrefabUtility.IsPartOfPrefabInstance(point) &&
            PrefabUtility.GetCorrespondingObjectFromSource(point.gameObject) != null)
        {
            EditorUtility.DisplayDialog("无法删除路点", "这个路点来自 Prefab。请在原 Prefab 中修改，或解包实例后再删除。", "确定");
            return true;
        }

        FinishDrag();
        int undoGroup = BeginUndo(DeleteAction);
        Selection.activeGameObject = activePath.gameObject;
        // 记录子节点顺序，以便撤销删除时恢复原有顺序和编号。
        Undo.RegisterChildrenOrderUndo(activePath.transform, DeleteAction);
        Undo.DestroyObjectImmediate(point.gameObject);
        WaypointPathInspector.SyncFromChildren(activePath);
        EndUndo(undoGroup);
        SceneView.RepaintAll();
        return true;
    }

    private static void CreatePoint(Transform root, Vector3 worldPosition)
    {
        int undoGroup = BeginUndo(CreateAction);
        var point = new GameObject("Waypoint");
        SceneManager.MoveGameObjectToScene(point, root.gameObject.scene);
        // 先登记新物体，再记录挂到根节点及设置坐标的操作。
        Undo.RegisterCreatedObjectUndo(point, CreateAction);
        Undo.SetTransformParent(point.transform, root, CreateAction);
        Undo.RecordObject(point.transform, CreateAction);
        point.transform.position = worldPosition;
        point.transform.localRotation = Quaternion.identity;
        point.transform.localScale = Vector3.one;
        PrefabUtility.RecordPrefabInstancePropertyModifications(point.transform);
        WaypointPathInspector.SyncFromChildren(activePath);
        EndUndo(undoGroup);
        Selection.activeGameObject = point;
        SceneView.RepaintAll();
    }

    private static int BeginUndo(string action)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(action);
        return Undo.GetCurrentGroup();
    }

    private static void EndUndo(int undoGroup)
    {
        // 提交尚待写入的对象变更，再把这一组操作合并为一次撤销。
        Undo.FlushUndoRecordObjects();
        Undo.CollapseUndoOperations(undoGroup);
        Undo.IncrementCurrentGroup();
    }

    private static void FinishDrag()
    {
        if (dragUndoGroup >= 0)
        {
            EndUndo(dragUndoGroup);
            dragUndoGroup = -1;
        }
    }
}

[CustomEditor(typeof(WaypointPath))]
internal sealed class WaypointPathInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("从子节点同步"))
            {
                int undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("同步路点");
                SyncFromChildren((WaypointPath)target);
                Undo.CollapseUndoOperations(undoGroup);
                SceneView.RepaintAll();
            }
        }
    }

    internal static void SyncFromChildren(WaypointPath path)
    {
        // 从所有直接子节点按 Hierarchy 顺序收集局部坐标。
        using var serializedPath = new SerializedObject(path);
        SerializedProperty positions = serializedPath.FindProperty("localPositions");
        Transform root = path.transform;
        if (positions.arraySize != root.childCount)
        {
            positions.arraySize = root.childCount;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            SerializedProperty entry = positions.GetArrayElementAtIndex(i);
            Vector3 localPosition = root.GetChild(i).localPosition;
            if (!entry.vector3Value.Equals(localPosition))
            {
                entry.vector3Value = localPosition;
            }
        }

        // 通过序列化接口更新数组，让 Unity 保存数据并记录 Undo。
        serializedPath.ApplyModifiedProperties();
    }
}
