# Everything Pro

面向 Windows 11 的轻量文件搜索面板，使用本机 [Everything](https://www.voidtools.com/) 索引。按 **Alt+Space** 呼出，在屏幕顶部快速查找文件、文件夹与应用。

![Everything Pro 在 Windows 11 桌面顶部悬浮的整体效果](docs/images/desktop-overview.png)

## 下载与运行

1. 安装并运行 [Everything](https://www.voidtools.com/downloads/)，等待索引就绪。
2. [下载便携包](https://github.com/ChenLingHan/everything-pro/raw/refs/heads/main/downloads/EverythingPro-Glass.zip)，完整解压到可写目录。
3. 双击 `启动搜索.cmd`，之后可使用 **Alt+Space** 显示或收起面板。

支持 Windows 11 x64，依赖 .NET Framework 4.8 和同一用户会话下运行的 Everything。软件不包含 Everything 主程序；便携包包含 Everything x64 SDK 运行库。建议使用 Everything 的标准安装路径。

## 界面预览

**浅色界面 · 悬停快捷操作**

![浅色搜索界面，悬停文件显示完整路径和两个快捷操作按钮](docs/images/light-quick-actions.png)

**深色主题**

![Everything Pro 深色半透明搜索界面](docs/images/dark-theme.png)

展示图使用真实 WPF 界面与示例文件；桌面背景为效果示意。

## 功能

- 顶部浮动搜索栏，圆角、单色半透明背景，支持深浅主题和透明度调节。
- 支持 Per-Monitor V2 高 DPI 渲染，跟随显示器缩放比例；系统图标优先读取 48 像素资源，避免 200% 缩放时放大小图标。
- 输入光标与占位文字采用统一的行高和对齐方式，中文、英文输入及清空后位置保持一致。
- 全部、文档、文件夹、图片、应用分类；支持 Everything 搜索语法。
- 结果数量决定窗口高度，超过可视区域后滚动，最多显示 100 项。
- 新结果不预选；鼠标悬停时在原位置将文件名切换为路径，移开后恢复。
- 悬停文件行时，右侧显示“在文件夹中打开”和“打开文件”快捷按钮，直接操作该行文件。
- 保留 Windows 文件图标；缺失时按文件类型显示彩色矢量后备图标。
- 快捷方式显示各自的目标图标。“应用”会读取快捷方式实际目标，排除指向文档、文件夹或无效目标的 `.lnk`。
- 持续置顶，切换应用、打开文件或定位文件后继续显示。
- 不创建托盘图标，呼出时不显示任务栏或 Alt+Tab 图标。

背景使用逐像素半透明绘制，文字与图标保持清晰；当前实现不包含系统亚克力背景模糊。

## 操作

| 操作 | 快捷键 / 方式 |
| --- | --- |
| 显示 / 收起 | Alt+Space，或右上角 × |
| 选择结果 | 单击或 ↑ / ↓ |
| 打开所选文件 | 双击或 Enter |
| 在文件夹中显示 | Ctrl+Enter 或底部文件夹按钮 |
| 文件操作菜单 | 右键或 Ctrl+K |
| 聚焦搜索 | Ctrl+L |
| 设置 | ⋯ 或 Ctrl+, |
| 切换深浅主题 | F6 |
| 降低 / 提高透明度 | F7 / F8 |

透明度范围为 10%–85%，设置实时生效并保存。设置菜单也可更换全局快捷键。Esc 不收起面板。

例如：`ext:pdf 报告`、`folder: 项目`。按“应用”分类时，普通搜索语法仍可使用。

## 开机启动

可在设置菜单启用当前用户的开机后台启动，或在解压目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\setup-startup.ps1
```

该脚本会添加当前用户的 `Run\EverythingPro` 启动项，并将原版 Everything 设置为后台运行、隐藏其托盘图标。修改前会在本地 `backup` 目录保存相关备份；索引服务保留运行。脚本不会替换其他启动项。移动程序目录后需重新配置启动位置。

设置中的开机启动开关只控制 Everything Pro 自身。首次下载运行不会自动配置系统启动项。

## 从源码构建

使用 Windows 自带的 .NET Framework 编译器，无需安装 .NET SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\package.ps1
```

构建产物位于 `dist`；打包产物位于 `artifacts/EverythingPro-Glass.zip`。打包采用文件白名单，不包含个人偏好、备份和日志。

命令行参数：`--background` 静默启动，`--quit` 退出后台实例。`--preview` 为兼容参数，不改变窗口显示规则。

## 验证

以下检查在 Windows 上运行，其中搜索与窗口检查需要已运行并建立索引的 Everything：

```powershell
.\tests\icon-policy.ps1
.\tests\application-policy.ps1
.\tests\window-policy.ps1
.\tests\smoke.ps1
```

- `icon-policy`：后备图标、扩展名映射、快捷方式目标图标及缓存。
- `application-policy`：混合快捷方式分类、跨页结果、计数与缓存失效。
- `window-policy`：真实 WPF 窗口的置顶、任务栏隐藏、布局和选择行为。
- `smoke`：本机索引中的中文搜索与分类。示例使用“盖章”等关键词，其他电脑需按本地文件调整测试输入。

运行中的程序会占用 EXE；重新构建前请通过设置菜单退出，或运行 `dist\EverythingPro.exe --quit`。

## 项目结构

- `src/`：WPF 界面、搜索引擎连接、文件图标与快捷方式分类。
- `lib/sdk/`：Everything x64 SDK 运行库及其许可。
- `tests/`：本地回归检查。
- `downloads/`：可直接运行的便携包。

## 参考与依赖

界面布局参考 [Flow Launcher](https://www.flowlauncher.com/) 与 [Raycast](https://manual.raycast.com/file-search)；类型图标匹配参考 [VS Code File Icon Theme](https://code.visualstudio.com/api/extension-guides/file-icon-theme)，后备矢量图标由本项目绘制。

搜索依赖 [Everything 官方 SDK](https://www.voidtools.com/support/everything/sdk/)。SDK 的版权声明和许可位于 [lib/sdk/LICENSE.txt](lib/sdk/LICENSE.txt)，发布包内同时附带该许可。Everything Pro 是独立的第三方前端。
