# 安卓 App

[English](android.md) | 简体中文

`android/` 下的 App 在安卓手机上运行完整的服务端：一个 APK 里带有服务端、.NET 运行时和资源缓存，不需要 Termux，也不需要 root。要求 Android 10 或更高版本。服务端与桌面版是同一份构建，支持的客户端版本也相同。

## 获取 APK

[Android 工作流](../../.github/workflows/android.yml)会在推送到 `main`、推送版本 tag 以及推送名为 `android/…` 的分支时构建。在 Actions 页面打开对应的运行记录，下载产物：

| 产物 | 适用 |
|---|---|
| `March7thHoney-android-arm64-v8a` | 手机和平板 |
| `March7thHoney-android-x86_64` | 电脑上的模拟器 |

GitHub 会把产物套进一个 ZIP，解压后安装里面的 APK。仓库里没有 `Resource.bin`，APK 中的这一份取自最新的 Release。

## 使用

1. 点**启动**。安装或更新后的第一次启动要先解压服务端，需要等一会儿。
2. 状态变成**运行中**后，底部的输入框接受与桌面控制台相同的命令，例如 `account create <用户名> <邮箱> <密码>`。长按一行控制台输出可以复制；首次启动时会打印登录**管理后台**用的管理密钥。
3. 关机前先点**停止**，服务端会保存数据库再退出。此时按钮会变成**强制停止**，它直接结束服务端，不保存。

App 退到后台后服务端继续运行，并显示一条通知。停止之前它会让处理器保持唤醒，因此会耗电。有些厂商的系统仍会清理后台应用，如果服务端自己消失了，把本 App 加入电池优化的白名单。

## 文件与设置

**服务端文件**会在系统文件管理器中打开服务端目录。改动之前先停止服务端。

- `Config.json` 是设置，首次启动时生成。服务端默认把客户端引向 `127.0.0.1`，因此只有同一台手机上的客户端能进入游戏。要让局域网内的其他设备连接，把 `HttpServer` 和 `GameServer` 下的 `PublicAddress` 都改成手机的地址。
- `Config/Resource.bin` 是资源缓存，要换用别的缓存就替换它。
- `Config/Database/` 存放账号。备份时把它复制到别处；卸载 App 会删除它，除非卸载时选择保留数据。

更新 App 会替换安装包自带的文件，包括 `Config/Custom/` 和 `Config/Resource.bin`；`Config.json` 和 `Config/Database/` 会保留。

## 工作原理

安卓只允许 App 执行其原生库安装目录中的文件，因此 App 带了一个很小的启动器 `libmarch7th.so`，由它从解压后的文件中加载 .NET 宿主。服务端面向 .NET 10，而 .NET 10 的 CoreCLR 不支持安卓的 C 库，所以 App 自带 .NET 11 运行时（`linux-bionic`），让服务端向前滚动到它上面运行。这里用不了 ICU，运行时处于全球化固定模式。

APK 用 `android/signing.keystore` 签名。这个密钥是公开的，作用只是让每次构建的签名保持一致，使更新能覆盖安装；它不能证明 APK 是谁构建的，所以只安装来源可信的 APK。

## 自行构建

在 Linux 上准备好 .NET SDK、JDK 17、Gradle 8.14、Android SDK（platform 36），并让 `ANDROID_NDK_HOME` 指向 NDK：

```bash
python3 android/build-payload.py --abi arm64-v8a --resource Config/Resource.bin
cd android
gradle assembleRelease -Pabi=arm64-v8a
```

APK 输出到 `android/build/outputs/apk/release/`。不加 `--resource` 时 App 里没有资源缓存，要先通过**服务端文件**放入一份，服务端才能启动。

`python3 android/smoke-test.py <apk>` 会把 APK 安装到已连接的设备或模拟器上，依次检查启动、命令、后台运行、停止和重新启动。CI 用 `x86_64` 的 APK 在 Android 15 模拟器上执行它。它不覆盖游戏客户端，也不覆盖 `arm64-v8a` 的 APK。
