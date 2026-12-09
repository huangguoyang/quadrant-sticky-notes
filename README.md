# 四象限便利贴

一个打开即用、数据保存在本机的桌面四象限待办工具，提供 Windows 和 macOS 版本。

![四象限便利贴界面（示例事项）](docs/screenshot.png)

## 下载

请到 **[Releases 下载可运行版本](https://github.com/huangguoyang/quadrant-sticky-notes/releases/latest)**，无需自行编译。

| 系统 | 版本 | 下载文件 |
| --- | --- | --- |
| Windows 10 / 11 | 2.0.3 | `quadrant-notes-windows-2.0.3.zip` |
| macOS 13+，Apple M 系列芯片 | 2.1.2 | `quadrant-notes-macos-apple-silicon-2.1.2.zip` |
| macOS 13+，Intel 芯片 | 2.1.2 | `quadrant-notes-macos-intel-2.1.2.zip` |

Windows：解压后双击「四象限便利贴.exe」。升级时退出旧程序，替换程序文件并保留原来的 `data` 文件夹。

Mac：用 Mac 自带归档工具解压，将「四象限便利贴.app」拖入「应用程序」。升级前先右键悬浮球退出，或按 Command+Q。应用使用 ad-hoc 签名，未做 Apple Developer ID 签名或公证；首次启动说明见 [Mac 使用说明](mac版/使用说明-macOS.txt)。

**Mac 原生置顶、F11/触控板显示桌面、Spaces、全屏及中文输入法尚未完成真机验收。** 当前包已完成结构和签名数据校验，共用界面在 Windows Electron 上验证；请据此评估使用。[验证范围](docs/VALIDATION.md)

## 功能

- 四个象限：重要且紧急、重要不紧急、紧急不重要、不重要不紧急。标题、策略和说明固定，具体事项可编辑。
- 事项前打勾完成，自动进入统一归档；按来源象限筛选，可查看完成时间并恢复。
- 点击事项旁的 × 删除；支持撤销最近一次完成、删除或恢复。
- 底部输入框按回车或 + 添加；支持复制粘贴，多行文本可逐条添加，未提交草稿自动保存。
- 主窗口和悬浮球使用置顶策略。双击顶部/空白处或点击右上角 × 收成悬浮球；双击球展开，拖动球移动。
- 右键悬浮球选择「退出软件」结束应用。− 仍可手动最小化。
- 本地自动保存，无账号、无联网同步。Mac 支持导入/导出 JSON，与 Windows 事项格式兼容。

系统安全桌面、锁屏及部分独占全屏程序不属于普通应用窗口，置顶不能覆盖所有系统界面。

## 数据位置

- Windows：程序同目录下的 `data/notes.json`。
- macOS：`~/Library/Application Support/四象限便利贴/notes.json`。
- 保存时保留上一版备份；Mac 导入前另存当前数据。请定期导出或复制数据文件夹备份。
- 仓库及发行包不包含个人事项、备份、测试运行数据、缓存或登录凭据。

## 开发与构建

### Windows 原生版

使用 C# / WPF，运行环境为 .NET Framework 4.8；构建使用 Windows 自带的 .NET Framework C# 编译器。

```powershell
.\build.ps1 -OutputDirectory '构建-local'
.\验证\verify.ps1 -BuildDirectory '构建-local'
```

测试使用独立数据目录，会打开测试窗口并临时使用剪贴板，结束后恢复剪贴板内容。

### macOS 版

使用 Electron 45.0.0 和 Koffi 3.3.4，渲染器不启用 Node 集成。原生窗口桥接仅运行于主进程。[完整构建说明](mac版/README.md)

```powershell
.\mac版\download.ps1
python .\mac版\restore-native-deps.py --download
node --test .\mac版\tests\model.test.cjs .\mac版\tests\desktop-layer.test.cjs
```

打包需要 Python 3、Pillow，以及 Linux/WSL 中的 `rcodesign`。运行时和原生依赖从官方发行源下载并校验，不存入 Git 历史。安装包通过 Releases 分发。

## 目录

| 路径 | 内容 |
| --- | --- |
| `src/` | Windows 原生应用源码 |
| `验证/` | Windows 回归检查和预览渲染 |
| `mac版/app/` | Electron 应用源码 |
| `mac版/tests/` | 数据、桌面策略与界面测试 |
| `mac版/*.py`、`*.ps1`、`*.sh` | 依赖获取、打包和验证脚本 |

## 许可

仓库公开提供源码与发行包，目前尚未为项目自身代码指定开源许可证。第三方组件遵循各自许可证，见 [第三方说明](THIRD_PARTY_NOTICES.md)。
