# BetterCustomServer

**R.E.P.O. 0.5.4 自定义 Photon 服务器，支持国际区与中国区。**

**Both host and players must install the same version.**
**房主和房员都安装同一版本。**

Thunderstore 包名：`LeonYew-BetterCustomServer`。

## 介绍

1. 允许玩家使用自己的 Photon Realtime / PUN AppId，包括中国区 `cn`。
2. 房主配置一次，配置写入 Steam 大厅；房员加入时自动读取。
3. 保留游戏原生 Steam 邀请、重试和晚加入流程，不接管大厅或人数。
4. 可选 Photon Voice；每个玩家都可以单独关闭语音。
5. 只修改 Photon 连接参数，不修改存档、密码、人数或玩家管理。

## 安装方法

用 Gale / Thunderstore Mod Manager 安装，或将 `BetterCustomServer.dll` 放到：

```text
BepInEx\plugins\BetterCustomServer\
```

### 一、创建 Photon 服务器

1. 前往 [Photon Engine](https://www.photonengine.com/) 注册或登录。
2. 进入 [Photon 控制台](https://dashboard.photonengine.com/)。
3. 创建一个 **Photon Realtime / PUN** 应用，复制它的 AppId。
4. 需要语音时，再创建一个 **Photon Voice** 应用并复制 AppId。

### 二、申请中国区 ID（可选）

只有使用 `cn` 区域时才需要。

1. 在 Photon 控制台创建一个**独立**的 PUN AppId。
2. 前往 [中国区光子云申请](https://vibrantlink.com/chinacloudapply)。
3. AppId 类型选择 **Photon Realtime / PUN**，填入刚创建的 AppId。
4. 填写项目资料并提交，等待确认邮件。
5. 开通后，把中国区 AppId 填进 `Photon Pun China AppId`，并将 `Server Region` 设为 `cn`。

完整步骤和官方链接见 [中国区 Photon PUN 申请指南](https://github.com/LeonYew-Ley/BetterCustomServer/blob/main/docs/china-pun.md)。

### 三、配置设置

进入游戏后打开 **REPOConfig → BetterCustomServer → Server**，或编辑：

```text
BepInEx\config\errorawa.repo.customserver.cfg
```

| 设置 | 用途 |
|---|---|
| `Photon Pun Global AppId` | 国际区 Photon Realtime / PUN AppId。 |
| `Photon Pun China AppId` | 已开通中国区权限的 PUN AppId。 |
| `Photon Voice AppId` | 可选的国际区 Photon Voice AppId；不用语音时可以留空。 |
| `Server Region` | 默认 `hk`。可选 `asia, au, cae, eu, hk, in, jp, ru, rue, za, sa, kr, tr, uae, us, usw, ussc, cn`。 |
| `Use Voice Server` | 是否允许 Photon Voice，默认开启。 |

## 用法

### 房主

1. 填好自己的 Photon AppId 和 `Server Region`。
2. 创建 Steam 大厅，使用游戏的 `INVITE` / Steam 好友邀请。
3. 修改配置后重建大厅，避免新旧连接参数混用。
4. `cn` 区域使用中国区 PUN；语音自动走国际区 `hk`。

### 房员

1. 安装与房主相同的版本。
2. 本地 AppId 可以留空。
3. 通过房主的原生邀请加入；插件会在连接前读取大厅里的 `BCS.Config`。
4. 想关闭语音时，把自己的 `Use Voice Server` 关掉。

房员本地 AppId 不会覆盖有效的大厅配置。换到另一个房主的大厅时，会重新读取那个大厅的配置。

## 区域与回退

- `cn`：游戏连接 `ns.photonengine.cn`；当前中国区不提供 Photon Voice，因此语音走国际区 `hk`。
- 其他区域：游戏和语音分别使用对应的国际区 AppId。
- 选择 `cn` 但没填中国区 AppId：记录警告并回退到国际区 `hk`。
- 没有可用 PUN AppId：房主沿用原生 Photon 连接。
- 没有 Voice AppId 或关闭 `Use Voice Server`：不建立 Photon Voice 连接。

旧版放在 `C:\PhotonPunGlobal.txt`、`C:\PhotonPunChina.txt`、`C:\PhotonVoice.txt` 的值仍可作为本地回退读取，但不再要求这些文件。

## 常见问题

**能进大厅，但连接超时**

先确认房主和房员版本一致，再确认房主填的是自己的 Photon AppId，不是 REPO 自带 AppId。`cn` 还需要单独开通中国区权限。

**区域页显示的延迟和实际不符**

原生区域页只是 REPO 的界面；本插件实际使用 `Server Region`。以房间连接和 BepInEx 日志为准。

**语音连不上**

中国区 `cn` 只用于游戏连接；语音需要可用的国际区 `Photon Voice AppId`，并保持 `Use Voice Server` 开启。

更多排错和实现细节见 [技术说明与排错](https://github.com/LeonYew-Ley/BetterCustomServer/blob/main/docs/technical.md)。

## 验证状态

- 已通过 Release 构建和离线检查：两个 Harmony 连接点、配置迁移、国区/国际区回退、房主与房员配置同步。
- 仍需两台机器和两个 Steam 账号做实机验收：原生邀请、国区开房、语音、晚加入、重试和 Steam 元数据到达时机。

## 来源

本地改版基于 ERRORawa 的 v0.5.1（`1b4a526`）。上游未声明许可证。
[上游项目](https://github.com/ERRORawa/BetterCustomServer/tree/v0.5.1)
