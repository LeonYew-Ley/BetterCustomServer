# 技术说明与排错

本文面向维护者。普通安装和设置请看仓库根目录的 `README.md`。

## 实现范围

插件只负责 Photon 连接参数，不接管大厅、邀请、人数、密码、存档或晚加入逻辑。

当前 DLL 只有两个 Harmony 前置补丁：

- `Photon.Realtime.LoadBalancingClient.ConnectUsingSettings`：在游戏或语音连接前替换 AppId、区域和 NameServer。
- `Photon.Voice.VoiceFollowClient.ConnectOrJoinVoice`：在语音被禁用或没有 Voice AppId 时跳过连接。

插件 GUID 保持为 `errorawa.repo.customserver`，包内部名保持为 `BetterCustomServer`。

## 连接路由

`cn` 区域：

- 游戏：`ns.photonengine.cn`，使用 `Photon Pun China AppId`。
- 语音：`ns.photonengine.io`，使用 `Photon Voice AppId` 和 `hk`。
- 缺少中国区 AppId：记录警告，游戏回退到国际区 `hk`。

其他区域：

- 游戏和语音分别使用各自 AppId，并连接同一个 `Server Region`。
- `FixedRegion` 在连接时设置；区域发现页面使用空 `FixedRegion`，避免覆盖游戏自己的选服流程。

AppId 必须是自己项目里的 GUID。插件会拒绝 REPO 自带的 PUN AppId，避免误用官方应用。

## 房主配置同步

插件订阅 `SteamMatchmaking.OnLobbyCreated`，只在创建成功且当前用户是大厅所有者时发布配置。

大厅元数据键：

```text
BCS.Config
```

JSON 字段：

```json
{
  "globalAppId": "...",
  "chinaAppId": "...",
  "voiceAppId": "...",
  "region": "hk",
  "china": false
}
```

房主在已有大厅发起游戏连接时也会重新发布本地配置。房员在连接前读取并校验 JSON；大厅不存在、房主身份不明、键缺失或 JSON 无效时，回退到本地配置。

大厅成员可以读到 AppId。AppId 不是账号密码，但它标识 Photon 项目；不要把它当作秘密令牌使用。

## 配置优先级

1. 房员所在大厅的 `BCS.Config`。
2. 房员本地 `REPOConfig` / cfg。
3. 旧版 `C:\Photon*.txt` 文件。
4. 游戏原生 Photon 连接。

房主始终以本地配置为准，并在建房或发起连接时发布。

## 与 JustRetry / LateJoinPlus 共存

本机检查的是 NajLobby（JustRetry）1.1.2 和 LateJoinPlus 1.2.2。

- 未发现与本插件相同的 Harmony 补丁目标。
- `INVITE`、重试、晚加入和玩家管理仍由这些模组及游戏本身负责。
- 这些模组更新后可能新增大厅或网络补丁，升级后应重新核对补丁目标。

## 排错

### 房间能建，但房员连接超时

- 房主和房员必须使用相同版本的 BetterCustomServer。
- 确认房主填的是自己的 Photon AppId，不是 REPO 自带 AppId。
- 使用 `cn` 时，确认 Photon 控制台已显示中国区权限。
- 修改配置后重建大厅，不要沿用旧大厅。

### 房员没有读到房主配置

- 确认房主创建大厅后没有立刻修改本地配置。
- 查看房主日志里是否有 `BCS.Config` 写入失败警告。
- 让房员重新进大厅；配置只在连接前读取。
- 旧版房主不会发布 `BCS.Config`，房员需要在本地填写匹配配置。

### 语音没有声音

- 房员的 `Use Voice Server` 必须开启。
- 房主要提供可用的 `Photon Voice AppId`。
- `cn` 区域语音仍走国际区 `hk`；中国区云当前不提供 Photon Voice。
- 只连接游戏、不需要语音时，把 Voice AppId 留空即可。

### 区域列表和实际延迟不一致

REPO 原生区域页不会被替换。插件在 `ConnectUsingSettings` 阶段覆盖实际连接参数，因此以 `Server Region` 和房间连接结果为准。

### 旧配置迁移

旧版的 `Use China Server`、带空格的区域值和 `Language` 设置会在绑定配置时清理或迁移。旧的 C 盘 txt 只作为本地回退，不再要求存在。

## 构建与检查

环境要求：

- Windows
- .NET SDK
- .NET Framework 4.8 Targeting Pack
- R.E.P.O. 0.5.4
- BepInEx 5.4.23.5

```powershell
dotnet build -c Release
pwsh -NoProfile -File .\Verify-Build.ps1
pwsh -NoProfile -File .\Verify-AppIds.ps1
```

默认从 `D:\SteamLibrary\steamapps\common\REPO` 和 Gale 的 BepInExPack 缓存读取程序集。可用 `-GameDir`、`-BepInExCore` 指向其他位置。

## 尚未实现的方案

### 官方 / 自定义服务器切换

当前行为是“有自建 AppId 就覆盖，没有就沿用官方连接”。如果要加显式开关，建议使用三态而不是布尔值：

```text
Official / Custom / Auto
```

这样能表达“只用官方”“只用自建”“有配置才自建”。实现时需要在两个 Harmony 前缀里统一判断，并避免 `cn` NameServer 在切回官方后残留。运行时切换还必须重建 Photon 连接；不能只改配置就让房间中途换服务器。

风险：

- 大厅配置同步需要同样携带模式，否则房主和房员可能一边官方、一边自建。
- 语音连接和大厅元数据必须在同一次连接流程里切换。
- 切回官方时要清理 `NameServerHost`，否则可能继续访问 `ns.photonengine.cn`。

### 合并官方和自定义区域列表

当前 `Server Region` 是独立的纯区域码列表，不修改 REPO 原生菜单。

合并列表的可行方向：

- 在原生区域菜单中追加自定义项，并让 `ConnectUsingSettings` 识别新项。
- 保留原生区域页，只把“实际连接区域”映射到配置值。

风险：

- JustRetry 也修改区域选择和菜单；直接 patch `MenuPageRegions` 容易冲突。
- 原生菜单使用游戏自己的区域枚举和延迟探测，混入自定义项后需要单独定义显示文本、排序和 ping 行为。
- 连接失败时的回退路径会比现在复杂。

本轮不实现切换或合并列表。优先保持当前的独立 `Server Region`，除非实机证明玩家确实需要从原生菜单直接选择自建区域。
