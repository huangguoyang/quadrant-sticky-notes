# 第三方组件

| 组件 | 使用方式 | 许可与来源 |
| --- | --- | --- |
| Electron 45.0.0 | macOS 发行运行时；Windows 上用于共用界面测试 | [MIT / Electron](https://github.com/electron/electron/blob/v45.0.0/LICENSE)；包含 Chromium、Node.js 等组件，完整声明随发行包提供 |
| Koffi 3.3.4 | 主进程访问原生窗口属性 | [MIT / Koffi](https://github.com/Koromix/koffi)；npm 包自带 LICENSE |
| apple-codesign / rcodesign 0.29.0 | 构建时生成 ad-hoc 签名 | [apple-platform-rs](https://github.com/indygreg/apple-platform-rs)；仅构建使用，不作为应用功能依赖分发 |
| Pillow | 构建时生成图标 | [Pillow](https://github.com/python-pillow/Pillow)；仅构建使用 |
| Playwright | 开发时验证界面 | [Apache-2.0 / Playwright](https://github.com/microsoft/playwright)；仅测试使用 |

Mac 包内 Electron/Chromium 许可证位于 `四象限便利贴.app/Contents/Resources/`；Koffi 许可证位于其 `app/node_modules/` 包目录。源码仓库不保存这些运行时二进制。
