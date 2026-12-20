# TD_Demo | Unity 3D 塔防原型

用 Unity 6.6 + C# 实现的个人塔防 Demo。敌人沿路点移动，炮塔自动锁定射程内
最近的敌人，子弹命中结算伤害，敌人死亡或到达终点后回收。

> 技术栈：Unity 6000.6.11f1 · URP · C#

## 试玩一局

1. 用 Unity 6000.6.11f1 打开项目，打开 [PlayableDemo](Assets/Scenes/PlayableDemo.unity)，点击 Play。
2. 点击蓝色地块部署炮塔，再点 **Start wave**。本场景只有一个塔位和一波敌人，炮塔自动索敌和攻击。
3. 初始生命为 3，敌人共 5 个。每漏掉一个敌人扣 1 点生命，生命归零立即失败。全部敌人生成且场上清空后，生命仍大于 0 则胜利。
4. 结算后点击 **Play again** 重开。要验证失败分支，可在 Play 模式下将 Deployable Tower 的攻击范围临时改为 0，再开波。退出 Play 模式即可还原。

[SampleScene](Assets/Scenes/SampleScene.unity) 保留进场自动刷怪的流程，供观察索敌、子弹复用和性能采样使用。

## 性能优化

子弹和敌人改用对象池，复用已有实例，减少运行时的创建与销毁。

| 采样 | 同名 Marker `BulletBehaviour.Update()` | GC Alloc |
| --- | --- | --- |
| 优化前 | Calls 22 | 160 B（下挂 4 次 `GC.Alloc`） |
| 优化后 | Calls 22 | 0 B |

| 优化前 | 优化后 |
|---|---|
| ![before](docs/before.png) | ![after](docs/after.png) |

两次采样都取自 Play Mode 的 **Main Thread** Hierarchy，对比的是同一层级的同名
Marker；`BulletBehaviour.Update()` 的 Calls 都是 22。

**这对截图能说明的**：在这两个所选帧、这条 Marker 上，改后没有观察到新的托管分配。

**不能说明的**：

- 不代表整局稳态都是零分配
- 不能归因到某个具体 API（例如 `SetActive`）
- 不能据此证明 GC 次数或帧时间有改善
- 单帧对照不等于全流程对照

对象池没有消除所有创建：池空时仍会 `Instantiate` 新实例来扩容，这一步会发生在
需要新对象的时刻（例如开火密集时），不限于开局。

> 扩容帧采样见 `docs/grow.png`

## 实现细节

### 索敌
遍历当前存活敌人，用**平方距离**（`sqrMagnitude`）筛选射程内最近目标，
避免开方开销。

### 对象池
`ObjectPool<T>` 基于 `Stack<T>` 实现，池空时动态扩容。敌人出池时重置血量
与路点进度，子弹每次发射重设目标、伤害、寿命。

### 旧子弹与复用目标
敌人回池后，同一对象可能很快被复用为下一只敌人。子弹发射时记录目标的
**世代号（Generation）**，飞行与命中时检查目标是否仍有效。目标失效后，
子弹飞向最后记录的位置，到达或超时后回收。

### 路点编辑工具
`Tools/路点/编辑模式` 用于在 Scene 视图里可视化编辑敌人的行进路径：

- 选中路径根节点后开启编辑模式，点击地面生成路点，按子节点顺序排列
- 路点显示序号，可拖动、可删除，全部操作支持 Undo
- 根节点上的 `WaypointPath` 把路点的**局部坐标**存成数组，`RoadManager`
  对外提供按索引取世界坐标的接口

几个实现上的取舍：

- 拖拽期间把多次 `Undo.RecordObject` **合并成一次撤销**，否则撤销一次拖动要按很多下
- 拾取地面用当前场景的 `PhysicsScene.Raycast`，而不是全局 `Physics.Raycast`，避免多场景下打到别的场景
- 只在主场景生效，Prefab 编辑模式下不启用
- 路点若是 Prefab 实例，改完位置后调用 `RecordPrefabInstancePropertyModifications`，否则保存不下来

## 代码入口

- [回合状态与胜负判定](Assets/Script/Core/DemoRoundController.cs)
- [部署交互与回合界面](Assets/Script/Core/DemoRoundView.cs)

- [塔的索敌与开火](Assets/Script/Tower/TowerBehaviour.cs)
- [子弹的飞行与命中](Assets/Script/Bullet/BulletBehaviour.cs)
- [敌人生成与回收](Assets/Script/Enemy/EnemyManager.cs)
- [对象池](Assets/Script/Core/ObjectPoolManager.cs)
- [路点数据](Assets/Script/Core/WaypointPath.cs)
- [路点编辑工具](Assets/Script/Editor/WaypointPathEditor.cs)
