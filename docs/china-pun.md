# 中国区 Photon PUN 申请指南

选择 `custom.cn` 的房主需要一个已开通中国区权限的 Photon Realtime / PUN AppId。国际区自建和官方地区可直接跳过这一步。

## 创建 AppId 并提交申请

1. 登录 Photon 控制台，新建一个独立的 **Photon Realtime / PUN** 应用，复制它的 AppId。请为中国区单独建应用，国际区联机继续使用原有的 AppId。 [Photon 控制台](https://dashboard.photonengine.com/zh-CN)
2. 打开 VibrantLink 的中国区光子云申请页，选择 **Photon Realtime / PUN**。填写 Photon 账号的注册邮箱、新建的 AppId、申请人和项目资料，然后提交。 [中国区光子云申请](https://vibrantlink.com/chinacloudapply)
3. 等待申请结果邮件，也可在申请页使用「查询 AppID 状态」。VibrantLink 页面列出的免费开发额度为 20 CCU，通常在 1–3 个工作日处理。 [中国区 Realtime 配置说明](https://vibrantlink.com/resources/realtime-china-region)

## 配置并邀请好友

1. 收到开通确认后，在 **REPOConfig → BetterCustomServer → Server** 填写 `Photon Pun China AppId`。也可以编辑 `BepInEx\config\errorawa.repo.customserver.cfg` 的 `[Server]` 段。
2. 要用自建语音时，填写另建的国际区 `Photon Voice AppId`，保持 `Use Voice Server` 开启。`custom.cn` 的游戏连接走中国区，语音走国际区 `hk`。
3. 在游戏地区菜单底部选择 `custom.cn`。它默认开启。若看不到，在 **Settings → Custom Regions**（需 MenuLib）、REPOConfig 或 cfg 的 `[Custom Regions]` 段启用 `cn`，然后重开地区菜单。
4. 创建新的 Steam 大厅，再邀请好友。房员安装相同版本即可，加入时自动读取房主的 AppId 和地区。

中国区游戏连接使用 `ns.photonengine.cn`。地区行显示 `>999` 时，先检查本机 AppId、中国区权限和网络。 [安装与常见问题](https://github.com/LeonYew-Ley/BetterCustomServer/blob/main/README.md)

## Photon 官方文档

- [Photon Realtime 区域文档](https://doc.photonengine.com/realtime/v5/connection-and-authentication/regions)
- [Photon PUN 入门](https://doc.photonengine.com/pun/current/getting-started/pun-intro)
