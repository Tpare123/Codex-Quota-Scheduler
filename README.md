# Codex 额度调度器

**简体中文** · [English](README.en.md)　｜　[下载最新版本](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest) · [反馈问题](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose) · [参与开发](CONTRIBUTING.md)

在 Windows 和 Android 上查看 Codex 五小时与每周额度，按账号安排单次或重复任务。电脑上因额度用尽而中断的会话，可以选中后按优先级续跑。

**制作与维护 [Tpare123](https://github.com/Tpare123)**。项目需求、交互设计和测试反馈由作者提供，大部分代码及文档由 OpenAI Codex 辅助完成。个人独立项目，与 OpenAI、GitHub 无官方关联。

> **“激活”会发送一次真实请求，可能消耗额度。** 它不会增加额度、提前重置或绕过限制。ChatGPT 与 Codex 是否共用额度取决于账号和套餐。任务完成也不能单独证明新的五小时窗口已经开始。[了解官方额度规则](https://help.openai.com/en/articles/20001625-understanding-chatgpt-and-codex-shared-usage-limits)

## 下载与安装

| 平台 | 首个正式版本 v1.9.0 | 使用条件 |
| --- | --- | --- |
| Windows | [便携版 ZIP](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.9.0/CodexQuotaScheduler-1.9.0-Windows.zip) | 推荐 Windows 10 / 11，.NET Framework 4.8、[WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Android | [安装包 APK](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.9.0/CodexQuotaScheduler-1.9.0-Android.apk) | Android 8.0 及以上。界面需要 WebView 87+，独立登录需要支持多配置文件的 WebView |

从 [Releases](https://github.com/Tpare123/Codex-Quota-Scheduler/releases) 下载带平台名称的文件，Source code 是源代码。可用 [SHA-256 校验表](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.9.0/SHA256SUMS.txt) 核对文件。Windows 版没有受信任的发布者签名，系统可能提示未知发布者。Android 包已签名。请确认来源，不要关闭系统保护。

## 第一次使用

1. **Windows**　完整解压到可写文件夹，保留 `runtimes` 目录，启动 `ShiQi.exe`。使用 [Codex CLI](https://developers.openai.com/codex/cli/) 登录自己的账号，点击刷新。本机激活、额度读取和续跑依赖 CLI。关闭窗口默认保留托盘进程。
2. **Android**　安装 APK，选择「连接 ChatGPT」，填入账号邮箱后在应用内完成官网登录。点击右上角刷新即可同步。每个账号有独立的登录环境，登录过期需重新验证。看到「约」表示重置时间由官网倒计时估算。
3. **安排计划**　选择账号，设置自定义时间或重置后延迟。支持单次、每天、工作日和自选星期。五小时与每周延迟分别记忆。「保存草稿」只保存到本机，选择「创建并自动检验」后要看核验结果。状态不明时先检验原任务，避免重复提交。
4. **查看与更新**　完成的单次任务进入「执行记录」。点右上角 GitHub 图标可查看项目、作者和更新。检查更新只查询正式版，发现新版后由你选择下载和安装。Windows 更新前先从托盘退出，Android 请使用同签名的新版覆盖安装。

![Windows 演示账号的额度概览和续跑入口](docs/windows.png)

<details>
<summary>查看 Android 的 GitHub 与更新面板</summary>

<img src="docs/android.png" width="320" alt="Android 更新面板预览">

两张图使用演示数据或空白账号。手机图为移动视口预览。
</details>

## 哪些任务可以在关机后运行？

| 任务 | 执行位置 | 条件 |
| --- | --- | --- |
| 云端定时任务 | ChatGPT | 成功创建后由官网执行，电脑可关机。时间可能有偏差，模型与任务可用性由官网决定 |
| 本机任务 | Windows | 电脑开机、调度器运行、网络和目标账号可用 |
| 续跑队列 | Windows | 按排序执行并跳过忽略项。桌面 Codex 未运行时尝试轻量请求并保留队列。续跑可能修改原工作区 |
| 手机控制电脑 | 可信局域网 | Windows 点「连接手机」，Android 在设置中配对，核对两端配对码。不要将 TCP 38467 暴露到公网 |

云端与本机的排期分别保存。删除本机记录不会取消官网任务，改期或取消后请核对官网。自动清理默认仅处理本应用确认归属且确认完成满三天的单次任务。手机需打开应用且登录有效。多设备离线同时操作不能保证去重。

## 隐私、反馈与贡献

账号资料、任务和历史记录留在设备上。使用云端服务会访问 OpenAI，配对后电脑会向获授权的手机提供额度和任务数据。详情见[隐私说明](PRIVACY.md)。网页版改动、网络异常或登录限制可能影响自动化。首次发布已做本地回归测试，未覆盖所有设备和账号类型。

- 发现问题或有功能建议，请[提出 Issue](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose)，附版本、系统、复现步骤和预期结果。请先遮盖邮箱、账号编号、路径和对话内容，切勿上传登录文件或令牌。
- 想完善兼容性或翻译，欢迎看[构建与贡献说明](CONTRIBUTING.md)并提交 Pull Request。
- 如果它帮你省下了反复查看额度的时间，欢迎在页面右上角点一个 **Star** ⭐，方便以后找到项目。

[MIT 许可](LICENSE) · [第三方声明](THIRD_PARTY_NOTICES.md) · [安全反馈](SECURITY.md)
