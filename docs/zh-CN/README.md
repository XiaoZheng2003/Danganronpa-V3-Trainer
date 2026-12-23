<p align="center">
  <a href="../../README.md">English</a> &nbsp;·&nbsp; <strong>简体中文</strong> &nbsp;·&nbsp; <a href="../zh-TW/README.md">繁體中文</a> &nbsp;·&nbsp; <a href="../ja/README.md">日本語</a>
</p>

<p align="center">
  <img src="../assets/v3-studio.png" alt="V3 育成工坊" width="72" height="72">
</p>

<h1 align="center">V3 育成工坊</h1>
<p align="center">适用于 Steam 版《<strong>弹丸论破 V3</strong>》的非官方单机修改器，支持离线存档编辑和实时修改。</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0"><img src="../assets/release.svg" alt="release v1.6.0" height="20"></a>
  <img src="../assets/platform.svg" alt="platform Windows x64" height="20">
  <img src="../assets/runtime.svg" alt="runtime .NET Framework 4.8" height="20">
  <a href="../../LICENSE"><img src="../assets/license.svg" alt="license MIT" height="20"></a>
</p>

<p align="center">
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/Danganronpa-V3-Trainer-v1.6.0-win-x64.zip"><strong>下载便携包</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/V3Studio-1.6.exe">单独下载 EXE</a> &nbsp;·&nbsp;
  <a href="guide.md">图文说明</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/tag/v1.6.0">更新说明</a> &nbsp;·&nbsp;
  <a href="https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/releases/download/v1.6.0/SHA256SUMS.txt">SHA-256</a>
</p>

**1.6 版新增** · 支持本篇和红鲑鱼模式。抽卡时可以同步三处 G 余额，连接后记录的每批抽卡都会保留当时的机器等级和概率。

## 功能一览

| 工坊页面 | 可以做什么 |
| --- | --- |
| [本局育成](guide.md#本局育成) | 修改棋盘上正在育成的学生，调整月份、等级、八项属性、技能和三色碎片。手牌最多 5 张，可新增或替换。 |
| [育成角色与角色卡片](guide.md#育成角色与角色卡片) | 每名角色最多有 3 个毕业栏位。可批量强化角色，也可单独解锁 159 张角色卡中的任意一张。 |
| [绝望迷宫](guide.md#绝望迷宫) | 跟踪当前出战队伍，查看装备加成、恢复发言力和集中力、修改持有 G。离线模式可调整编队。 |
| [素材与装备](guide.md#素材与装备) | 查询 200 种素材的掉落楼层和 200 件装备的配方。离线模式可补充库存、换装和备料。 |
| [抽卡统计](guide.md#抽卡统计) | 对比 N、S、U 的设定概率与实抽比例，查看逐卡顺序、重复卡折算的素材和花费，按条件筛选后导出 CSV。 |
| [本篇与审判](guide.md#本篇与审判) | 调整黑白熊徽章、赌场代币、经验、审判难度与羁绊，管理 48 项辩论技能和 116 项礼物。 |
| [红鲑鱼模式](guide.md#红鲑鱼模式) | 调整 15 位角色的好感度，补充外出票、黑白维他命 V3 和爱情钥匙。好感度不会自动触发结局。 |
| [游戏倍速](guide.md#游戏倍速) | 提供 1.25× 至 4× 六档速度，显示实测倍率。可启用 **Alt + F8** 在倍速与原速之间切换。 |

## 快速上手

需要 **Windows x64** 和 **.NET Framework 4.8**。解压后运行 `V3Studio-1.6.exe`。工坊启动时默认离线，左下角可切换语言。

- **修改存档**　退出游戏，等 Steam 云同步完成。核对槽位和日期。改好数值后，先用「导出副本」保存到新文件。写回原槽位前，工坊会[自动备份原档](guide.md#备份与恢复)。
- **边玩边改**　在游戏里读档，停在掷骰菜单、迷宫据点、抽卡次数选择界面或手册。点击「连接游戏」，核对目标后选「预览并应用」。回到游戏重新打开菜单检查数值。要保留修改，请在游戏里另存到其他槽位。

> [!IMPORTANT]
> 实时修改和倍速属于实验功能，仅适配 Steam 构建 `2186010`。实机测试仅做了只读核对，写入和调速已在[独立测试进程](guide.md#验证范围)中验证。战斗、过场、切换场景或保存时请勿应用修改。

## 常见问题

<details>
<summary>为什么出战队员的属性和毕业记录不同？</summary>

当前队员可能已经受伤，装备也会影响数值。进入「绝望迷宫」，确认右上角显示「实时出战」，用绿色区域的含装备数值对照游戏。换人后若仍显示旧队伍，等菜单稳定后按 **F5**。[查看队员对照示例](guide.md#绝望迷宫)

</details>

<details>
<summary>为什么换牌后仍触发原来的效果？</summary>

关闭游戏里的卡片列表，回到掷骰菜单重新读取。若牌名下出现红字「实际效果」，点击「按牌面修复」，再预览并应用。[查看手牌修复步骤](guide.md#添加替换与修复手牌)

</details>

<details>
<summary>为什么钱包里有 G，抽卡时却用不了？</summary>

停在单抽或十连选择菜单，在「抽卡统计」核对「可用」「钱包」「显示」三处金额。要保留钱包的数值，可点「按钱包同步」，预览并应用。等「正在记录」出现后再抽卡。[查看余额同步示例](guide.md#三处-g-不一致时)

</details>

<details>
<summary>应用修改后能自动恢复倍速吗？</summary>

默认会。工坊在写入期间暂停加速，核对成功后恢复原倍率。若这次想保持 1×，可在确认窗口取消自动恢复。[查看倍速设置](guide.md#修改后恢复倍速)

</details>

## 文档与反馈

[图文使用说明](guide.md) · [快捷键](guide.md#快捷键) · [连接与排错](guide.md#常见问题) · [编译与测试](build.md) · [多语言文档](../README.md) · [反馈问题](https://github.com/XiaoZheng2003/Danganronpa-V3-Trainer/issues)

工坊采用 [MIT 许可证](../../LICENSE)，不包含游戏文件或玩家存档。
