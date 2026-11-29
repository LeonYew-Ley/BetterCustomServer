# 技术说明与排错

适用于 BetterCustomServer 0.5.9 和 R.E.P.O. 0.5.4。 [安装与设置](https://github.com/LeonYew-Ley/BetterCustomServer/blob/main/README.md)

## 地区菜单与 Harmony 挂钩

| 目标 | 作用 |
|---|---|
| `MenuPageRegions.GetRegions` 的 `MoveNext` | Transpiler 将官方地区发现的 `ConnectUsingSettings` 调用标记为原生连接。游戏按原顺序创建 **Pick Best Region** 和官方行。第二次 `PhotonNetwork.Disconnect()` 后，使用迭代器中的最后一行位置追加自建行，再由游戏重算滚动区。 |
| `MenuPageRegions.PickRegion` | 前缀识别 `custom.` 和 18 个已知地区码，记录已启用的自建选择，再把普通地区码传给游戏。普通地区和 Pick Best Region 会清除上一次自建选择。 |
| `LoadBalancingClient.ConnectUsingSettings` | 在游戏和语音连接前应用路由。自建路由使用复制后的 `AppSettings`。客户端再次连接时恢复插件上一次应用的 NameServer，官方地区发现始终使用原生设置。 |
| `VoiceFollowClient.ConnectOrJoinVoice` | 自建模式下，缺少 Voice AppId 或本机关闭自建语音时，跳过 `PunVoiceClient` 的语音连接。 |

原生地区来自 `RegionHandler.EnabledRegions`，显示原生 `Region.Ping`。游戏把普通地区码写入 `DataDirector.networkRegion`。插件根据运行时的自建选择、开关和原生地区码决定是否发布自建模式。全部开关关闭时沿用官方列表。已启用的自建行在官方列表生成后出现，可以在自己的测速结束前选择。

## MenuLib 与 BepInEx 配置

MenuLib 是软依赖（GUID `nickklmao.menulib`）。插件反射校验 `MenuAPI` 的设置注册、按钮、弹页和开关方法，以及弹页的追加行、打开和关闭方法。类型、参数、返回值或调用不兼容时静默停用集成。REPOConfig 的 BepInEx 复选框和 cfg 始终使用同一组设置。

`[Custom Regions]` 段含 18 个布尔项，默认开启 `hk` 和 `cn`。重开地区菜单后重新读取。禁用当前自建选项后，房主下次连接会发布官方模式。房员跟随大厅配置，本机地区开关只控制本机菜单。

## 自建地区延迟

- 按需要创建国际区和中国区各一个独立 `LoadBalancingClient`，使用本机 PUN AppId 调用 `ConnectToNameServer()`。查询从 `ns.photonengine.io` 或 `ns.photonengine.cn` 获取开放地区及端点，成功、失败或超时都会释放查询连接。
- `RegionPinger` 在后台测量已开放的端点，跨菜单最多 4 路并发。NameServer 查询和每个地区探测各限时 8 秒，整页自建探测限时 45 秒。主线程逐行更新 `…`、毫秒数或 `>999`。
- 菜单停用或销毁时，组件停止协程、断开独立客户端、清空队列并取消已启动的探测。Photon 探测在当前 DNS 查询或单次采样返回后结束并释放 socket。未退出的探测仍占用并发名额，完成回调只更新探测状态和计数。关闭动画期间的组件会随旧页面销毁，重开会创建新页面及探测组件。

## Steam 大厅元数据

房主创建大厅和发起游戏连接时写入 `BCS.Config`。载荷为 JSON 对象，最大读取长度为 2048 字符。常见载荷如下。

| 场景 | 载荷 |
|---|---|
| 官方选区或最佳地区 | `{"mode":"Official"}` |
| 自建 AppId 无法使用，按同区回退 | `{"mode":"Official","region":"cn"}` |
| 自建服务器 | `{"mode":"Custom","region":"cn","gameAppId":"<China PUN GUID>","voiceAppId":"<global Voice GUID>"}` |

`region` 使用普通地区码。自建模式要求 `region` 和有效的 `gameAppId`，没有 Voice AppId 时 `voiceAppId` 为空字符串。房员在连接前读取元数据。房员自己的 `Use Voice Server` 仍可关闭自建语音。大厅成员可以读取 AppId。

## 回退与排错

| 症状 | 检查与行为 |
|---|---|
| 自建选项缺失 | 检查 `[Custom Regions]`，重开地区菜单，等待官方行生成。MenuLib 弹页打不开时，用 REPOConfig 或 cfg。 |
| 自建延迟显示 `>999` | 检查本机 PUN AppId 对应的产品、地区权限和网络。房员可以在本机 AppId 为空时照常跟随房主加入。 |
| 选了自建地区但回到官方 | PUN AppId 缺失、格式无效或无法读取时，游戏与语音按同一区域回退并记录配置项。非空 cfg 值优先，留空时才查找 `C:\PhotonPunGlobal.txt`、`C:\PhotonPunChina.txt` 或 `C:\PhotonVoice.txt`。 |
| 好友进了大厅但连不上 | 核对版本与房主日志中的 `BCS.Config` 写入。元数据缺失或损坏时用原生连接。语法有效的 AppId 若未开通所选区域，Photon 仍可拒绝连接。填入游戏自带 AppId 会被插件拒绝。 |
| 自建语音连不上 | 确认国际区 Voice AppId 和本机开关。中国区游戏走中国区 PUN，语音固定用国际区 `hk`。其他自建地区的语音使用同一地区。 |

旧版 `Server Region` 值保留在 cfg，供切回旧版使用。迁移会移除旧的 `Use China Server`、`Max Player Count`、`Language` 和 `Log Output` 绑定。

## 兼容性

| 模组 | 已知情况 |
|---|---|
| MenuLib 2.6.3 | 会挂钩 `MenuPageRegions.Start`。0.5.9 使用迭代器的 `MoveNext` 挂钩，设置页调用另走软依赖反射。已离线核对 API 签名。 |
| NajLobby / JustRetry 1.1.2 | 高冲突风险。其 `PickRegion` 前缀可直接开房并跳过原方法，失败重试会恢复地区快照。插件声明自己的选区前缀优先执行，完整失败重试待联机验证。 |
| LateJoinPlus 1.2.2 | 可用于晚加入和玩家管理。检查过的补丁涉及 `NetworkConnect.OnJoinedRoom`、`OnConnectedToMaster`，仍待联机验证。 |
| SaveProtectSimple 1.1.5 | 可用于存档保护。检查过的补丁涉及存档删除、新游戏和回主菜单，地区菜单冲突风险较低。 |

## 构建与验证

需要 Windows、.NET SDK、.NET Framework 4.8 Targeting Pack、R.E.P.O. 0.5.4 和 BepInExPack 5.4.2305。默认从本机 Steam 安装目录及 Gale 缓存读取程序集。构建可用 `-p:GameDir=...` 和 `-p:BepInExCore=...` 覆盖路径，验证脚本支持 `-GameDir` 和 `-BepInExCore`。

```powershell
dotnet build -c Release
pwsh -NoProfile -File .\Verify-Build.ps1
pwsh -NoProfile -File .\Verify-AppIds.ps1
```

离线检查涵盖 Harmony 绑定、地区开关、路由、回退和大厅元数据。菜单关闭、重开、切区、实际延迟及双机联机需要游戏内验收。
