# 硬核行动 · Hardcore Operation

一个 **Unity 6 (URP 2D)** 横版动作 RPG。以 Udemy 课程 *The Ultimate Guide to Creating an RPG Game in Unity 6*（AlexDev）的配套工程为骨架，在此之上重做了整套战斗系统、关卡内容与中文本地化。

核心是一套自研的 **「韧性 · 衰竭 · 延迟结算」** 战斗规则：不再比谁血条厚，而是比谁能把伤害攒进银行、在破韧那一刻一次性爆出来。

---

## 核心循环

```
削韧技打出破韧  →  敌人进入衰竭（3 / 5 / 10 秒无法行动）
                →  切输出技，伤害全部存进「银行」，血条不动
                →  衰竭结束：银行 × 破韧倍率，一次性结算
```

- **打的时候看不到血条动，结算的那一下全部还给你** —— 这是整套设计的爽感来源
- 玩家被破韧时没有攒伤害的窗口，只有一次即时结算 + 硬直 + 免疫
- **完美格挡**（0.15 秒窗口）免伤、反削对方韧性 30、破韧倍率 **+0.25**（上限 ×3.00），并立刻打出一记**反击真实伤害**。把防御变成投资：30 秒内「格挡 + 平砍」的输出是纯平砍的 **1.5～1.9 倍**（精英 1.52×、Boss 1.97×）
- 技能分 **削韧型**（伤害 ×0.6 / 削韧 ×2.0）与 **输出型**（伤害 ×1.5 / 削韧 ×0.5），逼你在战斗中换招
- **通关**：第三关尽头站着「终局之门」，走进去进结算页（等级 / 技能点 / 金币 / 已解锁技能 / 完成任务），可以返回主菜单；通关后「开始游戏」从第一关重来，养成进度保留

---

## 操作

| 功能 | 按键 |
|---|---|
| 移动 | `A` `D` |
| 跳跃 | `Space` |
| 冲刺 | `Left Shift` |
| 普通攻击 | 鼠标左键 |
| **格挡 / 完美格挡** | **鼠标右键**（`X`、`Left Ctrl` 备用） |
| **处决**（对衰竭中的敌人） | `Z` 或 鼠标中键 |
| 技能 | `E` |
| 远程攻击 | `V` |
| 大招 | `R` |
| 交互 / 对话 | `F` |
| 快速道具栏 | `1` `2` |
| 背包 | `C` |
| 技能树 | `L` |
| 选项 | `Esc` |

> 格挡与处决是**直接读取设备状态**（`Mouse.current` / `Keyboard.current`），没有走 `PlayerInputSet.inputactions`。改键时两边都要看。

---

## 已实现的系统

| 模块 | 内容 |
|---|---|
| **战斗** | 韧性池、破韧、衰竭窗口、伤害银行、倍率锁定、一次性结算、破韧后免疫；结算上限可配（Boss 1/3 生命、精英 50%、小怪无上限） |
| **防御** | 普通格挡减伤 70%；0.15 秒完美格挡免伤 + 反削韧 30 + 倍率累积 + **反击真实伤害**（基础伤害 ×3 + 目标最大韧性 ×0.6，不吃护甲与结算上限）+ 打铁音效 |
| **敌人** | 精英攻击导演（普攻 / 2 连 / 3 连 / 蓄力重击，按距离与血量加权抽取）、Boss 二阶段狂暴（≤30% 血触发、染色、召唤、双震地）、**拴绳 10m**（Boss 自动豁免） |
| **成长** | 击杀给经验（小怪 10 / 精英 80 / Boss 250）、升级加生命·伤害·韧性上限·技能点、24 个技能节点（等级门槛 1/3/5/7） |
| **难度** | `DifficultyManager` 按等级缩放敌人生命与伤害（每级 +5%，技能学满后额外 +9%，区间 0.95~2.5） |
| **RPG** | 背包 / 装备 / 制作 / 商店 / 仓库 / 任务 / 对话 / 单槽存档 |
| **通关** | 第三关从井口掉进地下大厅 → 击败 Boss → Boss 门解封 → 通关门触发 `Ending` 结算场景（等级 / 技能点 / 金币 / 技能数 / 任务数），可返回主菜单；通关后存档指回 `Level_0`，再开不会落回门口重触发 |
| **表现** | 韧性条（长度按最大韧性缩放）、暗红待结算条、伤害飘字、结算像素大数字、顿帧、震屏、分层音效 |
| **Boss 血条** | 屏幕顶部独立 Canvas（sortingOrder 700，盖住普通 HUD）：玩家进入 34 米内淡入，显示血 / 韧性 / 血量数字，30% 处有狂暴刻度；狂暴后转亮红并持续脉冲，右侧出现「狂　暴」，血条轻微心跳缩放 |
| **本地化** | 简体中文。用 TMP 字体回退实现（`SimHei` 挂到原美术字体的 fallback 表），不改任何 UI 引用 |

---

## 关卡内容

| 场景 | 内容 |
|---|---|
| `Level_0`（第一关 · 城镇） | **7 只小怪 + 1 精英** `Bone Sentinel`（守在 16 格宽的凹陷精英坑中，两侧各 1 只小怪）；商人、铁匠、存档点、传送门 |
| `LeveL_1`（第二关） | **13 只小怪 + 1 精英** `Bone Warden`（必经，150 血 / 90 韧 / 5 秒衰竭） |
| `LeveL_2`（第三关 · 终章） | **4 只小怪 → 井口 → 地下 Boss 大厅**：走廊尽头地板缺口就是井口，掉下去（约 22 格）落进地下大厅，`Bone Sovereign`（300 血 / 120 韧 / 6 秒衰竭 / ≤30% 血二阶段狂暴）在厅中；**Boss 不死，门不开**（`Object_BossGate`），门后才是通关门 → 结算 |
| `SampleScene` | 课程遗留沙盒场景，与主流程无关 |
| `MainMenu` | 主菜单（开始游戏 / 设置 / 删除存档 / 退出） |

进游戏请从 **`Assets/Scenes/MainMenu.unity`** 或 **`Assets/Scenes/Level_0.unity`** 打开。

---

## 运行

1. Unity Hub 添加并打开本目录，编辑器版本需 **6000.6.2f1**
2. 首次打开会重建 `Library/`（不在版本库里），等编译完成
3. 双击 `Assets/Scenes/Level_0.unity`（或 `MainMenu.unity`）→ Play

依赖：URP 2D、Input System（`activeInputHandler` 为 Both）、TextMeshPro、Cinemachine。

---

## 测试

两套，共 **12 条，全部通过**：EditMode 约 0.12 秒，PlayMode 约 23 秒。

```bash
Unity.exe -batchmode -runTests -testPlatform EditMode  -testResults ed.xml -projectPath "<工程目录>"
Unity.exe -batchmode -runTests -testPlatform PlayMode -testResults pm.xml -projectPath "<工程目录>"
```

程序集怎么摆：

- 运行时代码在 `Assets/Scripts/HardcoreAction.asmdef`，输入包装（`PlayerInputSet`）在 `Assets/InputSystem/HardcoreAction.Input.asmdef`。给运行时代码建 asmdef 是为了让 PlayMode 测试能引用游戏类型——Unity 的 asmdef 不能反向引用预定义的 `Assembly-CSharp`。
- EditMode 测试留在预定义的 `Assembly-CSharp-Editor`（`Assets/Tests/Editor/`，无需 asmdef，也不会进包）。
- PlayMode 测试有自己的 `Tests.PlayMode.asmdef`（`Assets/Tests/PlayMode/`），引用 `HardcoreAction`。

| 用例 | 程序集 | 覆盖 |
|---|---|---|
| `PoiseRulesTests`（8） | EditMode | 小怪 40 韧四下破韧、衰竭期伤害进银行不结算、银行 × 倍率一次性结算、结算后韧性回满+免疫期内不吃削韧、玩家破韧 ×1.5 且无银行、处决只在衰竭期可用、完美格挡倍率上限 3.0 且破韧沿用、韧性 3 秒延迟后按 4/秒回复且不超上限 |
| `SaveDataTests`（2） | EditMode | 明文与 XOR 两种模式往返后关键字段一致；坏档读回 `null` 且不抛异常 |
| `井口下井_杀Boss开门_进入结算` | PlayMode | 加载 `LeveL_2` → 走进井口掉进地下大厅 → Boss 未死时门锁着 → 杀 Boss 门解封 → 走进通关门切到 `Ending` |
| `Boss血条_靠近出现_满血不狂暴_两成血进狂暴` | PlayMode | 站到 Boss 面前血条淡入；满血不狂暴；掉到 25% 后 `IsRaging` 为真 |

EditMode 的时间推进走 `Entity_Poise.Tick(deltaTime)` 而不是 `Time.deltaTime`，所以断言的「3 秒衰竭」是确定的，不会随帧率抖。`CombatFeel` 的表现层在非 play 模式直接返回，测试不会顺手建出临时 HUD。

两条 PlayMode 用例会加载真实场景并推进存档，fixture 在 `OneTimeSetUp` 把玩家存档挪成 `.testbak`、`OneTimeTearDown` 放回，跑测试不会覆盖你的进度。

---

## 目录结构

```
Assets/
├── Scenes/           Level_0 · LeveL_1 · LeveL_2 · Ending · MainMenu · SampleScene
├── Scripts/          HardcoreAction.asmdef（运行时程序集）
│   ├── Combat/       韧性 · 格挡 · 处决 · 结算表现 · 战斗 HUD   ← 自研核心
│   ├── Player/       状态机（含格挡/反击/技能状态）
│   ├── Enemy/        敌人基类 · 精英导演 · 状态机（含衰竭/受击）
│   ├── Entity/       生命 · 属性 · 战斗 · 掉落 · 特效 · 音效
│   ├── UI/           背包 · 制作 · 商店 · 任务 · 对话 · 技能树 · Boss 血条
│   ├── SkillSystem/  24 个技能对象与升级数据
│   ├── InventorySystem/ · SaveSystem/ · StateMachine/
│   └── Data/         所有 ScriptableObject 定义
├── InputSystem/     HardcoreAction.Input.asmdef（PlayerInputSet 生成代码）
├── Tests/           Editor/（EditMode 10 条，预定义程序集）· PlayMode/（2 条，自带 asmdef）
├── Data/            物品 / 技能 / 任务 / 对话 / 音频数据库（62 个 SO 资产）
├── Prefab/          Player · Enemy_Skeleton · Canvas · 各级管理器
├── Audio/           合成占位音（原始课程不含音频素材）
├── Fonts/           SimHei.ttf（中文回退字体）
└── Editor/          LevelShots.cs（编辑器内 URP 截图工具）
Docs/
└── 游戏操作说明书.html   完整玩法说明（浏览器打开，Ctrl+P 可存 PDF）
```

---

## 已知限制 / 待办

- **敌人种类单一**：目前只有骷髅（精英 / Boss 均为其缩放染色），没有远程或法术型敌人
- **第三关只有一条走廊 + 一个 Boss 大厅**：井口到大厅之间没有中段内容，大厅两侧靠黑场收边（没有砖墙贴图）
- **Boss 没有专属掉落**：沿用骷髅 prefab 的掉落表，只有经验是 250
- **存档加密开关必须全场景一致**：各场景 `SaveManager.encryptData` 统一为 `false`（明文）。若以后要改加密，必须同时改所有场景（含 `Ending`），否则一读一写格式对不上，日志会报 `JSON parse error` 并静默重开新档
- `SimHei.ttf` 是 Windows 系统字体，不随本仓库授予再分发或商用许可；如需复刻、再分发或商用，请换成思源黑体 / Noto Sans SC（OFL）并重新生成 TMP 字体资产

---

## 出处与声明

- 工程骨架与美术/音频素材来自 Udemy 课程 **The Ultimate Guide to Creating an RPG Game in Unity 6**（作者 AlexDev）的配套工程，版权归原作者所有
- 战斗系统、关卡扩展、中文本地化、经验等级与难度系统为在此之上的二次开发
- **本仓库为公开仓库，用于个人学习、课程作业与作品展示。课程骨架、美术和音频素材的权利仍归原作者；本仓库不构成对这些课程素材的再分发或商用授权，请勿将其脱离本工程另行分发或用于商业用途。**

完整玩法说明见 [Docs/游戏操作说明书.html](Docs/游戏操作说明书.html)。
