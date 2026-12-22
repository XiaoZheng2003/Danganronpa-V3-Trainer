[English](../en/build.md) · **简体中文** · [繁體中文](../zh-TW/build.md) · [日本語](../ja/build.md)

# V3 育成工坊 1.6.0 · 编译与测试

[项目首页](README.md) · [文档目录](../README.md) · [使用说明](guide.md)

这是 Windows 64 位的单机游戏数据编辑器。操作步骤见[图文使用说明](guide.md)。代码、界面、内置图标与测试放在一个工程目录中，无需外部 NuGet 包。

## 构建

在 Windows 上安装支持 SDK 风格项目的 .NET SDK 和 .NET Framework 4.8 Developer Pack。已在 .NET SDK 9.0.316 上测试。从[仓库根目录](../../)运行以下 PowerShell 命令。

```powershell
chcp 65001
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
dotnet build .\V3Studio.csproj -c Release -o .\build
```

生成的 `build\V3Studio.exe` 是 x64 WPF 应用。构建时生成的运行时说明文件为 SDK 默认配置，不包含用户设置。应用正常启动时只读扫描 Steam 路径，不会自动连接进程、变更玩家数据或联网。

## 复现 1.6.0 便携版

从 Git 仓库构建时，SDK 默认可能将当前提交标识写入程序集。便携版构建时关闭了这一选项。要比较 SHA-256，请在 Windows x64 上使用 .NET SDK 9.0.316 和 .NET Framework 4.8 Developer Pack，在 [v1.6.0 源码](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/tree/v1.6.0)根目录中运行以下命令。

```powershell
dotnet build .\V3Studio.csproj -c Release -p:EnableSourceControlManagerQueries=false -o .\build
Get-FileHash -LiteralPath .\build\V3Studio.exe -Algorithm SHA256
```

便携包内的 `V3Studio-1.6.exe` 的 SHA-256 为 `d52a93119118ee7fbb2f2d2e31ac2f0d619af37f07924ef190365a1c59ffa07a`。

[下载 1.6.0 的 SHA256SUMS.txt](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt) 可核对便携包和独立 EXE。

## 自动验证

> [!TIP]
> 建议使用较短的工作目录，例如 `C:\src\v3`。测试会在 `work` 下创建多层备份目录。若备份时出现 `DirectoryNotFoundException` 且上级目录存在，请换到短路径重试。

### 控制台测试

```powershell
dotnet build .\Tests\Tests.csproj -c Release
& .\Tests\bin\Release\net48\V3Studio.Tests.exe
```

在关闭游戏的情况下运行测试，可以同时检查离线文件的替换与恢复。游戏运行时会检查写入拦截。在不传参数的情况下，控制台测试使用合成数据，在相对目录 `work` 下创建测试文件。传入测试用 .dat 副本或样本目录可额外检查成长表、技能、库存和编队。外部样本需要包含有效的已育成角色和可用空栏位。测试不应在 Steam 云存档目录中运行。

### 可选的实机只读检查

如需测试真实游戏的读取，可以启动游戏并进入本篇手册、可掷骰的棋盘菜单、抽卡菜单或迷宫据点，再按场景运行以下只读命令。计时检查只观察帧数，不启用倍速。

```powershell
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-live
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-clock
# 进入本篇或红鲑鱼的手册后运行
& .\Tests\bin\Release\net48\V3Studio.Tests.exe --read-story
```

在本篇实时连接状态下，`--read-live` 后可添加对应存档路径。工具只读比较此槽和活动对象的许可字段。如果进度未保存，差异属于正常情况。将 `--read-live` 用在抽卡选择界面则显示可用 G、钱包、显示值、机器等级、概率与价格。

### 界面测试

界面自动测试可以直接使用合成数据，不需要运行游戏或提供玩家存档。它编译独立的测试程序，用子进程模拟实时棋盘、战斗队伍、库存和独立的渲染、逻辑帧计时，检查切换档位、侧栏一键停止、断开恢复、草稿保留、棋盘数值应用和回退。测试截图会存放在当前目录下的 `work/ui-<编号>` 中。

```powershell
dotnet build .\Tests\Tests.csproj -c Release -p:GuiChecks=true -o .\ui-test
& .\ui-test\V3Studio.UiChecks.exe
```

## 文件组织

| 模块 | 职责 |
| --- | --- |
| [Model/GameData.cs](../../Model/GameData.cs) | 验证存档尺寸、标题、日期、角色布局，计算成长、额外数值与装备加成，按角色和栏位匹配队伍。 |
| [Model/Inventory.cs](../../Model/Inventory.cs)、[Options.cs](../../Model/Options.cs) | 库存序号、素材与装备、配方备料、队伍替换及手牌检查。 |
| [Model/Changes.cs](../../Model/Changes.cs) | 每一步在副本完成，确认字段白名单，记录撤销与重做，生成预览和逐字段差异。 |
| [Model/Catalog.cs](../../Model/Catalog.cs)、[Catalog.tsv](../../Model/Catalog.tsv) | 游戏数值与中文短标签。记录中使用游戏编号，不包含角色立绘、音频、剧情或玩家存档。 |
| [Storage/SaveFiles.cs](../../Storage/SaveFiles.cs) | 查找槽位、核对原文件、创建备份、临时文件替换、恢复和 SHA-256 校验。 |
| [Live/GameLink.cs](../../Live/GameLink.cs) | 只支持已核对的游戏程序哈希和活动模式对象。读取和应用分开授权，提交前重读，提交后验证。 |
| [Live/ActiveBoard.cs](../../Live/ActiveBoard.cs) | 从当前游戏任务取得正在育成的学生、日历、手牌和三种碎片，逐字段映射。 |
| [Live/ActiveDungeon.cs](../../Live/ActiveDungeon.cs) | 识别迷宫场景、出战队员、毕业角色、钱包与当前仓库。验证角色和物品的身份及所有权。 |
| [Live/GameClock.cs](../../Live/GameClock.cs)、[SpeedPage.cs](../../SpeedPage.cs) | 计时数据核对、独立倍速控制、逻辑帧率监测和可选快捷键。 |
| [Monitor.cs](../../Monitor.cs) | 可见时每 1.5 秒检查活动数据。棋盘与迷宫数据变动时跟随新状态。中断后无草稿则重试，有草稿则保留输入并暂停提交。 |
| [Live/ActiveGacha.cs](../../Live/ActiveGacha.cs)、[DrawResults.cs](../../Live/DrawResults.cs) | 识别当前抽卡机、菜单状态和余额，独立读取和核对结果。 |
| [Model/DrawHistory.cs](../../Model/DrawHistory.cs)、[DrawOdds.cs](../../Model/DrawOdds.cs) | 校验机器等级、千分比、价格和结果，按同一台机器的消费确认批次。 |
| [DrawMonitor.cs](../../DrawMonitor.cs)、[Storage/DrawLog.cs](../../Storage/DrawLog.cs)、[DrawPage.cs](../../DrawPage.cs) | 最小化时保持抽卡观察，协调多窗口，持久化批次，按条件筛选和导出 CSV。 |
| [Model/Story.cs](../../Model/Story.cs)、[StoryChanges.cs](../../Model/StoryChanges.cs)、[Story.tsv](../../Model/Story.tsv) | 本篇、礼物、羁绊和好感度，核对关联字段、库存顺序和变更范围。 |
| [Live/ActiveStory.cs](../../Live/ActiveStory.cs)、[StoryPage.cs](../../StoryPage.cs) | 识别本篇活动对象和场景，显示本篇、礼物、红鲑鱼页面。 |
| [Model/Locale.cs](../../Model/Locale.cs)、[Text.tsv](../../Model/Text.tsv)、[Names.tsv](../../Model/Names.tsv) | 四种语言的界面词条和按类别、编号查找的名称。表格内 `\s` 表示要保留的空格。 |
| [Shell.xaml](../../Shell.xaml)、其他界面文件 | WPF 界面、语言切换和草稿管理。 |
| [Tests](../../Tests) | 正式工程排除的独立测试程序。进程写入测试仅使用同一测试二进制启动的子进程，测试入口与伪数据不进入发布版。 |

## 适配记录

- 目标程序为 Steam 的 Dangan3Win.exe，测试版本 2186010。文件 SHA-256 为 `503073A67A2CC0056B7D11D400FB9736C65EEC46EC6877478E6FF1CCB6526438`。
- 育成与迷宫的共用存档区起点是 0xB534，长度为 0x25000。游戏中的载入缓存和当前活动模式对象可以同时存在。实现只使用带有三个正确反向引用的活动数据对象，并检查对应内存区域为已提交、可读写的私有数据页。
- 角色记录以 148 字节为一组。离线调整编队时只替换已有队员。若初始数据无法完整对应到角色库，编队功能会停止。原先无法识别的数据保持原样。
- 支持模板和物品名称的短标签用于识别游戏数值。研究时参照了 [V3SaveManager](https://github.com/IndacoSub/V3SaveManager) 的存档字段命名，以及 [Danganronpa-Tools](https://github.com/yukinogatari/Danganronpa-Tools/tree/master/drv3) 与 [danganronpa-v3-tools](https://github.com/wdominik/danganronpa-v3-tools) 中的格式资料。存档目录按本机 Steam 安装和 [PCGamingWiki 的存档位置资料](https://www.pcgamingwiki.com/wiki/Danganronpa_V3:_Killing_Harmony) 核对。
- 除本机存档副本外，还使用了 [Savegame.pro 样本](https://savegame.pro/pc-danganronpa-v3-killing-harmony-savegame/) 和 [3DM 样本](https://dl.3dmgame.com/patch/116090.html) 进行不同进度的兼容性检查。样本文件和任何第三方程序均不随工程分发。

## 1.6 版变更

- 抽卡时分别识别实际可用金额、共用钱包与菜单显示。两种入口都核对抽卡机、场景所有权、票券和结算状态。仅选择菜单允许修改 G，写入前核对旧值，失败时对已尝试字段逐项回退，最后回读三处。
- 统计页在前台或最小化时独立读取抽卡数据。按同一机器的前后金额或票数变化确认消费。连接前遗留的记录仅供查看。正常 G 概率按千分比换算，付款前保存机器等级、价格和概率。用券保底分列，缺少历史等级时留空。按楼层推算的静态表仅供参考。
- 本篇与红鲑鱼的实时读取核对场景、主角、脚本和活动对象。离线编辑可同时调整本篇和育成区。以操作重建本篇字段，单独限制资源、等级、奖品列表、已学技能、羁绊和好感度的位宽与范围，不开放剧情标记。
- 本机记录和语言偏好存放在 `%LOCALAPPDATA%\V3Studio`。统计日志只存数字、批次标识与时间，不存 Steam 账号、存档路径和进程地址。旧日志仍可读取。测试使用独立目录。
- 语言包含简体中文、繁体中文、英语和日语。界面和名称表均嵌入 EXE，不依赖网络。切换时先验证并暂存输入，保留已有草稿。

## 1.5 版变更

- 「本局手牌」显示 5 个可用位置。支持零手牌起步、重复牌、下拉换牌和逐张预览。发牌过程中暂时超过持有上限时，界面提示先在游戏内选牌。使用中或无法核对的记录不会被当作空位。
- 1.4 实时换牌只更新编号，游戏可能仍使用原来的效果。1.5 将编号、持有状态和本局对应的效果作为一条记录处理，回读同时验证三者。只允许使用本局已核对的效果。已知的错配可手动修复，未知引用会停用手牌编辑。
- 离线对局只修改文件已有的编号和状态字段，保留其他字节。实时效果只存在于工坊的实时快照中。实时写入失败时，逐项核对后撤回，避免覆盖游戏自己刚更新的内容。
- `Tests/HandChecks.cs` 与 `Tests/BoardChecks.cs` 覆盖 16 种牌、240 种不同卡牌间的替换与回退、步数、自动触发牌、旧版错配、占用保护、发牌冲突与中途失败。界面测试覆盖空手与满手、添加面板、应用与修复预览、恢复倍速和小窗口。`--read-live` 仅查看当前牌名和效果是否相符。

## 1.4 版变更

- 实时应用和回退共用一条处理路径。确认后记下实际运行的倍率，等调速线程完全停止再执行修改。只有数据回读通过、游戏进程和计时对象仍一致、帧计数没有倒退时，才会按确认选项恢复原倍率。计时恢复失败会单独提示，保留已核对的修改和相应的回退状态。
- 「游戏倍速」提供窗口内的恢复偏好，默认开启。预览可单独覆盖一次，打开预览不会暂停加速。手动关闭、写入失败和游戏退出均不自动重启。另一个工坊窗口控制倍速时，本窗口只显示测量结果和切换提示。
- 预览窗口只让清单滚动，小窗口也能看到警告和恢复选项。界面测试涵盖全部六档应用与回退、未启用的预选值、取消、手动停止、模拟写入中断、计时失效、双窗口和调整窗口大小。

## 1.3 版变更

- 1.2 的刷新固定使用首次连接的模式对象。游戏重新载入或切换后，旧引用可能失效。1.3 重新读取时检查当前模式对象及其三个管理对象。只读刷新允许重新定位。提交、失败回退和手动撤销仍绑定原对象，不能跟随重新分配的地址。每个连接生成独立的标识，即使两次读取的字节相同，旧修改也无法跨连接应用。
- 原先的四人编队来自迷宫保存用记录。实时模式现在清空这部分镜像，只在确认 RpgMainTask、队伍管理对象和角色身份后填入当前成员。毕业角色库、出战角色、装备栏和库存按独立对象核对。换人、换层、状态变化和资料尚未准备好时均会更新界面或暂停写入。手动 F5 支持在游戏重启后按版本校验重新连接。自动监视不会连接新的游戏进程。
- 出战队员的编辑页和全队按钮仅修改出战数据。毕业角色页修改游戏内角色库。卡片标志仍使用共用记录。离线存档沿用原有文件布局和同栏位同步规则。
- Tests/DungeonChecks.cs 在独立进程构造三组有意不同的数据，分别代表旧队伍、毕业记录和受伤的出战队员。测试涵盖按位置读写、装备加成、技能、物品、部分操作失败、换队、引用失效和连接替换。界面测试覆盖详情页、确认与回退、保留输入、自动重试以及延迟返回的旧读取结果。

## 1.2 版变更

- 1.0 版把保存用的中断记录当成了内存中的本局学生，日历还误用了两个地图节点中的第一个。现在通过活动场景和学生对象的关联读取本局角色。角色 ID、等级、稀有度、技能和八项属性来自同一条学生记录。没有当前棋盘时实时页面不会回退到存档快照。
- 存档中 0x2B534 为中断标志，0x2B538 和 0x2B53C 分别是从零开始的学年和月份。4 月对应 0，次年 3 月对应 11。0x2B56C 与 0x2B570 是棋盘位置，禁止写入。离线对局只有在中断标记和有效记录同时存在时才显示。手牌中特殊状态的卡保留原值。
- 实时应用前核对游戏版本、进程生命周期、目标数据区域与棋盘身份。实时界面使用与文件模式相同的逻辑字段，实际写入走专用字段映射。切换对局或状态改变时，过期草稿无法直接提交。回退仍只允许在相同会话且当前数据匹配时执行。
- 游戏倍速通过校验后，只调整两个每帧由游戏重置的计时起点。每个计时器的当前帧最多提前一次，不改系统时间、绝对时钟频率或游戏代码。正常情况下停止后由下一帧恢复。进程和对象身份变化、计数器重置或长时间没有新帧时停止。逻辑帧计数换算为实测倍率，机器负载和垂直同步会限制实际值。
- 启动时不连接游戏，正常连接和读取计时均为只读。只有用户确认应用、确认回退或显式启用倍速时才申请对应写权限。Alt + F8 需要用户勾选，断开计时或关闭窗口时注销。

## 测试边界

实机只读核对了当前棋盘的角色、等级、学年、月份、八项属性、五个技能槽、三色碎片、手牌及 16 种牌对应的效果和参数，以及迷宫当前队员、发言力和集中力变化、技能与装备、钱包、最深层变化及正常运行时的逻辑帧率。也在已有工坊窗口启用倍速时只读核对了多窗口提示。已只读核对抽卡机的金额、等级、价格、概率和一份保留的十连结果，比较本篇与红鲑鱼的全部可编辑区域和同进度槽位。消费识别、抽卡多窗口协调、写入、回退、角色变化、不同档位的速度和自动恢复使用独立测试进程。未对真实游戏执行加速或写入。实机效果可能受场景、驱动和机器负载影响。
