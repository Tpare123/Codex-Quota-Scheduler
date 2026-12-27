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

**一键清理多个账号**　进入「偏好设置 → 激活聊天清理 → 选择账号」，默认全选，也可清空后勾选。核对名单并确认一次，程序会分别验证各账号。仅处理当前设备有创建凭据、官网侧栏已加载、已完成的单次激活聊天。程序核对任务编号、原始指令和唯一回复「1」，取消勾选同时删除文件。无法验证、重复任务和有后续聊天的会话均跳过。永久删除无法恢复。清理期间请勿编辑相关聊天。已提交数量以官网回读为准，候选数量来自本机任务记录。单账号自动清理仍需独立启用。

**Clean up multiple accounts**　Open Preferences → Activation chat cleanup → Select accounts. Select all or choose individual accounts and confirm once. Each profile is verified separately. Only loaded sidebar entries for completed one-time activations with local creation proof qualify. The app checks the task ID, original prompt and sole reply “1”, and clears the option to delete files. Recurring tasks, follow-ups and uncertain matches are skipped. Deletion is permanent. Avoid editing these chats during cleanup. Candidate counts reflect local tasks. Verify submitted requests on ChatGPT. Automatic deletion remains opt-in per account.
