# More Sefirah

本仓库基于 [Sefirah 桌面端](https://github.com/shrimqy/Sefirah/tree/0634da3baea7c4d1e0f0b9422d80f2d4f004f8bb) 的 `0634da3`，沿用上游 GPLv3 许可证。以下是第一阶段的 Windows 本地原型。

1. 在 Windows 11 上用带 Windows 应用开发组件的 Visual Studio 打开 `src/Sefirah.sln`。使用 .NET 10 SDK，选择 Windows 目标和本机架构运行 Sefirah。
2. 打开记事本或浏览器，在 Sefirah 顶部导航选择 **PC window preview**，选中目标窗口后点击 **Preview**。
3. 预览会自动应用竖屏尺寸。使用 **Portrait** 和 **Landscape** 切换，验证目标软件随实际窗口大小重新布局。关闭预览后，检查目标窗口是否回到原来的位置、尺寸和最大化状态。

此原型使用 Windows DWM 在电脑上预览单个窗口。目标应用可以限制窗口尺寸，菜单和独立对话框也可能属于其他窗口。下面的手机控制入口提供独立的、按需刷新的窗口画面。

## Windows 11 预览版安装

GitHub Release 提供 Windows x64 预览包时，下载 MSIX 后在管理员 PowerShell 中安装。此预览包使用独立身份，可与 Microsoft Store 版并存。

```powershell
Add-AppxPackage -Path .\More-Sefirah-3.2.1-windows-x64-unsigned.msix -AllowUnsigned
```

在 Windows 构建机上，运行 `pwsh -File dist/package-windows.ps1 -OutputDirectory artifacts` 可生成同类 MSIX 和 SHA-256 校验文件。[微软的未签名 MSIX 安装说明](https://learn.microsoft.com/en-us/windows/msix/package/unsigned-package)

## 从受信任的手机选择和控制电脑窗口

1. 在 Windows 11 运行本仓库的桌面端。用 Android Studio 打开 `android/`，构建并安装本仓库的 Android 客户端。手机端需与桌面端配套使用。[Sefirah Android 上游版本 `6596ffc`](https://github.com/shrimqy/Sefirah-Android/tree/6596ffc4df97305282f4b55a5c5517382430b2e5)
2. 完成配对后，在电脑上打开对应手机的设备设置，开启 **允许此手机控制电脑窗口**。开关默认关闭，授权与该设备已配对的证书绑定。
3. 在手机上打开对应电脑的设备设置，点 **控制电脑窗口**，选择一个已打开且未最小化的应用窗口。授权后的选择无需在电脑上确认。旋转手机会请求相应的横屏或竖屏窗口尺寸，点击画面会尝试点击目标窗口的内容区。
4. 在手机上点 **停止控制**，或在电脑上关闭该设备的授权。退出、断线、锁屏或会话闲置时会结束控制并尝试恢复窗口的位置和大小。

首次验收时，先确认两台已配对手机中只有开启授权的手机能获得窗口列表。然后用记事本或其他普通桌面软件验证选择、旋转、点击、撤销和窗口恢复。画面使用单窗口快照，部分硬件加速应用可能返回黑屏，部分应用也会忽略后台点击。当前交互支持单击。

## 文件和文字互传

先在同一局域网内打开 Sefirah 桌面端和 [Sefirah Android](https://github.com/shrimqy/Sefirah-Android/releases)，完成配对并确认设备状态显示已连接。互传使用设备控制面板。

- **电脑 → 手机**：在电脑的设备操作菜单里选「发送文件」。发送文字时，先复制一段纯文本，再选「发送剪贴板」，然后在手机上粘贴。
- **手机 → 电脑**：在 Android 文件管理器或选中文字后的菜单中点「分享」，并选择 Sefirah。测试文字时检查两端都为该设备启用了对应方向的剪贴板同步。Android 后台自动读取剪贴板还受系统权限限制，可以先用系统分享验证。
- **排查**：如果文字可传而文件超时，检查双方之间的 TCP 文件传输端口 `5152–5169` 是否可达。桌面端「设置 → 关于 → 打开日志」可以查看传输或连接错误。

## 上游 Sefirah 说明

<p align="center">
  <img alt="Hero image" src="./.github/readme-images/Readme-Hero.png" />
</p>

<p align="center">
  <a style="text-decoration:none" href="https://crowdin.com/project/sefirah"><img src="https://badges.crowdin.net/sefirah/localized.svg" alt="Sefirah Desktop Localization Status" /></a>
  <a style="text-decoration:none" href="https://github.com/shrimqy/Sefirah-Android"><img src="https://img.shields.io/badge/android-repo-sefirah?logo=github" alt="Sefirah-Android" /></a>
  <a style="text-decoration:none" href="https://discord.gg/MuvMqv4MES"><img src="https://img.shields.io/discord/1310140719138340925?label=Discord&color=7289da" alt="Sefirah Discord" /></a>
</p>


**Sefirah** is designed to enhance your workflow by enabling seamless clipboard and notification sharing between your Windows PC and Android device. It's an alternative to existing solutions, tailored for users who want a straightforward and efficient way to keep their devices in sync.

Please refrain from submitting PRs for the time being. I've been quite busy and have a major code overhaul that's been ongoing for months and likely won't be finished anytime soon. Existing bug reports and feature requests may or may not remain relevant after the refactor.

Sorry for the inconvenience, and thanks for your understanding!

## Features

- **Clipboard Sharing**: Seamlessly share clipboard content between your Android device and Windows PC, with automatic detection on Android 10+ via Shizuku or desktop ADB.
- **Media Control**: Control media playback and volume of your PC from android.
- **File Sharing**: Share files between your devices easily.
- **Storage Integration**: Integrate your Android storage into the Windows Explorer.
- **Notification**: Allows toasting the notifications from your android in desktop.
- **Screen mirroring**: Mirror and control the Android device via scrcpy.
- **SMS Texting**: Send and receive SMS texts from your Android device to your Windows PC.
- **Phone Call**: View and answer phone calls from your Android device on your Windows PC.

## Linux Status

Support for linux is limited. Some features may not available on Linux that are on Windows.

## Limitations

### **Notification Sync**
- Due to Android's restrictions, sensitive notifications are no longer visible from Android 15 onwards.
- To work around this limitation, grant the necessary permission using ADB:

  ```sh
  adb shell appops set com.castle.sefirah RECEIVE_SENSITIVE_NOTIFICATIONS allow
  ```

- On some devices (e.g. OnePlus), this may fail until you disable **system optimization** or **Disable permission monitoring** for apps in **Developer options** → **Apps**. After that, run the command again.
- If ADB is connected, the desktop app will attempt to grant this permission automatically when the device comes online.

## Installation

### Windows App
<p align="left">
  <!-- Store Badge -->
  <a style="text-decoration:none" href="https://apps.microsoft.com/detail/9PJV6D1JPG0H?launch=true&mode=full" target="_blank" rel="noopener noreferrer">
    <picture>
      <source media="(prefers-color-scheme: light)" srcset=".github/./readme-images/StoreBadge-dark.png" width="220" />
      <img src=".github/./readme-images/StoreBadge-light.png" width="200" />
    </picture>
  </a>
</p>

### Android App

[<img alt="Get it on Google Play" height="80" src="https://play.google.com/intl/en_us/badges/images/generic/en_badge_web_generic.png">](https://play.google.com/store/apps/details?id=com.castle.sefirah)
[<img alt="Get it on IzzyOnDroid" height="80" src="https://gitlab.com/IzzyOnDroid/repo/-/raw/master/assets/IzzyOnDroid.png">](https://apt.izzysoft.de/fdroid/index/apk/com.castle.sefirah)

## How to Use

1. **Setting Up**:
   - On the Android device, allow the necessary permissions on the onboarding page. (**Note:** Allow restricted settings from App Info after attempting to grant notification access or accessibility permission, as Android blocks side-loaded apps from requesting sensitive permissions.) For automatic clipboard sync on Android 10+, also grant **Shizuku** if you use it, or keep ADB connected from the desktop app.
   - Ensure both your Android device and Windows PC are connected to the same network.
   - Launch the app on your Windows PC and wait for the devices to show up on both.
   - Initiate the connection on your Android device using either manual connect or auto connect. Manual connect is faster, while auto connect takes a bit more time to determine which IP address works for you.
   - Once the connection is initiated, Windows will receive a pop-up to accept or decline the connection. Ensure that the keys match on both devices.
   - After the authentication is done, you should be navigated to the home screens on both devices, wait a bit for the notifications on Windows to load up for the first time.

    **Note:** If the devices can't connect even though both discover each other, make sure to check your firewall settings and these ports are open; 5149 to 5169. 

2. **Clipboard Sharing**:
   - When you copy content on your desktop, it will automatically sync with your Android device (provided you have enabled this feature in the device settings). If you have also enabled image syncing, images should be sent as well. **Note:** You must enable the 'Add received images to clipboard' option for received images to be placed on the Android clipboard.
   - To automatically share the clipboard **from Android to desktop** on Android 10+:
     1. Enable **Clipboard sync** preference in the device settings.
     2. Enable **Auto-detect clipboard** in the app Settings page.
     3. Prefer granting **Shizuku** access, or keep the device connected over **ADB** from the desktop app. The app prefers Shizuku when available and falls back to ADB.
     4. Accessibility remains a fallback when Shizuku/ADB are unavailable and you have granted accessibility permission, but it may not work in every scenario.
   - To manually share the clipboard, use the persistent device status notification, the Quick Settings tile, or the share sheet.
3. **File Transfer**:
   - Use the share sheet on your Android or Windows device and select the app to share files between the devices.
4. **Android Storage**:
   - You would need Android 11 or higher
   - Enable storage access permission in Android app's settings and the desktop app will create a link to the Android storage in the File Explorer.
   - **Note:** This feature is still a bit experimental and may not work on all Windows versions especially older versions of Windows 10 and other unofficial debloated Windows 11 versions.
   - **WARNING**: DO NOT set the remote storage location to a pre-existing folder as it will delete the contents of that folder.
5. **SMS Texting**:
    - Grant all the permissions required from the permissions page in Android. After that, reconnect and the messages should appear in the Messages tab in the Desktop app. You can now view and send texts as sms. You can also switch sims if your device has dual sims. Attachments have not been implemented yet.

6. **Bluetooth calling**:
    - Remove your Bluetooth device if you have already registered with another app
    - Pair your Bluetooth device to PC either through the in-app Bluetooth pairing or through the Windows settings.
    
6. **Screen Mirroring using [Scrcpy](https://github.com/Genymobile/scrcpy)**:
   - You would need to [download](https://github.com/Genymobile/scrcpy/releases), extract and set the scrcpy location in App settings.
   - You can specify your preferences for the scrcpy to launch with in the screen mirroring section.
   - For initiating screen mirroring, the easiest way would be to plug your device through usb and start it by clicking on Phone frame.
   - Sefirah will try to connect to your device if the default tcpip port is open for subsequent connections.
   - If you have any doubts or problems in connecting scrcpy, refer [scrcpy docs](https://github.com/Genymobile/scrcpy/blob/master/doc/connection.md) and [Scrcpy FAQ](https://github.com/Genymobile/scrcpy/blob/master/FAQ.md).
   - If you like their project, please consider supporting the author [rom1v](https://blog.rom1v.com/about/#support-my-open-source-work)
## Screenshots

<p align="center">
  <img alt="Screenshots" src="./.github/readme-images/Screenshot.png" />
</p>

## Support

Feel free to open an issue if you want to report a bug, provide feedback, or ask a question. 

If you have any specific questions or need further details, please reach out to me on [the Discord server](https://discord.gg/MuvMqv4MES) or by email—I would be happy to help.

## Thanks

I would like to express my thanks to [@PrimalZed](https://github.com/PrimalZed) for his work on [CloudSync](https://github.com/PrimalZed/CloudSync) and
 to [@rom1v](https://github.com/rom1v) for developing [Scrcpy](https://github.com/Genymobile/scrcpy). Without them Android storage and Screen mirroring features wouldn't be possible.
