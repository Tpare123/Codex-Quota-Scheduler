# 参与开发 / Contributing

欢迎用中文或英文提 Issue 和 Pull Request。先搜索已有问题，每次提交集中解决一个问题。说明影响的平台、测试结果和未覆盖范围。只使用虚构账号和隔离的测试目录。若使用 AI 辅助，请说明范围并检查变更。不要提交签名密钥、账号资料或开发环境路径。

Issues and pull requests in Chinese or English are welcome. Search for duplicates, keep each change focused, and describe the affected platforms, tests and gaps. Review and disclose substantial AI-assisted changes. Use synthetic fixtures and isolated working directories. Keep credentials, local paths and signing material out of commits.

## Windows

在 Windows 安装 .NET Framework 4.8、WebView2 Runtime、PowerShell 7。仓库含对应平台的 WebView2 SDK 文件与许可。下列命令从仓库根目录运行。测试使用独立数据目录。

Install .NET Framework 4.8, WebView2 Runtime and PowerShell 7 on Windows. The SDK assemblies, native loaders and their license are bundled. From the repository root run

```powershell
pwsh -NoProfile -File windows/tools/build.ps1
pwsh -NoProfile -File windows/tools/build.ps1 -Tests
pwsh -NoProfile -File windows/tools/build.ps1 -PhoneTests
pwsh -NoProfile -File windows/tools/build.ps1 -CheckUI
& .\windows\work\CheckUI.exe --preview
```

程序入口 / Application entry point — `windows/dist/ShiQi.exe`. 保持相邻依赖完整。Keep its dependencies together.

## Android

使用 JDK 21、Gradle 8.14.3、Android SDK 36 和 Build Tools 36.0.0。先设置 JAVA_HOME、ANDROID_HOME 和 PATH。调试版使用独立包名。正式包需使用自己的密钥签名，未签名包无法安装。

Use JDK 21, Gradle 8.14.3, Android SDK 36 and Build Tools 36.0.0. Set JAVA_HOME, ANDROID_HOME and PATH. Debug uses a different package name. Sign your own release build locally. Signing material is excluded.

```powershell
Set-Location android
gradle assembleDebug
gradle assembleRelease lintRelease
```

## 离线页面测试 / Offline UI tests

准备 Node.js、Microsoft Edge 和可由 Node 解析的 Playwright。以下命令从仓库根目录运行，测试页面使用模拟数据。

Install Node.js, Microsoft Edge and Playwright. From the repository root run the fixture tests

```powershell
npm install --no-save --package-lock=false playwright
Set-Location windows
foreach ($suite in 'guards','cleanup','cloud','repeat','zones') { node "tests/$suite.cjs" }
Set-Location ../android
node tests/functional.cjs
```

## 发布约定 / Release conventions

两端共用正式版标签 `vMAJOR.MINOR.PATCH`。检查更新只识别本仓库最新正式发布中的对应文件。派生项目应替换仓库地址、作者、标识和签名，保留适用许可。

Both platforms use one stable tag. The check matches `CodexQuotaScheduler-X.Y.Z-Windows.zip` or `CodexQuotaScheduler-X.Y.Z-Android.apk` on the latest stable release. Forks should change the repository, maintainer links, app identities and signing keys while preserving applicable notices.
