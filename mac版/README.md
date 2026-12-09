# 四象限便利贴 macOS 2.1.2

2.1.2 修复输入后的层级、Managed/Stationary 原生标记冲突，并维护显示桌面期间的窗口属性。详情和验证限制见 [验证范围](../docs/VALIDATION.md)。

本地 Electron 应用，面向 macOS 13+，提供 arm64 与 x64 两种 .app ZIP。详细操作见 [使用说明](使用说明-macOS.txt)。

`app/` 是应用全部源码，运行依赖 Koffi 3.3.4（MIT）访问本进程的原生窗口属性，仅主进程能调用。Windows 原生 WPF 版仍在上级 `src/`，两者共用兼容的 v2 JSON 数据格式。

## 构建

1. Windows PowerShell 运行 `./download.ps1`，从 Electron 官方发行页下载 v45.0.0 运行时，按官方 SHA-256 校验；另下载并校验 rcodesign 0.29.0。
   运行 `python restore-native-deps.py --download`，获取缺失的 `tools/koffi/*.tgz` 并恢复锁定依赖，按 manifest.json 中的 npm SHA-512 校验；不执行安装脚本。清单保留下载 URL。打包只包含目标 Mac 架构的模块。
2. Python 3（含 Pillow）运行 `prepare-package.py arm64` 与 `prepare-package.py x64`，生成 `build/unsigned-*.zip`，保留 Unix 权限与符号链接。
3. 将 `tools/rcodesign.tar.gz` 解压到 Linux `/tmp/quadrant-mac-tools/`。使用已有 Linux/WSL 环境运行 `sh sign-linux.sh /absolute/path/to/mac版 arm64`，x64 同理。脚本在独立 `/tmp/quadrant-mac-package-*` 目录工作。
4. Windows Python 运行 `finish-package.py arm64` 与 `finish-package.py x64`，生成 `发布/` 的 ZIP 与 SHA-256。
5. 运行 `verify-package.py arm64` 与 `verify-package.py x64`，检查架构、符号链接、Mach-O 代码页哈希、Info.plist、CodeResources、内嵌程序签名引用及源码一致性。

最终签名为 ad-hoc，不包含 Apple Developer ID 证书或公证。`rcodesign verify` 自身提示该命令存在已知缺陷，且会把 ad-hoc 的空 CMS 报为错误，所以保留其诊断，并使用独立哈希校验脚本；这不能代替 macOS `codesign --verify --deep --strict`、Gatekeeper 或真机运行。

## 验证

`node --test tests/model.test.cjs tests/desktop-layer.test.cjs` 检查数据操作、迁移、持久化及损坏恢复。

安装或配置 Playwright 后，使用 `node tests/ui.cjs` 在 `tools/electron-win/electron.exe` 上运行隔离数据的界面测试，覆盖固定标题、新增/编辑、跨象限归档、筛选、恢复/删除/撤销、最小尺寸、悬浮球和重启状态。新增真实剪贴板复制、粘贴、剪切和多行新增检查。

2.1.2 默认严格模式已通过 13 组界面场景，包含原生置顶、输入、主动降层后恢复、另一窗口焦点不被抢回。未使用 `--content-only`；这些运行检查在 Windows 执行。7 组数据测试和 4 组桌面策略测试通过。

Mac 真机的首次打开、原生置顶、Spaces、全屏、Command 快捷键及输入法仍需验收。本次不应据 Windows 测试结果声称这些 Mac 原生行为已经验证。

## 安全与数据

主进程独占文件读写；渲染器启用 context isolation、sandbox，禁用 Node 集成；只通过窄化 IPC 操作事项，不载入远程内容，不提供远程窗口或设备权限。数据在 `app.getPath('userData')`，正常保存使用临时文件、fsync、原子替换和上一版备份。导入先校验、确认数量，再独立备份现有数据。
