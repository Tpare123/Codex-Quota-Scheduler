# 隐私说明 / Privacy

- Windows 在当前用户的本机数据目录保存账号资料、额度快照、排期、续跑队列与执行记录。Android 在应用私有目录保存相应状态。登录由官网或官方 CLI 完成，内置浏览器会保留网站登录状态。卸载或删除本地记录不会自动取消官网任务。
- 同步额度、使用 Codex 或创建在线任务需要连接 OpenAI。任务指令、时间及服务处理所需的内容会发送到对应服务。续跑可能使用原会话和项目上下文。请只使用自己有权操作的账号和项目。
- Windows 默认开启局域网发现，可在「连接手机」关闭。广播发现只交换随机标识和设备证书指纹。共享队列会将同一 Codex 本地目录的中断会话显示给其他登录档案。可选配对允许已授权的手机读取电脑的额度、计划、会话标题、路径和记录，并控制本地任务。仅在可信局域网使用，在手机丢失或转让前撤销配对。
- 手动检查更新会请求 GitHub 的公开 Releases API，GitHub 可见网络地址等常规请求信息。请求不附加调度器账号、令牌或任务内容。打开外部链接时适用相应网站的政策。应用没有作者运营的遥测或云同步后端。
- 不要公开本地数据目录、登录文件、网页配置、配对数据、未遮挡截图或原始日志。公开 Issues 中的内容任何人都能看到。

## English

Windows saves account metadata, quota snapshots, plans, the queue and history under the current user's local application data. Android uses private app storage. The official site or CLI handles login. Embedded browsers retain sign-in state. Deleting a local entry or uninstalling does not cancel remote schedules.

Quota sync, cloud scheduling and Codex requests contact OpenAI. Instructions, scheduling data and relevant context are sent to the service. Resumed sessions may use existing project content. Use only authorized accounts and workspaces.

LAN discovery is enabled by default on Windows and can be disabled under 连接手机. Discovery exchanges a random challenge and a certificate fingerprint. Interrupted sessions are visible across profiles sharing a Codex home. Optional pairing allows the approved phone to access the computer's snapshots, plans, session titles, paths and history and control local jobs. Use a trusted LAN and revoke access if the phone changes hands.

Manual update checks contact GitHub's public Releases API. GitHub can see standard network metadata such as IP address. The request includes no scheduler account data, tokens or task content. External websites have their own policies. The project operates no telemetry or sync server.

Keep local storage, credentials, browser profiles, pairing data, unredacted screenshots and raw logs private. Issues are public.

## 数据位置 / Storage

Windows 在可写的非系统盘程序目录下优先使用独立数据文件夹。在「偏好设置」中选「更改位置」或「恢复默认」，从托盘退出再启动即可迁移。迁移会校验副本并保留原目录。请勿分享含登录资料的数据文件夹。Codex 自身的目录保持原位。Android 使用应用私有存储。

Windows prefers a private data folder beside the executable on a writable non-system drive. In Preferences, select 更改位置 (change location) or 恢复默认 (restore default), exit from the tray and relaunch. Migration verifies the copy and keeps the original. Never share the data folder, which includes login data. Codex keeps its own directories. Android uses private app storage.

## 激活聊天 / Activation chats

**扫描和定时清理激活聊天**　打开「偏好设置 → 激活聊天清理 → 选择账号」。勾选账号后点「扫描」，只读核对已加载的官网侧栏与本机已完成单次任务的编号，显示扫描时间和匹配数。手动永久删除忽略定时保留规则，提交后重新读取侧栏。页面未就绪或侧栏为空且无法核实时会提示未核实。删除前仍核对账号、完整指令及唯一回复「1」，跳过重复任务、后续对话和不确定记录。

按账号设置每 10 分钟或每天指定时间执行。可选全部匹配、完成指定天数后清理或保留最近几条。以已匹配的聊天为范围，完成时间缺失时参考首次确认或核验时间。删除不可恢复。Windows 需运行，可在托盘。Android 需在前台且空闲。当日错过的时间会在当天恢复运行后补查。

**Scan and schedule activation chat cleanup**　In Preferences → Activation chat cleanup, select accounts and scan. This read-only check matches loaded sidebar entries to locally verified completed one-time tasks. Manual deletion bypasses retention rules and refreshes counts after submission. An empty or unavailable sidebar can return an unverified status. Deletion still requires a verified account, exact prompt and sole reply “1”. Recurring tasks, follow-ups and uncertain matches are skipped.

Each account can run every ten minutes or daily at a local time. Clean all matches, apply an age threshold, or keep the newest matches. Verification time is used when completion time is unavailable. Deletion is irreversible. Windows must be running, including in the tray. Android must be idle in the foreground. Missed daily checks can run later the same day.
