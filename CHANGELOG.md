# 更新日志 / Changelog

[最新正式版 / Latest stable release](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest) · [所有版本 / All releases](https://github.com/Tpare123/Codex-Quota-Scheduler/releases)

## [v1.19.5](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.19.5) · 2027-01-02

- Windows 在登录和启动服务前校验 Codex 的 Windows 签名和 OpenAI 发布者。自动查找会跳过不可信程序，手动路径验证失败时停止。Android 仅同步版本号。
- Windows checks the Codex signature and OpenAI publisher before login or service startup. Discovery skips untrusted files and an invalid manual path stops the operation. Android only updates the version.

## [v1.19.4](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.19.4) · 2027-01-01

Windows 和 Android 的任务列表与设置页恢复预计激活范围原字号。5 小时和周额度重置时间改为灰色，计算和排期不变。

Windows and Android restore the original activation range text size and show both reset times in gray in the task list and editor. Estimates and schedules are unchanged.

## [v1.19.3](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.19.3) · 2027-01-01

Windows 和 Android 现在也会显示正常用量下的周重置时间。任务列表和设置页的预计激活范围字号加大一号。

Windows and Android show the weekly reset even when usage is normal. The activation range is one size larger in the task list and editor.

## [v1.19.2](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.19.2) · 2027-01-01

Windows 和 Android 的云端任务列表和设置页同时显示 5 小时重置时间和适用的周额度提醒。已核对任务和草稿显示一致，排期不变。

Windows and Android keep the five-hour reset visible alongside weekly warnings in the cloud editor and task list, for both drafts and verified tasks. Scheduling is unchanged.

## [v1.19.1](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.19.1) · 2026-12-31

修复 Windows 和 Android 在月末、年末创建云端任务时可能卡在选日期的问题。等待日历切换到目标月份后再选日期，并在提交前复核。旧草稿不会自动补发。

Windows and Android now wait for the calendar to change months before selecting a date. This fixes cloud task creation during month and year transitions. Existing drafts are not resubmitted automatically.

## [v1.19.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.19.0) · 2026-12-30

Windows 和 Android 账号管理新增「一键同步全部」，默认打开软件时自动同步，可关闭。逐个处理已保存账号，个别账号失败不会中断其余账号。

创建云端任务时即可编辑或删除。发送前停止旧提交，发送后保存修改或删除请求，核实原任务后处理。核验完成前原计划仍可能执行。

Windows and Android can sync all profiles from Accounts and on launch by default. The startup option can be disabled. A failed profile does not block the rest.

Edit or cancel a cloud task during creation. Before dispatch the old submission stops. After dispatch, a change waits for verification of the original task. The old schedule may still run until the change is confirmed.

## [v1.18.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.18.0) · 2026-12-30

Windows 和 Android 支持从账号管理和激活页同步指定账号。排期优先读取真实额度，缺少重置时间时标注同账号激活记录推算值。执行记录放大时间并标明来源，按显示时间排序。

Windows and Android now sync individual accounts from Accounts and the activation editor. The editor tries live quota first and labels estimates from the same account’s activation history when resets are missing. History highlights and sorts by the displayed timestamp and identifies its source.

## [v1.17.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.17.0) · 2026-12-30

预览同时显示预计 5 小时重置时间。周额度已用完或按本周平均用量预计先耗尽时，显示周重置时间。

The preview includes a five-hour reset estimate or the weekly reset if the weekly allowance is depleted or projected to run out first.

Windows / Android · 云端任务设置和列表显示预计激活范围。按官网计划时间前后各 5 分钟估算，跨午夜显示两端日期。仅作提示，不改变排期或保证额度激活。

Cloud editors and lists show an estimated five-minute window on either side of the scheduled time, with dates across midnight. No schedule changes or activation guarantees.

## [v1.16.1](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.16.1) · 2026-12-29

修复单次云端任务改期未确认、官网已完成但未提供运行时间时仍留在待办的问题。新旧时间都已过且核验通过后移至执行记录，保留两个计划时间，不删除官网历史。

Completed one-time tasks no longer get stuck after an unconfirmed reschedule. Once both times have passed and completion is verified, history retains both times without deleting the website record.

## [v1.16.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.16.0) · 2026-12-28

Windows / Android · 默认在云端任务创建或改期成功后清理超过 24 小时的激活聊天。可改为每天、每周或关闭。重复编号和本机缺少记录的聊天按链接分别核验，要求官网任务标识和唯一回复「1」。无法确定完成时间时从首次发现计时。自动删除不可恢复。

Windows / Android · Cloud scheduling now triggers cleanup after a 24-hour retention period. Daily, weekly and off options are available. Duplicate and untracked chats require per-conversation task proof and a sole “1” reply. Age falls back to first observation. Deletion is permanent.

## [v1.15.1](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.15.1) · 2026-12-28

Windows / Android · 官网最近列表为空时，自动搜索激活指令。仅在官网明确显示无结果后报告零匹配。

When Recent is empty, search for the activation prompt and require an explicit no-results response before reporting zero matches.

## [v1.15.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.15.0) · 2026-12-28

**扫描和定时清理激活聊天**　打开「偏好设置 → 激活聊天清理 → 选择账号」。勾选账号后点「扫描」，只读核对已加载的官网侧栏与本机已完成单次任务的编号，显示扫描时间和匹配数。手动永久删除忽略定时保留规则，提交后重新读取侧栏。页面未就绪或侧栏为空且无法核实时会提示未核实。删除前仍核对账号、完整指令及唯一回复「1」，跳过重复任务、后续对话和不确定记录。

按账号设置每 10 分钟或每天指定时间执行。可选全部匹配、完成指定天数后清理或保留最近几条。以已匹配的聊天为范围，完成时间缺失时参考首次确认或核验时间。删除不可恢复。Windows 需运行，可在托盘。Android 需在前台且空闲。当日错过的时间会在当天恢复运行后补查。

**Scan and schedule activation chat cleanup**　In Preferences → Activation chat cleanup, select accounts and scan. This read-only check matches loaded sidebar entries to locally verified completed one-time tasks. Manual deletion bypasses retention rules and refreshes counts after submission. An empty or unavailable sidebar can return an unverified status. Deletion still requires a verified account, exact prompt and sole reply “1”. Recurring tasks, follow-ups and uncertain matches are skipped.

Each account can run every ten minutes or daily at a local time. Clean all matches, apply an age threshold, or keep the newest matches. Verification time is used when completion time is unavailable. Deletion is irreversible. Windows must be running, including in the tray. Android must be idle in the foreground. Missed daily checks can run later the same day.

Windows 未签名，Android 已签名。官网仅做只读扫描，删除回读使用模拟网页测试。Android 在模拟器上覆盖升级。

Unsigned Windows, signed Android. Read-only live scans, simulated deletion and refresh, Android emulator upgrade.

## [v1.14.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.14.0) · 2026-12-27

**一键清理多个账号**　进入「偏好设置 → 激活聊天清理 → 选择账号」，默认全选，也可清空后勾选。核对名单并确认一次，程序会分别验证各账号。仅处理当前设备有创建凭据、官网侧栏已加载、已完成的单次激活聊天。程序核对任务编号、原始指令和唯一回复「1」，取消勾选同时删除文件。无法验证、重复任务和有后续聊天的会话均跳过。永久删除无法恢复。清理期间请勿编辑相关聊天。已提交数量以官网回读为准，候选数量来自本机任务记录。单账号自动清理仍需独立启用。

**Clean up multiple accounts**　Open Preferences → Activation chat cleanup → Select accounts. Select all or choose individual accounts and confirm once. Each profile is verified separately. Only loaded sidebar entries for completed one-time activations with local creation proof qualify. The app checks the task ID, original prompt and sole reply “1”, and clears the option to delete files. Recurring tasks, follow-ups and uncertain matches are skipped. Deletion is permanent. Avoid editing these chats during cleanup. Candidate counts reflect local tasks. Verify submitted requests on ChatGPT. Automatic deletion remains opt-in per account.

Windows 未签名，Android 已签名。官网界面变化可能导致跳过。Windows 已实测官网清理。Android 使用模拟器及隔离网页测试，未测试真机删除。

Windows is unsigned. Android is signed. Website changes can cause skips. Live cleanup tested on Windows. Android tested with fixtures and emulator, no physical-device deletion test.

## [v1.13.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.13.0) · 2026-12-27

在「偏好设置 → 官网任务自动清理」（Android 为「官网自动清理 → 修改」）中选择立即清理，或按账号开启自动永久删除。默认关闭。仅处理本机有创建凭据的已完成单次任务，检查最近侧栏已加载的聊天、完整任务编号、激活指令与唯一回复「1」。缺少凭据、继续聊过、菜单或确认框不匹配时跳过。请勿在清理期间同时编辑相关聊天。自动检查需要应用运行，手机需在前台。删除无法恢复，官网定时任务保留策略和本机执行记录独立。

In Preferences, open the website cleanup settings to run a chat cleanup or enable automatic permanent deletion per account (off by default). Only locally verified, completed one-time activations are eligible. The loaded sidebar entry, task ID, exact prompt and sole reply “1” must match. Additional messages, missing proof or an unexpected menu or dialog cause a skip. Avoid editing those chats during cleanup. Keep the app running and Android in the foreground. Deletion is irreversible. Task retention and local history are independent.

Windows 未签名，Android 已签名。已验证模拟器覆盖升级及隔离网页删除流程，未执行真实账号删除。

Unsigned Windows, signed Android. Tested emulator upgrade and simulated deletion, no live account deletion.

## [v1.12.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.12.0) · 2026-12-27

Windows 续跑页可切换查看账号。扫描读取本机 Codex 会话，无需登录，执行时仍使用当前登录账号。两端仅在有实际时间时显示开始和完成时间。

Windows 在可写的非系统盘程序目录下优先使用独立数据文件夹。在「偏好设置」中选「更改位置」或「恢复默认」，从托盘退出再启动即可迁移。迁移会校验副本并保留原目录。请勿分享含登录资料的数据文件夹。Codex 自身的目录保持原位。Android 使用应用私有存储。

Windows account selection is independent of local Codex scans. Scanning works signed out. Execution uses the active login. Both apps hide missing start and finish times.

Windows prefers a private data folder beside the executable on a writable non-system drive. In Preferences, select 更改位置 (change location) or 恢复默认 (restore default), exit from the tray and relaunch. Migration verifies the copy and keeps the original. Never share the data folder, which includes login data. Codex keeps its own directories. Android uses private app storage.

Windows 通过 185 项检查和 15 项手机联动检查。Android 通过 270 项界面组合检查及模拟器覆盖升级。Windows 未签名，Android 已签名。本次未测试真机自动发现或真实耗额续跑。

Windows passed 185 checks and 15 phone integration checks. Android passed 270 UI combinations and an emulator upgrade. Windows is unsigned. Android is signed. Physical LAN discovery and live quota-consuming resumes were not tested.

## [v1.11.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.11.0) · 2026-12-26

- 同一 Codex 目录下的账号共享续跑队列、排序和忽略状态。立即续跑和新建的指定会话续跑计划使用执行时电脑上的登录账号。额度不足即停，保留队列。旧计划仍绑定原账号。
- Windows 默认开启局域网发现。手机可以搜索电脑，核对配对码后在电脑上授权。网络阻止广播时可手动输入地址。
- 升级后请检查当前登录是否有权访问原会话和工作区。在公共网络上可通过「连接手机」关闭连接。

Profiles using the same Codex home share one queue, including priority and ignored sessions. Immediate resumes and new plans for specific sessions use the active PC login at execution time. Running out of quota stops the batch. Existing plans retain their account binding.

LAN discovery is on by default. Pair on a trusted network, compare the codes and approve on the PC. If broadcasts are blocked, enter the PC address manually. Check workspace access before resuming under a different account.

## [v1.10.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.10.0) · 2026-12-25

两端支持直接改期和删除已核验的云端任务。修改前核对账号、任务编号和时间，提交后回查。仅移除本机记录会保留官网任务。

Both apps can reschedule or delete verified cloud tasks. The app checks the account, identifier and schedule before changing a task and reads the result back. Removing only the local record leaves the remote task in place.

## [v1.9.1](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.9.1) · 2026-12-24

修复 Windows 检查更新时的 TLS 连接问题。仍在使用 Windows v1.9.0 的用户请手动下载新版 ZIP。Android 同步版本号。

Windows update checks now use the system TLS defaults. Windows v1.9.0 users should download the newer ZIP manually. The Android version number was aligned.

## [v1.9.0](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/tag/v1.9.0) · 2026-12-24

首次公开发布 Windows 便携版和 Android APK，界面为简体中文。

First public release for Windows and Android, with a Simplified Chinese interface.
