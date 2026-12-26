# 更新日志 / Changelog

[最新正式版 / Latest stable release](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest) · [所有版本 / All releases](https://github.com/Tpare123/Codex-Quota-Scheduler/releases)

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
