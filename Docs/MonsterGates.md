# 主次怪物门与通关宝箱

## 最短配置路径

将 `Assets/DarkWoods/Game/Prefabs/主次怪物门示例.prefab` 放到有 Arena 的平地。预制体包含一主两次、两波木桩和一个通关宝箱配置。示例默认自动开战。在修普诺斯港接入 Room 时改用「外部调用」，将 Room.波次 指向主门，战区中心指向触发区中心。不要同时用独立刷怪器再启动这组出生点。

1. 在主门的「角色」选择主门，绑定出生点。在同一检查器改每个出生点的怪物清单。拖入 MonsterData 可替换小怪或首领。每项生成一只，数量框按类型和波次增减，新增个体沿用首项倍率并错开位置。每个个体都可以指定波次、偏移、颜色、移动、攻击和倍率。已有旧波次清单仍会生成，避免把同一批敌人填两次。
2. 「遭遇启动条件」控制整场何时开始。「波次」控制各波的开始条件，缺省自动。即使开关已经触发也要等上一波全灭。旧门默认仍是主门，单门未勾「通关自动开门」且没有次门时，解锁后沿用 F。主门带次门时整组自动常开。
3. 每扇次门只拖入一扇同场景主门，不能绑定次门。原有配置切换角色后仍保留，次门不执行战斗和奖励。请将旧出生点交给主门，未移交的旧点会保持休眠。空引用、自引用、循环和重复占用会报错并阻止错误门启动。
4. 每个 PassageDoor 分别指定左扇、右扇、行程和用时。沿扇体父级局部 ±X 滑动，单扇自动内闸按方向只填一侧。碰撞组件必须随扇，移除门洞的固定封堵碰撞。门框、控制器及锚点保持静止并激活。纯逻辑主门可不绑门扇。自动门保留全开事件，恢复直接到终点且不重播。
5. 在主门按「添加通关宝箱」，配置掉落物和数量。默认使用关卡物资的宝箱，复用 LootContainer 与 FieldPack。奖励点可在 Scene 视野中心放置并移动。地面搜索依次取奖励点、组件的战区中心、主门战区中心、出生点均值、对象位置。尽量将中心放在可走地面附近。检查地面、箱体净空与一侧站位，有玩家导航起点时还要求完整路径。无适合位置时保留待发物资，按秒重试。容器按需扩容至最多 8 × 8 格，超量配置需先修正。
6. 在「工具 → 极性关卡编辑器 → 关卡与波次 → 修普诺斯港 / 分区波次」选择分区。同一主门只显示一次。改编队、编辑条件、复制或删除波次可撤销。保存会写当前港区场景，正式接线由整合者操作。独立验证仅使用示例。

## 接入

```csharp
// 编辑时配置，主门自身不需要填写「主门」引用。
main.遭遇启动条件.条件 = EncounterSignal.外部调用;
main.战区中心 = room.触发区.中心;
main.通关自动开门 = true;
side.角色 = GateRole.次门;
side.主门 = main;
room.波次 = main;
```

- 进入触发区调用 `main.Activate()`。离开或死亡调用 `main.ResetEncounter()`。清场后沿用 `main.Unlocked` 轮询，或订阅 `main.Completed += OnCompleted`，签名为 `void OnCompleted(MonsterGate main)`，退出时取消订阅。完成通知表示已解锁。需要确认门已滑到终点时监听 `PassageDoor.Opened`。
- 04 训练主门勾选「等待外部达成」，当前尝试启动后调用 `main.SetExternalConditionMet()`。信号和清场缺一不可。撤退会清除信号。纯训练可以没有波次。
- HypnosPort.Start 进入已完成分区时调用 `main.RestoreCompleted(state)`。Sync 跳过由主次门接管的防爆门。独立的 PassageDoor 正常解封时调用 `door.OpenAutomatically()`，恢复时调用 `door.RestoreOpen()`。不要隐藏或禁用控制器，不要在动画中反复恢复。
- P1 叹息之柱和 P3 交通中枢各在本场景独立常驻对象上挂 EncounterReward，分别指定中心和掉落表。PortDistrict 的两个首次完成分支各调用相应组件。P1 内闸单独走自动开门。不要给同一首领再配置第二个主门宝箱。运输船未接入。

```csharp
// 首领首次战胜。主门自带的奖励会自动发放。
pillarReward.TryGrant();     // P1
nexusReward.TryGrant();      // P3，放在另一完成分支

// 只有跨场景或重建对象时才需要传递快照。按本轮唯一的遭遇编号索引。
var states = new Dictionary<string, EncounterReward.State>();
states[room.编号] = main.Reward?.Capture();
states["P1"] = pillarReward.Capture();
// ... 将字典与本轮完成标记一起保留到新场景 ...
if (port.Met(room.编号)) {
    states.TryGetValue(room.编号, out var state);
    main.RestoreCompleted(state);
}
if (port.Met("P1")) {
    states.TryGetValue("P1", out var state);
    pillarReward.Restore(state);
}
```

同场景死亡、回场和重复调用会复用原箱。跨场景必须在卸载前捕获当前库存。快照保留格位、方向、物品数、弹匣和已搜索格数，未完成一格的计时重新开始。空库存保持空。只有完成标记时禁止重新填满，稍后可补一次快照。主对话负责把快照带过场景切换并在新一轮清除，本组件不写全局存档。

## 独立测试

在空闲的独立 Unity 树以 `-batchmode -nographics -projectPath <本树> -executeMethod DarkWoods.EditorTools.GateSmoke.Run -logFile <日志路径>` 启动，不传 `-quit`。脚本在空场景加载示例、验证编辑器撤销并进入 PlayMode，完成后自行退出。结果写入 `Logs/GateSmoke.txt`。仅当示例缺失才首次创建它，不保存正式场景。
