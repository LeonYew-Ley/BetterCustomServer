# 中国区 Photon PUN 申请指南

适用于想让 R.E.P.O. 使用 `Server Region = cn` 的房主。普通国际区联机不需要这一步。

## 先准备什么

- 一个 Photon 账号。
- 一个**新的、独立的中国区 AppId**：格式是 `xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`。
- 项目名称、用途和联系方式。申请资料必须真实；不要提交账号密码。

AppId 在 Photon 控制台创建：

<https://dashboard.photonengine.com/zh-CN>

创建时选择与 R.E.P.O. 对应的 Photon Realtime / PUN 产品，然后把该 AppId 拿去申请中国区权限。不要在申请页复用国际区正在用的 AppId。

## 申请

Photon 中国区入口：

<https://www.photonengine.cn/>

该入口会转到 Exit Games 授权的中国区服务商 VibrantLink。免费申请页：

<https://vibrantlink.com/chinacloudapply>

页面当前写明：

- 面向开发、学习和项目评估提供 **20 CCU** 免费开发额度。
- 提交后一般 **1–3 个工作日**处理，节假日或申请量大时可能延后。
- 不保证一定开通。
- 审核通过后，确认邮件会发到 Photon 账号邮箱。
- 不要提供 Photon 账号密码；服务商也不会索要。

填写顺序：

1. 申请者姓名或工作室 / 公司名称。
2. Photon 全球站点注册邮箱。
3. AppId 类型选择 Photon Realtime / PUN。
4. 填入新建的独立 AppId。
5. 填写项目资料并同意使用条款。
6. 等待邮件；无回复时可用页面上的“查询 AppID 状态”。

## 配到本插件

收到开通确认后：

1. 进入 **REPOConfig → BetterCustomServer → Server**。
2. 把中国区 AppId 填到 `Photon Pun China AppId`。
3. 把 `Server Region` 设为 `cn`。
4. 需要语音时，另外填写国际区 `Photon Voice AppId`。
5. 重建 Steam 大厅，再邀请房员。

房员不需要填写中国区 AppId；只要安装同一版本，并让房主发布大厅配置即可。

## 注意

- 中国区节点使用 `ns.photonengine.cn`。
- 当前中国区不提供 Photon Voice；插件在 `cn` 下会把语音放到国际区 `hk`。
- Photon 控制台里的区域白名单、额度或产品权限变化可能影响连接。
- AppId 不是账号密码，但能标识你的 Photon 项目；不要公开分享控制台账号或令牌。

## 官方与授权资料

- Photon 控制台：<https://dashboard.photonengine.com/zh-CN>
- Photon Realtime 区域文档：<https://doc.photonengine.com/realtime/current/reference/regions>
- PUN 入门：<https://doc.photonengine.com/pun/current/getting-started/pun-intro>
- 中国区入口：<https://www.photonengine.cn/>
- 中国区免费申请：<https://vibrantlink.com/chinacloudapply>
- 中国区 Realtime 配置说明：<https://vibrantlink.com/resources/realtime-china-region>

链接与页面口径核对时间：2026-11-29。
