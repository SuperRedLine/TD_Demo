# TD_Demo | Unity 3D 塔防原型

用 Unity 6.6 + C# 实现的个人塔防 Demo。敌人沿路点移动，炮塔自动锁定射程内
最近的敌人，子弹命中结算伤害，敌人死亡或到达终点后回收。

> 技术栈：Unity 6000.6.11f1 · URP · C#

## 性能优化

| `BulletBehaviour.Update()` | 调用次数 | GC Alloc |
| --- | --- | --- |
| 优化前 | 20 | 160 B（4 次分配） |
| 优化后 | 22 | 0 B（0 次分配） |

子弹和敌人改用对象池，消除运行时的 `Instantiate` / `Destroy`。稳态运行时
不再产生分配。

| 优化前 | 优化后 |
|---|---|
| ![before](docs/before.png) | ![after](docs/after.png) |

两次采样取自同一场景、相近的调用量，避免“跑得少所以分配少”的误差。

剩余开销在两处：

- 对象池回收时 `SetActive(false)` 约 160 B（引擎内部派发 `OnDisable`）
- 池空时 `Instantiate` 扩容，仅发生在启动阶段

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

## 代码入口

- [塔的索敌与开火](Assets/Script/Tower/TowerBehaviour.cs)
- [子弹的飞行与命中](Assets/Script/Bullet/BulletBehaviour.cs)
- [敌人生成与回收](Assets/Script/Enemy/EnemyManager.cs)
- [对象池](Assets/Script/Core/ObjectPoolManager.cs)

## 如何运行

1. Unity Hub 打开项目（版本 `6000.6.11f1`）
2. 打开 `Assets/Scenes/SampleScene.unity`
3. 点击 Play，场景自动刷怪，塔自动索敌攻击