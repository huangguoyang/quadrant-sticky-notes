# 验证范围

当前发布 Windows 2.0.3、macOS 2.1.2。下面是 2026-10-27 修复构建的验证结果；2026-12-09 整理为公开源码与发行包。

- Windows WPF：56 项检查通过，覆盖保存与迁移、复制粘贴、归档恢复、原生降层保护、输入框焦点、切换其他窗口不抢焦点、主窗口与球切换。
- Electron：7 组数据测试、4 组窗口策略测试通过。13 组共用界面场景在 Windows 上以严格模式通过，未跳过原生置顶断言。
- Mac 两种包各含 15 个对应架构 Mach-O、14 个符号链接，结构、权限、源码、签名代码页和资源封印已校验。签名为 ad-hoc。
- 尚无 Mac 真机运行、Apple 原生 codesign 或 Gatekeeper 验收证据。F11/触控板显示桌面、输入法、Spaces、全屏和台前调度需要真机复核。

## 窗口修复

Windows 在原生窗口层级变化与输入焦点变化后核对实际置顶状态，并防止原生降层请求绕过 WPF 的置顶属性。后台维护不主动抢焦点。

Mac 通过 Koffi 修正 NSWindow 的集合行为：清除 Managed/Transient 等与 Stationary 冲突的标记，设置跨空间和跨应用行为；在显示、焦点、输入及桌面遮挡时读回实际属性。该修复的代码与包校验不等同于 Mac 原生行为验证。

本地 `window-layer-diagnostics.json` 只记录窗口属性变化及错误，不记录事项文本，也不会上传。

## 依据

- [Electron 45 的 macOS 窗口实现](https://github.com/electron/electron/blob/v45.0.0/shell/browser/native_window_mac.mm)
- [Chromium 156.0.8078.48 的原生窗口桥接](https://github.com/chromium/chromium/blob/156.0.8078.48/components/remote_cocoa/app_shim/native_widget_ns_window_bridge.mm)
- [Apple Stationary](https://developer.apple.com/documentation/appkit/nswindow/collectionbehavior-swift.struct/stationary)
- [Apple canJoinAllApplications](https://developer.apple.com/documentation/appkit/nswindow/collectionbehavior-swift.struct/canjoinallapplications)
