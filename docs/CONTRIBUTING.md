# 参与开发 / Contributing

欢迎用中文或英文提 Issue 和 Pull Request。先搜索已有问题，每次提交集中解决一个问题。说明影响的平台、测试结果和未覆盖范围。只使用虚构账号和隔离的测试目录。若使用 AI 辅助，请说明范围并检查变更。不要提交签名密钥、账号资料或开发环境路径。

Issues and pull requests in Chinese or English are welcome. Search for duplicates, keep each change focused, and describe the affected platforms, tests and gaps. Review and disclose substantial AI-assisted changes. Use synthetic fixtures and isolated working directories. Keep credentials, local paths and signing material out of commits.

## 目录 / Repository layout

[Windows](../windows/) 和 [Android](../android/) 分别维护源码、资源、测试和构建入口。[文档](./) 收录使用截图、[隐私说明](PRIVACY.md)和[安全反馈](SECURITY.md)。[第三方声明](../licenses/THIRD_PARTY_NOTICES.md)保留各平台的许可来源。制作便携包时保持 README 引用的相对路径。

Each platform keeps its own source, assets, tests and build entry points. Preserve the relative paths under `docs/` and `licenses/` when staging documentation for portable archives.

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
foreach ($suite in 'guards','cleanup','cloud','repeat','zones','mutate') { node "tests/$suite.cjs" }
Set-Location ../android
node tests/functional.cjs
```

## 发布约定 / Release conventions

两端共用正式版标签 `vMAJOR.MINOR.PATCH`。检查更新只识别本仓库最新正式发布中的对应文件。派生项目应替换仓库地址、作者、标识和签名，保留适用许可。

Both platforms use one stable tag. The check matches `CodexQuotaScheduler-X.Y.Z-Windows.zip` or `CodexQuotaScheduler-X.Y.Z-Android.apk` on the latest stable release. Forks should change the repository, maintainer links, app identities and signing keys while preserving applicable notices.

### 发布前检查 / Before publishing

- 从干净的目标提交构建。记录目标标签、各平台版本、测试环境和未测项目。Android 核对应用 ID、递增版本代码及签名证书。Windows 核对文件版本与解压后的依赖目录。
- 检查 ZIP 里的双语说明。相对链接指向的截图、许可、更新日志和指南必须随包提供，源代码链接可改为相应标签下的绝对地址。单独打开解压后的 README 验证图片。使用演示账号，排除开发路径、登录数据、密钥与日志。
- 最终签名后再生成 SHA256SUMS.txt。下载已发布的附件复算摘要，核对两个客户端能识别的文件名、最新正式版、更新日志与个人网站。保留旧版本及签名连续性。

Build from a clean target commit. Record the tag, platform versions, environments and test gaps. Check Android application ID, increasing version code and signing certificate. Check the Windows file version and extracted dependencies.

Open both READMEs from the extracted ZIP. Include referenced screenshots, notices, changelog and guides. Point source links at the corresponding GitHub tag when code is omitted. Use synthetic data and exclude private paths, accounts, logs and signing material.

Generate SHA256SUMS.txt after signing. Download and hash the published assets. Verify filenames against both update clients, the latest stable release, changelog and website. Preserve prior releases and signing continuity.
