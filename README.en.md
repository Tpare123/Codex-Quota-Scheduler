# Codex Quota Scheduler · Windows & Android

[简体中文](README.md) · **English**　｜　[Latest release](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest) · [Open an issue](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose) · [Contribute](docs/CONTRIBUTING.md)

[Software directory](https://tpare123.github.io/en/#dev) · [Changelog](CHANGELOG.md) · [MIT license](LICENSE)

> Windows checks the Codex signature and OpenAI publisher before login or service startup. Discovery skips untrusted files and an invalid manual path stops the operation. Android only updates the version.
**When Codex hits a usage limit, which session should resume first?**

Check your five-hour and weekly Codex quota on Android, schedule a lightweight request through ChatGPT Tasks, or pair your phone with Windows to prioritize interrupted coding sessions. Your PC can auto-resume selected sessions in their original workspaces after a quota reset.

The interface is in Simplified Chinese. This guide includes the labels you'll see in the app.

| Check the reset time | Verify a cloud schedule | Prioritize Windows sessions |
| :---: | :---: | :---: |
| ![Android quota monitor with a 22:20 reset and 22:25 request](docs/phone-home.png) | ![A verified one-time task and a weekday draft on the same account](docs/phone-tasks.png) | ![Login fix first, regression tests second, documentation ignored](docs/phone-queue.png) |

*Android previews with synthetic data. Select an image to enlarge it.*

**Sync all profiles**　The app checks saved profiles one by one on launch. In Accounts, disable this option or start a batch manually and follow its progress. Expired sessions do not block other profiles. Syncing quota does not send an activation request.

**Edit or cancel during creation**　Editing before dispatch stops the original submission. Submit the revised draft when ready. Deletion still requires confirmation. After dispatch the app saves your request, verifies the original task and then applies the change. An uncertain result keeps the task on file. The old schedule may still run until the change is confirmed.

**Per-account quota sync**　Sync a saved profile from Accounts or the activation editor. Saved profiles need their own signed-in web session. When a refresh cannot supply a reset, the cloud editor estimates from that profile’s successful activations. It uses the most recent activation for five hours and the first after the last weekly reset for seven days. Without a weekly anchor it uses the earliest verified activation in the past seven days. Scheduled time substitutes for a missing start time. Estimates never change quota data or submit a task. History highlights and sorts by the displayed time and labels its source.

**Activation and reset estimates**　The cloud editor and task list show a five-minute margin on each side of the scheduled time. New windows are estimated to reset five hours later. Active windows keep their existing reset. The weekly reset appears below the five-hour reset when available, with a warning if the allowance is exhausted or projected to run out first. The projection uses average usage since the weekly window began, with at least one hour elapsed and a snapshot no older than five hours. Estimates do not change schedules.


**Activation chat cleanup**　In Preferences → Activation chat cleanup, select accounts. Scanning counts candidates in the loaded sidebar by conversation link, even when task IDs repeat. Before permanent deletion, the app checks the account, link, exact SQ instruction and sole reply “1”. Duplicate IDs and missing local receipts require a matching task marker in the conversation. Known recurring schedules, follow-ups, attachments and ambiguous content are skipped.

By default, successful cloud task creation or rescheduling triggers cleanup of activation chats older than 24 hours on that account. This replaces the ten-minute interval. You can turn cleanup off, select a daily time or pick a weekday and local time. Delete all verified matches, retain by age or keep the newest entries. Manual deletion ignores retention. Without reliable completion times, age starts at first observation on that device. Cleanup runs only when Windows is running (including in the tray) or Android is idle in the foreground.

## Your quota resets at 22:20. What happens next?

It's 21:40. You've used up your five-hour allowance, but 63% of your weekly quota remains. Pick a plan based on whether you need your computer to do any work.

| Goal | Choose | What happens |
| --- | --- | --- |
| Shut down the PC and send a small request five minutes after reset | **ChatGPT cloud task** | Verify the 22:25 schedule before you leave. ChatGPT can then run it while your devices are offline |
| Fix a login timeout before running regression tests | **Windows resume queue** | Put the fix first, tests second and mark documentation as ignored. Windows checks the account, quota and Codex desktop app before attempting the sessions in order |
| Decide later | **Quota monitor only** | Refresh to see remaining usage, reset countdowns and the last sync time. No activation plan required |

> **A warmup sends a real request and may consume quota.** It cannot add quota, reset limits early or bypass restrictions. Completion in ChatGPT alone doesn't prove that a new Codex window started. Shared usage depends on your account, plan and feature. Check [OpenAI's usage guidance](https://help.openai.com/en/articles/20001625-understanding-chatgpt-and-codex-shared-usage-limits) and your account's usage page.

## Why choose this scheduler?

- **Schedule from Android without a PC.** Sign in, refresh quota, create a cloud task and check that ChatGPT lists it. Pair with Windows when you want to control a local project. A cloud warmup cannot work on files on a powered-off PC.
- **Choose what resumes.** The queue lists sessions whose most recent turn failed because the quota ran out. Drag to reorder, select a subset and ignore jobs you want to leave untouched. Windows rechecks the selection before sending.
- **Manage schedules per account and queues per Codex home.** Five-hour and weekly reset delays are saved separately. Queue order and ignored sessions survive account changes in the same home. Before resuming, check that the active PC account can access the original session and workspace.
- **Recover from uncertain submissions.** The app checks the task identifier, time and recurrence against the website. It blocks overlapping cloud schedules it detects for the same account. After a connection loss, check the original entry before trying again.

## Download and install

| Platform | Stable v1.19.5 | Requirements |
| --- | --- | --- |
| Windows | [Portable ZIP](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.19.5/CodexQuotaScheduler-1.19.5-Windows.zip) | Windows 10 or 11 recommended, .NET Framework 4.8 and [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Android | [APK](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.19.5/CodexQuotaScheduler-1.19.5-Android.apk) | Android 8.0+, WebView 87+ for the UI and multi-profile WebView support for independent sign-in |

Choose the platform package under [Releases](https://github.com/Tpare123/Codex-Quota-Scheduler/releases) and verify its [SHA-256 digest](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.19.5/SHA256SUMS.txt). The Windows executable lacks a trusted publisher signature and may trigger an unknown publisher warning. The APK is signed. Keep device protections enabled.

<details>
<summary>How do I verify a download and keep my settings?</summary>

In PowerShell, run the line for the file you downloaded from its containing folder.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\CodexQuotaScheduler-1.19.5-Windows.zip
Get-FileHash -Algorithm SHA256 -LiteralPath .\CodexQuotaScheduler-1.19.5-Android.apk
```

Compare the entire digest with the matching filename in that release’s checksum file, ignoring letter case. Stop if it differs. On Windows, exit the tray app and extract the full ZIP into a new folder. Verify it before changing shortcuts. On Android, install over the existing app. If signatures conflict, check the source first. Uninstalling can erase local records.

</details>

### Schedule a cloud warmup on Android

1. Install the APK, choose 连接 ChatGPT, enter your account email and sign in on the official site inside the app. Tap refresh at the top right. Check the account and sync time. The 约 prefix marks a reset estimated from the site's countdown.
2. Tap 新建计划 → ChatGPT 云端. Select 下一次五小时额度重置 for the next five-hour reset and enter a delay such as 5 minutes. If your weekly quota is exhausted, check the weekly reset first. Each delay is remembered separately and can be zero.
3. For a fixed routine, select 每天 (daily), 工作日 (weekdays) or 每周 (selected days), such as Monday and Wednesday at 07:30. **The cloud follows the submitted schedule.** It doesn't recalculate the time from live quota before each run.
4. Tap 创建并自动检验 to create and verify. Check the result on the plan card. A saved draft won't run. Sign-in expiry, website changes and plan restrictions can affect scheduling. See [ChatGPT Tasks](https://help.openai.com/en/articles/10291617-tasks-in-chatgpt).

### Auto-resume Codex sessions on Windows

1. Extract the whole ZIP to a writable folder, keep `runtimes` and launch `ShiQi.exe`. Sign in with [Codex CLI](https://developers.openai.com/codex/cli/) and select 刷新. Local quota checks, requests and resumption require the CLI.
2. Go to 续跑队列 → 重新扫描. Check the sessions and directories, drag the right-hand handles and select 按顺序安排续跑. **If nothing is checked, the default includes all non-ignored sessions.** Review the list before enabling the plan.
3. Pick a time or wait for the five-hour limit, weekly limit or both to reset. A local reset rule can run once or after each reset, with optional day and time restrictions.
4. Keep the PC awake, connected and running the scheduler. Closing the window minimizes it to the tray by default. Resuming requires the Codex desktop app. **A resumed session uses the original model's quota and may write to the original workspace.**

![Quota overview and queue entry on a Windows demo profile](docs/windows.png)

### Manage the Windows queue from your phone

Open both apps on the same trusted LAN. The PC can use Ethernet or Wi-Fi. Open 续跑 on Android, select the discovered PC and compare codes before approving on Windows. Returning to the queue reconnects automatically. If discovery is blocked, enter the PC address in settings. Use 连接手机 on Windows to disable access, replace a phone or revoke pairing. Keep UDP and TCP 38467 private.

Profiles in one Codex home share queue order and ignored sessions. Immediate resumes and newly scheduled specific sessions use the current computer login at execution time. Exhausted quota stops execution without switching accounts or discarding unfinished jobs. Only use an account authorized for the project and session context. Separate CODEX_HOME directories stay isolated. Existing schedules retain their original account binding.

**No PC listed or switching phones?** Check 连接手机 on the PC. If search returns no results, tap 手动连接 and enter the private IPv4 address shown on the PC. To replace a paired phone, click 开启连接并允许新手机配对 on Windows and pair within two minutes. Approving a new phone replaces the previous one.

## Frequently asked questions

### Can I schedule a warmup with Windows alone?

Yes. Choose ChatGPT 云端 and sign in to the target account in the embedded window, or select 改用本机计划 to schedule a local request. Pick one. A scheduled Windows warmup checks whether a window is already active. A cloud task follows its schedule on ChatGPT.

### What if the Codex desktop app is closed?

If the scheduler is running but the desktop app is absent before the first session, Windows keeps the queue and attempts a lightweight request when allowed. If the desktop app exits mid-batch, the remaining sessions stay queued. Local plans cannot run on time while the PC is asleep or off.

### How do I tell whether a scheduled request worked?

| Status | What it establishes | What to do |
| --- | --- | --- |
| 草稿 (draft) | Saved on this device only | Submit and verify if you want it to run |
| Pending, time mismatch or multiple matches | The app couldn't verify a single matching schedule | Choose 检验 or 自动检验 on the original entry before resubmitting |
| 官网已核验 (verified) | A matching schedule was found | Check the website and history after the scheduled time |
| 官网已完成 (completed) | ChatGPT reports that the task finished | Refresh the correct account's usage page and check whether the five-hour reset changed |

### How do duplicate prevention and cleanup work?

Windows skips a scheduled local warmup if it already knows of a matching cloud activation in the same minute for that account. Devices working offline and tasks created outside the app can still overlap. Manage each schedule from one device where possible.

Completed one-time tasks move to 执行记录 (history). Recurring plans remain listed. Per-account cleanup defaults to removing eligible one-time tasks three days after confirmed completion. It requires evidence that this app created the task. You can keep the latest N entries or turn cleanup off. Android cleanup requires the app to be open and signed in.

### How do I edit or cancel a cloud schedule?

Stay signed in to the original account and keep the app running. The controls work the same way on Windows and Android.

- **Reschedule** with 编辑 → 保存并自动检验. The app updates the original task in the background and reads back the new schedule. Custom display names stay local.
- **Cancel** with 删除 → 删除云端及本机. The local entry is removed only after a fresh check no longer finds the ID on ChatGPT. 仅删除本机记录 and uninstalling leave the remote task in place.
- A different account, duplicate ID, changed schedule or unsupported page layout stops the operation. If the network drops, check the original task before trying again.

### How do I check for updates? What has been tested?

Tap the GitHub icon → 检查更新. The app checks stable releases on request. Download and install manually. If GitHub rate-limits the check, retry later or visit the [latest release](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest). Exit the Windows tray app before updating. Install the newer Android APK with the same signing key over the existing app.

Windows prefers a private data folder beside the executable on a writable non-system drive. In Preferences, select 更改位置 (change location) or 恢复默认 (restore default), exit from the tray and relaunch. Migration verifies the copy and keeps the original. Never share the data folder, which includes login data. Codex keeps its own directories. Android uses private app storage.

Windows passed 190 checks and 15 phone integration checks. Android passed 270 UI combinations and an emulator upgrade. Windows is unsigned. Android is signed. Physical LAN discovery and live quota-consuming resumes were not tested.

On one HONOR phone running Android 16, v1.9.0 detected v1.9.1. After an in-place upgrade, history remained available, quota sync worked and the new build reported it was up to date. More device, WebView and account coverage is welcome.

<details>
<summary>Android update panel and implementation references</summary>

<img src="docs/android.png" width="300" alt="Android GitHub project and update panel preview">

Explore [session checks and fallback](windows/src/Scheduler.cs), [cloud overlap checks](windows/src/CloudGuard.cs), [Android scheduling and cleanup rules](android/app/src/main/assets/core.js), [mobile regression tests](android/tests/functional.cjs) and [build instructions](docs/CONTRIBUTING.md).

</details>

## Privacy and contributions

Profiles, plans and history are stored on your devices. Online features contact OpenAI. A paired phone can read session titles and paths on the PC. The maintainer runs no telemetry or account sync server. [Privacy](docs/PRIVACY.md) · [Report a security issue](docs/SECURITY.md)

- [Open an issue](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose) with your OS, app version, steps and expected result. Redact emails, account IDs, paths and chats. Never post sign-in files, tokens or pairing codes.
- [Contributions and translations](docs/CONTRIBUTING.md) are welcome. If this helped you pick up an interrupted session, please **star the repository** ⭐.

Created and maintained by [Tpare123](https://github.com/Tpare123). The maintainer defined the requirements, designed the interactions and provided test feedback. OpenAI Codex assisted with most code and documentation. This independent project has no official affiliation with OpenAI or GitHub.

[MIT license](LICENSE) · [Third-party notices](licenses/THIRD_PARTY_NOTICES.md)
