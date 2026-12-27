# Codex 额度调度器 · Codex Quota Scheduler

**简体中文** · [English](README.en.md)　｜　[下载正式版](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest) · [提交 Issue](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose) · [参与开发](docs/CONTRIBUTING.md)

[个人软件目录](https://tpare123.github.io/#dev) · [更新日志](CHANGELOG.md) · [MIT 许可](LICENSE)
**Codex 额度用完了，等它恢复后，先继续哪条会话？**

在 Android 手机上查看五小时和每周额度，安排 ChatGPT 云端定时任务。也可以配对 Windows 电脑，把因额度耗尽而中断的 Codex 会话排好顺序，让电脑在额度恢复后按优先级自动续跑。

*Windows + Android · Codex quota monitor · Scheduled warmup via ChatGPT Tasks · Priority queue for session auto-resume*

| 查看额度和重置时间 | 区分已核验任务与草稿 | 配对后调整续跑顺序 |
| :---: | :---: | :---: |
| ![Android 额度概览，22:20 重置，22:25 计划执行](docs/phone-home.png) | ![同一账号的单次云端任务和工作日草稿](docs/phone-tasks.png) | ![优先修复登录超时，再补测试，忽略文档任务](docs/phone-queue.png) |

*以上为 Android 界面演示，使用虚构数据。点击图片可放大。*


在「偏好设置 → 官网任务自动清理」（Android 为「官网自动清理 → 修改」）中选择立即清理，或按账号开启自动永久删除。默认关闭。仅处理本机有创建凭据的已完成单次任务，检查最近侧栏已加载的聊天、完整任务编号、激活指令与唯一回复「1」。缺少凭据、继续聊过、菜单或确认框不匹配时跳过。请勿在清理期间同时编辑相关聊天。自动检查需要应用运行，手机需在前台。删除无法恢复，官网定时任务保留策略和本机执行记录独立。

## 今晚 22:20 额度重置，你会怎么安排？

现在是 21:40，五小时额度已用完，周额度还剩 63%。你希望关机后定时发一条请求，还是让电脑继续写代码？

| 你的目标 | 选择 | 到点会发生什么 |
| --- | --- | --- |
| 准备关机，想在重置后 5 分钟发一条轻量请求 | **ChatGPT 云端** | 先确认官网已创建 22:25 的任务。之后由 ChatGPT 执行，不依赖电脑或手机保持在线 |
| 电脑开着，想优先修复登录超时，再补回归测试 | **Windows 续跑队列** | 把修复排第一，测试排第二，忽略文档任务。到点由电脑检查登录、额度和 Codex 桌面端，再依次尝试续跑 |
| 还没确定要继续哪个项目 | **只查看额度** | 点击刷新，查看剩余额度、倒计时和上次同步时间。无需创建激活任务 |

> **轻量激活（warmup）会发送真实请求，可能消耗额度。** 它不能增加额度、提前重置或绕过限制。ChatGPT 任务执行成功也不能证明 Codex 的五小时窗口已开始。是否共享额度取决于账号、套餐和所用功能，请以[官方用量说明](https://help.openai.com/en/articles/20001625-understanding-chatgpt-and-codex-shared-usage-limits)和实际用量页为准。

## 为什么选它？

- **手机单独就能用。** 在 Android 上可以查看额度、创建和核验云端任务。只有需要操作电脑上的项目时才需要配对。关机期间，云端任务无法读写电脑里的工程。
- **可以挑选要继续的工作。** 续跑队列只列出最近一轮因额度耗尽而中断的会话。拖动排序，勾选本次要跑的项目，暂时不想动的点「忽略」。电脑执行前会重新检查，已经忽略的项目会跳过。
- **计划按账号管理，续跑按本地目录排队。** 五小时和每周重置的延迟分别保存。同一 Codex 目录内切换账号后，续跑顺序和忽略状态保留。立即续跑或新建指定会话续跑时，请确认电脑上当前登录的账号有权处理原会话和项目。
- **提交时断网，恢复连接后先查再试。** 应用会核对官网上的任务编号、时间和重复规则。发现同一账号的云端时段重叠时会阻止重复创建。提交结果不明确时，可以重新检验原任务。

## 下载与安装

| 平台 | 正式版 v1.13.0 | 使用条件 |
| --- | --- | --- |
| Windows | [下载便携版 ZIP](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.13.0/CodexQuotaScheduler-1.13.0-Windows.zip) | 推荐 Windows 10 / 11，.NET Framework 4.8、[WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Android | [下载 APK](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.13.0/CodexQuotaScheduler-1.13.0-Android.apk) | Android 8.0 及以上，界面需 WebView 87+，独立登录需 WebView 支持多配置文件 |

从 [Releases](https://github.com/Tpare123/Codex-Quota-Scheduler/releases) 下载带平台名称的文件，Source code 是源码。请核对 [SHA-256 校验表](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.13.0/SHA256SUMS.txt)。Windows 版暂无受信任的发布者签名，系统可能提示未知发布者。Android 包已签名。请保留系统安全防护。

<details>
<summary>如何校验下载文件并保留现有设置？</summary>

在 Windows 下载目录打开 PowerShell，按实际文件名执行下列命令。下载了哪个包就检查哪一行。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\CodexQuotaScheduler-1.13.0-Windows.zip
Get-FileHash -Algorithm SHA256 -LiteralPath .\CodexQuotaScheduler-1.13.0-Android.apk
```

将输出与同一版本校验表中同名文件的完整摘要比对，忽略字母大小写。不一致时先停止安装。升级 Windows 版前从托盘退出，完整解压到新目录，验证后再切换快捷方式。Android 请直接覆盖安装。若系统提示签名冲突，先核对包来源，避免卸载导致本机记录丢失。

</details>

### 用手机独立安排云端任务

1. 安装 APK，点「连接 ChatGPT」，填写账号邮箱，在应用内的官网页面完成登录。点右上角刷新，核对账号和同步时间。重置时间前有「约」表示由网页倒计时估算。
2. 点「新建计划」→「ChatGPT 云端」。例如选「下一次五小时额度重置」，延迟填 5 分钟。周额度已用完时，先看周重置时间。两种延迟分别记忆，可以设为 0。
3. 如果想像闹钟一样使用，改选「每天」「工作日」或「每周」，例如每周一、三 07:30。云端按提交的时间或重复规则运行，**不会在每次执行前重新读取额度推算时间**。
4. 点「创建并自动检验」，查看计划卡片上的核验结果。只有草稿时，关机后不会执行。登录失效、官网改版或套餐不支持时，可能需要重新登录或调整计划。[了解 ChatGPT 定时任务](https://help.openai.com/en/articles/10291617-tasks-in-chatgpt)

### 在 Windows 上恢复中断的 Codex 会话

1. 完整解压 ZIP 到可写文件夹，保留 `runtimes`，运行 `ShiQi.exe`。用 [Codex CLI](https://developers.openai.com/codex/cli/) 登录目标账号并刷新。Windows 读取额度、本机激活和续跑依赖 CLI。
2. 打开「续跑队列」→「重新扫描」。检查会话及目录，拖动右侧手柄排序。点「按顺序安排续跑」。**没有勾选时，默认安排全部未忽略项**，请核对排程窗口中的列表。
3. 选自定义时间、五小时重置、每周重置或「额度均恢复」。本机重置计划可选仅下一次或每一次，并可限制执行星期和时段。
4. 电脑需保持唤醒、联网，调度器需运行，关闭窗口默认保留托盘进程。续跑还要求 Codex 桌面客户端运行。**续跑会使用原模型额度，并可能写入原工作区。**

![Windows 演示账号的额度概览和续跑入口](docs/windows.png)

### 从手机调整电脑的续跑队列

在同一可信局域网内打开两端，电脑可使用网线或 Wi-Fi。手机进入「续跑」，选择发现的电脑，核对两边的配对码，只在电脑确认一次。以后进入队列会自动重连。若网络隔离、VPN 或防火墙阻止发现，可在设置中手动填写电脑地址。Windows「连接手机」可关闭连接、允许更换手机或撤销配对。仅在可信网络允许 UDP 和 TCP 38467，不要映射到公网。

同一个 Codex 本地目录的账号共享队列、排序和忽略状态。点击「继续」或新建指定会话的续跑计划后，执行时使用电脑当前登录。额度不足即停止，保留待处理任务，不自动切换账号。请确认当前账号可以访问该项目和原会话上下文。不同 CODEX_HOME 的会话文件仍隔离，旧定时计划保留原账号绑定。

**找不到电脑或换了手机？** 在电脑「连接手机」确认连接已开启。自动搜索无结果时，在手机点「手动连接」，填写电脑显示的局域网 IPv4 地址。如果之前绑定了另一部手机，在电脑点「开启连接并允许新手机配对」，两分钟内重新配对。授权新手机会替换原手机。

## 常见问题

### 只用 Windows，能自动激活吗？

可以。新建激活时选「ChatGPT 云端」，按提示在内置窗口登录对应账号并创建任务。也可以点「改用本机计划」，在电脑上安排轻量请求。两种方式选一种即可。Windows 本机定时激活会检查是否已有计时窗口，云端任务会按官网排期执行。

### Codex 桌面客户端没开，会丢掉队列吗？

不会。Windows 调度器仍在运行时，如果第一条续跑前发现桌面客户端没启动，会保留队列，在条件允许时尝试一次普通轻量激活。若客户端在批次中途退出，剩余任务留在队列中。电脑关机或休眠时，本机计划无法按时执行。

### 如何判断自动激活有没有成功？

| 看到的状态 | 它能说明什么 | 下一步 |
| --- | --- | --- |
| 草稿 | 只保存在当前设备 | 要执行需提交并检验 |
| 待核实、时间不符、匹配多条 | 无法确认官网上的唯一对应任务 | 先点原任务的「检验」或「自动检验」，避免再次提交 |
| 官网已核验 | 找到了与计划匹配的排期 | 到点后查看官网结果和执行记录 |
| 官网已完成 | 官网报告本次任务已完成 | 刷新目标账号的用量页，单独检查五小时重置时间是否变化 |

### 会不会重复消耗额度？可以清理旧任务吗？

Windows 对本机已知的同账号、同一分钟云端激活，会跳过重复的本机定时轻量请求。多设备离线操作或在官网手动建任务时，无法保证全局去重。建议选一台设备管理同一条计划。

完成的单次任务归入「执行记录」，重复计划保留在列表中。自动清理按账号设置，默认清理确认归本应用创建且已完成满三天的单次云端任务，也可只保留最近若干条或关闭。手机清理需应用打开且登录有效。

### 如何修改或取消已创建的云端任务？

Windows 和 Android 都可以在任务卡片上操作。保持原账号登录，操作期间让应用保持运行。

- **改时间或重复规则**　点「编辑」→「保存并自动检验」。应用在后台修改原任务，再重新读取官网排期。自定义名称仅在本机显示。
- **取消任务**　点「删除」→「删除云端及本机」。应用确认官网已找不到对应编号后才移除本机记录。选择「仅删除本机记录」或卸载应用会保留官网任务。
- 如果账号不符、编号重复、原排期不符或网页发生变化，应用会保留本机记录。网络中断后先点「自动检验」或「检验」，不要另建一条计划。

### 如何更新？在哪些设备上测过？

点右上角 GitHub 图标 →「检查更新」。只查询正式版，下载和安装由你决定。GitHub 限流时可稍后重试或直接看[最新版本](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest)。Windows 更新前从托盘退出，Android 使用同签名 APK 覆盖安装。

Windows 在可写的非系统盘程序目录下优先使用独立数据文件夹。在「偏好设置」中选「更改位置」或「恢复默认」，从托盘退出再启动即可迁移。迁移会校验副本并保留原目录。请勿分享含登录资料的数据文件夹。Codex 自身的目录保持原位。Android 使用应用私有存储。

Windows 通过 185 项检查和 15 项手机联动检查。Android 通过 270 项界面组合检查及模拟器覆盖升级。Windows 未签名，Android 已签名。本次未测试真机自动发现或真实耗额续跑。

v1.9.1 在一台荣耀 Android 16 真机上验证了从 v1.9.0 发现新版、覆盖安装、保留执行记录、重新同步额度及识别已是最新版。其他机型、WebView 和账号类型仍需要更多反馈。

<details>
<summary>查看 Android 更新面板及关键实现</summary>

<img src="docs/android.png" width="300" alt="Android 的 GitHub 与检查更新面板预览">

可查看[续跑与客户端检查](windows/src/Scheduler.cs)、[云端冲突检测](windows/src/CloudGuard.cs)、[手机排期与清理规则](android/app/src/main/assets/core.js)、[移动端回归用例](android/tests/functional.cjs)及[构建和测试步骤](docs/CONTRIBUTING.md)。

</details>

## 隐私、反馈与贡献

账号资料、计划和历史记录保存在设备上。官网功能会访问 OpenAI，配对后手机可读取电脑上的会话标题和路径。项目没有作者运营的遥测或账号同步服务器。[隐私说明](docs/PRIVACY.md) · [安全反馈](docs/SECURITY.md)

- 遇到问题或有功能建议，欢迎[提 Issue](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose)。请注明系统、应用版本、复现步骤和预期结果。截图请遮住邮箱、账号编号、路径和对话。切勿上传登录文件、令牌或配对码。
- 欢迎[参与开发和翻译](docs/CONTRIBUTING.md)。如果它帮你接回了一条因额度中断的任务，欢迎在右上角点个 **Star** ⭐。

制作与维护 [Tpare123](https://github.com/Tpare123)。作者提出需求、设计交互并提供测试反馈，OpenAI Codex 协助完成了大部分代码与文档。独立项目，与 OpenAI、GitHub 无官方关联。

[MIT 许可](LICENSE) · [第三方声明](licenses/THIRD_PARTY_NOTICES.md)
