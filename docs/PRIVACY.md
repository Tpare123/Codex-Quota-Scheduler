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

在「偏好设置 → 官网任务自动清理」（Android 为「官网自动清理 → 修改」）中选择立即清理，或按账号开启自动永久删除。默认关闭。仅处理本机有创建凭据的已完成单次任务，检查最近侧栏已加载的聊天、完整任务编号、激活指令与唯一回复「1」。缺少凭据、继续聊过、菜单或确认框不匹配时跳过。请勿在清理期间同时编辑相关聊天。自动检查需要应用运行，手机需在前台。删除无法恢复，官网定时任务保留策略和本机执行记录独立。

In Preferences, open the website cleanup settings to run a chat cleanup or enable automatic permanent deletion per account (off by default). Only locally verified, completed one-time activations are eligible. The loaded sidebar entry, task ID, exact prompt and sole reply “1” must match. Additional messages, missing proof or an unexpected menu or dialog cause a skip. Avoid editing those chats during cleanup. Keep the app running and Android in the foreground. Deletion is irreversible. Task retention and local history are independent.
