# 赌场胜率悬浮窗 · 使用说明

一个给 **Gamble With Your Friends** 用的客户端 mod：站在任何一台赌场机器前，会浮出一块半透明面板，实时显示**这台机器**的中奖概率、期望回报率（RTP）和庄家优势。

- 不需要 BepInEx / MelonLoader，直接利用 Unity 自己的启动清单注入。
- 不修改游戏存档、不改动 Assembly-CSharp.dll，只新增 1 个 DLL + 2 个清单条目。
- 所有概率都是**按这台机器当前的实时配置**算的（图案表、扇区、奖池、牌靴副数、EV 等），不是写死的数字。

---

## 1. 安装状态

当前已经安装完成。文件位置：

| 文件 | 说明 |
|---|---|
| `Gamble With Your Friends_Data\Managed\GwyfOddsOverlay.dll` | mod 本体 |
| `Gamble With Your Friends_Data\Managed\GwyfOddsOverlay.cfg.json` | 配置（首次运行后自动生成/更新） |
| `Gamble With Your Friends_Data\ScriptingAssemblies.json` | 已追加程序集名（原文件备份在 `_moddev\backup\`） |
| `Gamble With Your Friends_Data\RuntimeInitializeOnLoads.json` | 已追加启动钩子（原文件备份同上） |
| `GwyfOddsOverlay.log` | 运行日志（排查问题看这里） |

### 重新安装 / 升级

```powershell
pwsh -File ".\_moddev\install.ps1" -Action install
```

（脚本会先把两个清单备份到 `_moddev\backup\`，再写入。）

### 卸载

```powershell
pwsh -File ".\_moddev\install.ps1" -Action uninstall
```

会删除 DLL 并从备份恢复两个清单，游戏恢复原样。

---

## 2. 使用

进游戏后，走到任意赌场机器前（距离 6 米内、朝向它），面板会出现在机器旁边，并有一条虚线连到机器上。

| 操作 | 说明 |
|---|---|
| `F8` | 显示 / 隐藏悬浮窗 |
| `F9` | 打开 / 关闭设置面板 |
| `F10` | 把场景里所有游戏机的类型、距离、识别结果写进日志（排查用） |
| 鼠标拖动面板标题栏 | 调整悬浮窗位置（需要鼠标未锁定；主菜单/按键界面可用） |
| `Ctrl + 方向键` | 微调位置（`Shift` 加速） |
| `Ctrl + PgUp / PgDn` | 调整字体大小 |
| `Ctrl + Insert / Delete` | 调整透明度 |

设置面板里可以直接拖：

- **透明度** 15%–100%
- **字体大小** 10–40
- **面板宽度** 200–520 px
- **识别距离** 2–15 米（默认 6 米；机器很大时可调大）
- **显示概率明细** 开关
- **吸附在游戏机旁边** 开关（关掉后固定在屏幕位置，可拖动）
- **只显示当前游戏机** 开关（默认开：只显示你正在面对/正在玩的那台；关掉后附近所有机器各显示一块）
- **重置位置 / 重置样式**

所有设置改动会在 0.6 秒后自动保存到 `GwyfOddsOverlay.cfg.json`，下次进游戏自动恢复。

### 显示内容

```
┌──────────────────────────────┐
│ 轮盘 · 4.2m              [设] │
│ 1/37 = 2.70%                 │   ← 中奖概率（大字）
│ 期望回报率 (RTP)      97.30%  │
│ 至少中一注            100.0%  │
│ 庄家优势               2.70%  │
│ 本局下注                100   │
│ 红 2x                48.65%  │
└──────────────────────────────┘
```

不同的机器会有不同的明细（例如轮盘显示注单拆解、老虎机显示图案数和符号种类、Keno 显示各命中数的概率与倍率、扫雷显示下一步安全率……）。

### 下一局预测（橙色行）

面板在概率下面多了一行橙色字，直接给出**这一局/下一局的结果**：

```
下一局预测        17  ·  红色          ← 轮盘
下一局预测        2.37x                ← 崩溃（本局崩盘点）
下一局预测        3,7,12,18,22         ← 扫雷（地雷格）
下一局预测        第 3 层 → 2 号蛋（龙）  ← 龙塔
下一局预测        下一步安全            ← 过马路
下一局预测        0.4231 → 押中         ← 大小骰
下一局预测        闲 7 : 庄 5 → 闲赢    ← 百家乐
```

> ⚠️ **预测需要你是房主（主机）**。游戏的随机种子 `SeededRandomManager.CurrentSeed` 没有做网络同步，
> 客户端拿不到，所以加入别人房间时会显示「需房主」。这是游戏本身的限制，不是 mod 的问题。

原理：游戏的随机是 `GetSeededRandom(context)` → `new System.Random(混合(种子, 天数, 机器坐标, gameTurn, context))`。
mod 不自己实现这套哈希，而是**反射调用游戏自己的 `GetSeededRandom`**，再按各机器代码里的取数顺序重放一遍，
所以和服务器算出来的完全一致。

| 能预测 | 方式 |
|---|---|
| 轮盘 Roulette | 两次 `Next(0,37)`：盘面 + 小球，按「球相对盘面」算落点 |
| 颜色转盘 / 幸运转盘 | `NextDouble()*360` → 对应扇区 |
| 崩溃 Crash | 两次 `NextDouble()` → 崩盘点 |
| 扫雷 Minesweeper | `Next(i,N)` 洗牌 → 地雷格 |
| 龙塔 DragonTower | 每层 `Next(0,4)` → 龙的位置 |
| 过马路 CrossyRoad | 每步 `NextDouble()` → 是否踩空 |
| 大小骰 HiLo | `NextDouble()` → 点数与输赢 |
| 百家乐 / 21 点 / 扑克 | 直接读牌靴前几张（仅主机可读） |

| 不能预测 | 原因 |
|---|---|
| 老虎机 Slots | 结果由停轮动画的偏移决定，不是一个整数随机 |
| 基诺 Keno | 走共享随机流，预测需要改动游戏状态 |
| 弹珠 / 双骰 / 抛硬币 | 物理引擎决定 |
| 赛鸭 DuckRace | 逐步物理推进，未做完整复现 |

### 轮盘的自校准

轮盘的号码不是由盘面单独决定的：`RouletteWheel.SpinTheWheel` 会**分别**用两个 `Next(0,37)` 转盘面和小球，
最终落点是「**小球相对盘面**停在哪一格」。不同 prefab 的层级/朝向可能不同，所以 mod 用 4 个候选旋转模型
在第一次旋转后反推真实落点，自动选出正确的那个：

```
[verify] Roulette k1=3 k2=7 actual=9 c0=17 c1=9 c2=30 c3=31 match=1
```

`match=1` 表示采用 `c1`（盘面ΔW − 小球ΔB）。结果会写入配置的 `rouletteModel`，**之后每次启动都直接可用，
不需要重新校准**。如果某台机器的 prefab 不同导致不再匹配，把 `[verify]` 行发出来即可重新判定。

### 预测自检

玩一局**扫雷**或**龙塔**，玩的时候按 `F10`，日志里会出现：

```
[verify] mines OK predicted=3,7,12 actual=3,7,12
[verify] dragon floor 0 OK predicted=2 actual=2
```

出现 `MISMATCH` 说明预测有偏差，把日志发我即可定位。


---

## 3. 配置项（`GwyfOddsOverlay.cfg.json`）

| 字段 | 默认 | 含义 |
|---|---|---|
| `enabled` | true | 悬浮窗开关 |
| `showOnlyNearest` | true | 只显示当前这台机器 |
| `maxDistance` | 6.0 | 识别距离（米） |
| `opacity` | 0.88 | 背景透明度 0.15–1 |
| `fontSize` | 15 | 字体大小 |
| `panelWidth` | 320 | 面板宽度 |
| `showDetails` | true | 是否显示明细行 |
| `showPrediction` | true | 是否显示下一局预测 |
| `rouletteModel` | 1 | 轮盘落点模型（自动校准后写入，1 = 盘面ΔW − 小球ΔB） |
| `showAnchorLine` | true | 是否画指向机器的虚线 |
| `anchorToMachine` | true | 跟随机器（false = 固定在屏幕位置） |
| `offsetX/offsetY` | 150/-30 | 相对机器的屏幕偏移（像素） |
| `screenX/screenY` | 0.70/0.30 | 固定模式下 0–1 的屏幕比例位置 |
| `toggleKey` / `settingsKey` | F8 / F9 | 快捷键（KeyCode 名称） |
| `debugPanel` | false | 调试用假面板（正常请保持 false） |

---

## 4. 排查

**面板不出现？**

1. 确认在赌场场景、且离机器 ≤ 识别距离、正对着它。
2. 按 `F10`，然后看 `GwyfOddsOverlay.log`：
   - 出现 `[scan] 0:` → 场景里没找到游戏机（可能还没加载完，或你不在赌场）。
   - 出现 `machine(s) in scene` 列表 → 看每台的 `provider=` 与 `report=`，就能知道是没识别到类型还是取数据失败。
3. 按 `F8` 确认没有被误关。

**游戏起不来 / 卡在启动？**

```powershell
pwsh -File ".\_moddev\install.ps1" -Action uninstall
```

**日志**

- mod：`GwyfOddsOverlay.log`（游戏根目录）
- 游戏：`%USERPROFILE%\AppData\LocalLow\TenStack\Gamble With Your Friends\Player.log`

---

## 5. 实现说明（给想改的人）

- **注入方式**：Unity 播放器启动时会读取 `Gamble With Your Friends_Data\ScriptingAssemblies.json`（程序集清单）和
  `RuntimeInitializeOnLoads.json`（`[RuntimeInitializeOnLoadMethod]` 的运行时清单）。mod 把自己登记进这两个文件，
  于是 `GwyfOdds.Bootstrap.Init()` 会在游戏启动时被调用，创建一个 `DontDestroyOnLoad` 的 GameObject 来绘制 IMGUI 浮窗。
  这也是为什么**不需要 BepInEx**。
- **为什么用 IMGUI**：不受游戏 UGUI/Canvas 层级影响，也不会被场景切换销毁；文字用 `Font.CreateDynamicFontFromOSFont` 取系统中文字体。
- **识别机器**：`FindObjectsOfType(typeof(GameBase))` 找出所有赌场机器，按「正在游玩 > 距离最近 > 在视野正前方」排序，只画当前这一台。
- **算概率**：每台机器一个 `IOddsProvider`，用反射读取该机器的私有字段（图案表、扇区 Transform、奖池数组、牌靴……）后按代码里的公式精确计算；结果缓存 0.5 秒。
- **注意**：本游戏只启用了新版 Input System，`UnityEngine.Input` 会直接抛异常。所以热键全部走 `OnGUI` 的 `Event.current`，不要在 `Update()` 里调用 `Input.*`。

源码：`_moddev\mod\`（`dotnet build -c Release` 即可重新编译，工程已配置好游戏 DLL 引用）。
逆向分析细节：`_moddev\analysis\`（wheels / table / grid / cards 四份 IL 级报告 + 概率验证脚本）。


