# Codex Quota Scheduler

[简体中文](README.md) · **English**　｜　[Download](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/latest) · [Open an issue](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose) · [Build and contribute](CONTRIBUTING.md)

Check five-hour and weekly Codex usage, schedule one-time or recurring requests per account, and prioritize interrupted sessions on Windows. Android works independently for cloud schedules and can also pair with a Windows computer. The application interface is in Simplified Chinese.

**Created and maintained by [Tpare123](https://github.com/Tpare123)**. The maintainer defined the requirements and interactions and provided test feedback. OpenAI Codex assisted with most of the implementation and documentation. This is an independent project with no official affiliation with OpenAI or GitHub.

> Activating a window sends a real request that may consume quota. It cannot increase your allowance, reset a window early or bypass limits. Whether ChatGPT and Codex share an allowance depends on the account and plan. A completed task alone cannot prove a new five-hour period has started. [Official usage guidance](https://help.openai.com/en/articles/20001625-understanding-chatgpt-and-codex-shared-usage-limits)

## Install

| Platform | First public release, v1.9.0 | Requirements |
| --- | --- | --- |
| Windows | [Portable ZIP](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.9.0/CodexQuotaScheduler-1.9.0-Windows.zip) | Windows 10 or 11 recommended, .NET Framework 4.8 and [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Android | [APK](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.9.0/CodexQuotaScheduler-1.9.0-Android.apk) | Android 8.0 or later, WebView 87+ for the UI. Isolated sign-in requires multi-profile WebView support |

Download the platform package from [Releases](https://github.com/Tpare123/Codex-Quota-Scheduler/releases), then compare its [SHA-256 digest](https://github.com/Tpare123/Codex-Quota-Scheduler/releases/download/v1.9.0/SHA256SUMS.txt). Windows may display an unknown publisher warning because the executable is unsigned. The Android APK is signed. Verify the source and keep device protections enabled.

1. **Windows** — Extract the entire ZIP into a writable folder. Keep the runtimes folder and run `ShiQi.exe`. Sign in with the [Codex CLI](https://developers.openai.com/codex/cli/) and select 刷新 (refresh). Local usage checks, requests and session resumption require the CLI. Closing the window leaves the tray app running by default.
2. **Android** — Select 连接 ChatGPT, enter your account email and sign in on the official site inside the app. Tap refresh at the top right. Accounts have separate website profiles. Sign in again if a session expires. The 约 prefix indicates an estimate derived from the site's countdown.
3. **Schedule** — Select an account and choose a time or a delay after a reset. The app remembers the five-hour and weekly delays separately. Choose once, daily, weekdays or selected days. 保存草稿 saves locally. 创建并自动检验 submits and checks the website. Verify an uncertain submission before trying again.
4. **History and updates** — Completed one-time tasks move to 执行记录. Tap the GitHub icon next to refresh and select 检查更新. The app checks stable releases on request. Download and install manually. Exit Windows from its tray menu before upgrading. For Android, install a newer APK signed with the same key.

![Windows demo account](docs/windows.png)

<details>
<summary>Android project and update sheet</summary>

<img src="docs/android.png" width="320" alt="Android project and update controls">

These images show synthetic or empty profiles. The Android image uses a mobile viewport.
</details>

## Where tasks run

- **Cloud schedules** run in ChatGPT once created successfully. The computer can be offline. Timing and model availability depend on the service.
- **Local schedules** require a running Windows app, an available account and connectivity. Ordered resume skips ignored sessions. If Codex Desktop is closed, the scheduler attempts a lightweight request and keeps the queue. Resuming may modify the original workspace.
- **Optional pairing** uses a trusted LAN. Select 连接手机 on Windows and pair from Android settings. Compare the pairing codes. Keep TCP 38467 off the public internet.

Schedules are stored separately. Removing a local entry does not cancel the online task. Verify edits and cancellations on the website. By default cleanup only considers one-time tasks with verified ownership three days after completion was first confirmed. On Android this requires the app to be active and signed in. Concurrent scheduling on separate offline devices may create duplicates.

## Help and contributions

Read the [privacy notes](PRIVACY.md) before pairing or sharing diagnostics. Login restrictions, connectivity or website changes may interrupt automation. Testing covers a limited set of devices and accounts.

- [Report a bug or request a feature](https://github.com/Tpare123/Codex-Quota-Scheduler/issues/new/choose). Include the version, OS, reproduction steps and expected result. Redact identities, paths, conversations and credentials.
- See [Contributing](CONTRIBUTING.md) for builds and pull requests. Translations and compatibility fixes are welcome.
- If this saves you time, **Star this repository** ⭐ to find it again.

[MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Security reports](SECURITY.md)
