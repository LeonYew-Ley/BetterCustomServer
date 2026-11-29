# BetterCustomServer

BetterCustomServer 让 R.E.P.O. 0.5.4 的房主使用自己的 Photon 服务器，支持国际区和中国区。房主配置一次，房员通过 Steam 邀请加入时自动跟随。0.5.11 新增游戏内 `Enable Mod` 开关，可随时切回原生地区菜单和连接。

**Both host and players must install the same version.** 房主和房员都要安装同一版本。

## 安装

在 Gale 或 Thunderstore Mod Manager 安装 `LeonYew-BetterCustomServer`。手动安装时，先装 BepInEx 5.4.2305，再将 `BetterCustomServer.dll` 放入 `BepInEx\plugins\BetterCustomServer\`。

MenuLib 和 REPOConfig 都是可选组件。MenuLib 提供游戏设置里的地区勾选页，REPOConfig 提供插件配置页。也可以在游戏关闭后直接编辑 `BepInEx\config\errorawa.repo.customserver.cfg`。

## 房主设置

1. 注册或登录 Photon，在控制台新建 **Photon Realtime / PUN** 应用并复制 AppId。需要自建语音时，再创建一个国际区 **Photon Voice** 应用。 [Photon 控制台](https://dashboard.photonengine.com/zh-CN)
2. 如果要选 `custom.cn`，另外创建一个独立的 Realtime / PUN AppId 并申请中国区权限。收到开通确认后填入配置。 [中国区 Photon PUN 申请指南](https://github.com/LeonYew-Ley/BetterCustomServer/blob/main/docs/china-pun.md)
3. 打开 **REPOConfig → Better Custom Server → Server** 填写 AppId，或在 cfg 的 `[Server]` 段填写。

| 配置段 | 设置 | 默认值及用途 |
|---|---|---|
| `[Server]` | `Enable Mod` | `true`。在 **REPOConfig → Better Custom Server → Server** 修改并保存，重开地区菜单即可切换。关闭后按游戏原生逻辑连接，重新开启后可再次选择自建地区。 |
| `[Server]` | `Photon Pun Global AppId` | 留空。填写国际区 Realtime / PUN AppId，用于除 `custom.cn` 之外的自建地区。 |
| `[Server]` | `Photon Pun China AppId` | 留空。填写已开通中国区权限的 Realtime / PUN AppId，用于 `custom.cn`。 |
| `[Server]` | `Photon Voice AppId` | 留空。可选的国际区 Voice AppId。`custom.cn` 的语音使用国际区 `hk`。 |
| `[Server]` | `Use Voice Server` | `true`。允许自建语音。房主和房员各自可关闭，官方模式沿用游戏的语音设置。 |
| `[Custom Regions]` | 下方 18 个地区码，每个对应一个开关 | `hk`、`cn` 默认开启，其余默认关闭。控制本机菜单显示和测速的 `custom.*` 行。 |

旧版的 `C:\PhotonPunGlobal.txt`、`C:\PhotonPunChina.txt`、`C:\PhotonVoice.txt` 仍可读取。对应 cfg 字段留空时才会查找旧文件。

## 选择地区并开房

1. 在 **Settings → Custom Regions** 勾选要显示的自建地区。也可用 **REPOConfig → Better Custom Server → Custom Regions** 或编辑 cfg，例如在 `[Custom Regions]` 段填写 `eu = true`。三种方式共用配置，重新打开地区菜单即可看到变化。
2. 打开地区菜单，直接选择 `custom.<地区码>`，例如 `custom.hk` 或 `custom.cn`。菜单独立显示已勾选且有对应 PUN AppId 的自建行，官方地区和 **Pick Best Region** 只在原生列表中出现。
3. 照常创建 Steam 大厅并邀请好友。要更换地区或 AppId，重新创建大厅再发邀请。

![游戏设置页底部的 CUSTOM REGIONS 入口](https://raw.githubusercontent.com/LeonYew-Ley/BetterCustomServer/main/docs/images/settings-menu.png)

在游戏设置页底部点击 **CUSTOM REGIONS** 打开弹页。

![游戏设置中的 Custom Regions 弹页](https://raw.githubusercontent.com/LeonYew-Ley/BetterCustomServer/main/docs/images/custom-regions.png)

弹页提供 18 个独立开关。

![0.5.10 的自建地区列表，custom.hk 与 custom.cn 分别显示 87 ms 和 30 ms](https://raw.githubusercontent.com/LeonYew-Ley/BetterCustomServer/main/docs/images/region-list.png)

自建地区独立成一份列表，打开就能选。每行独立更新延迟，`…` 表示正在探测，数字是毫秒，`>999` 表示探测失败或没有可显示的结果。

可选地区码共 18 个：`asia`、`au`、`cae`、`eu`、`hk`、`in`、`jp`、`ru`、`rue`、`za`、`sa`、`kr`、`tr`、`uae`、`us`、`usw`、`ussc`、`cn`。自建连接需要你的 Photon 应用已开放相应地区。

## 房员如何加入

安装与房主相同的版本，双方开启 `Enable Mod`，再接受 Steam 邀请。房员的 AppId 可以留空，地区开关可按个人偏好设置。加入时插件从 Steam 大厅读取房主的 `BCS.Config`，自动使用房主选的模式和地区。想关闭自己的自建语音，就关闭 `Use Voice Server`。

## 模式和回退

| 场景 | 连接行为 |
|---|---|
| 在游戏内关闭 `Enable Mod` | 重开地区菜单后显示官方地区及 **Pick Best Region**。后续连接使用游戏自带 PUN 和语音设置，暂停 `BCS.Config` 同步。插件配置页仍可用。 |
| 在模组管理器中停用 BetterCustomServer | BepInEx 完全不加载插件，游戏原生运行。 |
| 全部 18 个自建地区关闭、启用的地区没有可用的 PUN AppId，或读取 AppId 时遇到格式错误 | 自动回退到完整的原生地区菜单，并在 BepInEx 日志中记录原因。 |
| `custom.cn` | 使用中国区 PUN。自建语音使用国际区 Voice AppId 和 `hk`。 |
| 其他 `custom.*` | 使用国际区 PUN 和所选地区。自建语音使用国际区 Voice AppId 和相同地区。 |
| 已选自建地区，但发起连接时对应的 PUN AppId 已不可用 | 游戏和语音按所选地区回退到官方设置。能否连接取决于官方应用是否开放该地区。 |
| 大厅配置缺失或无法解析 | 房员使用游戏原生连接。 |
| 自建模式下没有可用的 Voice AppId，或关闭自建语音 | 跳过自建语音连接。 |

## 常见问题

- **找不到自建地区**。检查 `Enable Mod`、对应地区开关和 PUN AppId，再重新打开地区菜单。AppId 或地区配置导致回退时，BepInEx 日志会记录原因。
- **自建行显示 `>999`**。确认本机填写了对应 PUN AppId、应用已开放该地区，并检查网络。房员本地留空时仍可跟随大厅里的房主配置。
- **进了大厅但连接超时**。确认双方版本一致，房主使用自己的 AppId，应用开放了所选地区。`custom.cn` 需要先收到中国区开通确认。然后请房主重建大厅。
- **自建语音连不上**。检查房主的国际区 Voice AppId，以及双方各自的 `Use Voice Server`。 [技术说明与排错](https://github.com/LeonYew-Ley/BetterCustomServer/blob/main/docs/technical.md)

## 其他模组

**NajLobby / JustRetry 1.1.2 高冲突风险。** 它也修改地区选择，且房主选区时会跳过游戏原来的处理。建议停用这版 NajLobby / JustRetry。需要晚加入或玩家管理，可尝试 **LateJoinPlus 1.2.2**，联机兼容待验证。需要存档保护，可用 **SaveProtectSimple 1.1.5**，已检查的补丁目标与地区菜单无重叠。

## 验证状态

- 离线检查覆盖 `Enable Mod`、Harmony 目标、18 个地区开关、原生列表回退、PUN 与 Voice 路由和房主配置同步。
- 隔离 Gale 档已用 REPOConfig 1.3.0、MenuLib 2.6.3 和 LateJoinPlus 1.2.2 验证游戏内切换、自建延迟、官方 PUN AppId 与大厅元数据清理。
- Steam 邀请、国区开房、语音、晚加入与失败重试仍待双机联机验证。

本改版基于 ERRORawa 的 v0.5.1（`1b4a526`）。上游未声明许可证。 [上游项目](https://github.com/ERRORawa/BetterCustomServer/tree/v0.5.1)
