# Codex Reading Overlay

Windows 上的非官方 Codex 阅读工具。复制一段含表格、公式和代码的回答，按 **Ctrl + Alt + M**，在独立窗口里查看排版，也可以切回原文。阅读器可以单独运行，无需启动背景工具或登录 Codex。

另一个组件在 Codex 窗口前景叠加可穿透鼠标的背景。它根据窗口尺寸和 DPI 估算正文、输入框的位置，分别降低这两个区域的背景强度。切换到其他应用时，叠加层会隐藏。

## 构建与试用

需要 Windows 11 x64、.NET Framework 4.8、系统的 Microsoft Edge WebView2 Runtime，以及 Node.js 22.12 或以上版本和 npm。窗口跟随功能面向 Microsoft Store 安装的 `OpenAI.Codex` 桌面客户端。

在仓库根目录打开 PowerShell。首次完整构建需要访问 NuGet 和 npm。构建脚本校验 WebView2 包的 SHA-256，按锁文件安装前端依赖，将脚本、样式、字体与第三方许可文件复制到本地。

```powershell
.\build.ps1
.\bin\reader\Reader.exe
```

阅读器启动时展示一组测量数据。用 **Ctrl + V** 粘贴文本，试试「原文」「排版」、字号和深浅配色。按 **Esc** 关闭窗口。下面的内容可以直接用来试读。

````markdown
## 平均值

| 组别 | 读数 |
| --- | ---: |
| A | 4 |
| B | 6 |

$$\bar{x}=\frac{4+6}{2}=5$$

```python
from statistics import mean
print(mean([4, 6]))
```
````

## 背景和快捷键

执行 `.\bin\Overlay.exe` 后，双击托盘里的紫色星形图标可以隐藏或显示背景。右键可调节浓度，或选择「阅读已复制的回答」。只有识别到的 Codex 窗口位于前台时，工具才会尝试注册 **Ctrl + Alt + M**。快捷键被占用时直接使用托盘菜单。

默认背景由 C# 绘制。只需要背景时可以使用 `.\build.ps1 -OverlayOnly`，此时无需 Node.js 或下载阅读组件。要替换背景，可以执行 `.\build.ps1 -Wallpaper .\wallpaper.png`。请使用自己有权使用的 PNG，文件会嵌入生成的 EXE。

## 本机数据和恢复

- **剪贴板**　通过快捷键或托盘命令打开回答时，阅读器读取一次剪贴板文本。直接启动阅读器时只显示示例。正文在本地排版，不自动加载外部图片或打开链接。
- **主题**　「Markdown 高对比主题」默认关闭。开启时会检查 `CODEX_HOME` 下的 `config.toml`，未设置该变量时使用当前用户的 `.codex` 目录。工具在唯一的 `[desktop]` 段内用标记包围六个外观字段，检测到已有同名自定义项时会停止写入。该功能依赖客户端的配置格式，复杂的 TOML 文档建议先备份。
- **登录启动**　需手动勾选，启用后在当前用户的启动文件夹创建指向本工具的快捷方式。
- **恢复**　移动或删除程序前，选择「全部恢复并退出」，也可再次运行主程序或执行 `.\bin\Overlay.exe --restore`。恢复时移除由本工具写入且仍保持原值的字段，并检查启动快捷方式的归属。已打开的阅读窗口需要单独关闭。

## 验证

```powershell
.\test.ps1               # 只用系统 C# 编译器，测试主题和位图
.\test.ps1 -WithViewer   # 完整构建后，额外启动隐藏的 WebView2 自测
```

| 测试 | 检查方式 |
| --- | --- |
| [主题设置](tests/ThemeTest.cs) | 对 LF 与 CRLF 两种文本反复应用并撤销，检查自定义设置、用户修改和标记外字段能否保留。 |
| [背景淡化](tests/ContrastTest.cs) | 用 4 组窗口尺寸与 DPI、深浅两种配色和 3 档浓度生成 24 幅内存位图，比较正文和输入区的平均透明通道值。 |
| [阅读器](viewer/Viewer.cs) | 用内置样本检查表格、公式、代码高亮、原文切换、字号和超长文本回退。自测不读取真实剪贴板。 |

位图测试衡量背景强度变化，无法代替真实屏幕上的可读性评估。主题测试只处理内存中的配置样本。客户端窗口类名、安装路径或布局变化都可能影响背景定位。

## 实现

- [Overlay.cs](Overlay.cs) 使用 WinForms 托盘菜单和 Win32 分层窗口。只有尺寸、DPI、明暗模式或对话区浓度变化时才重新绘制位图，移动窗口时复用已有图像。
- [Viewer.cs](viewer/Viewer.cs) 在独立的 WebView2 窗口中提供本机静态资源，限制页面导航、外部请求、下载和权限申请。
- [reader.js](viewer/reader.js) 组合 markdown-it、KaTeX、highlight.js 和 DOMPurify。超过 60 万个 UTF-16 代码单元的文本直接显示原文，超过 6 万个代码单元的代码块跳过高亮。
- [assets/build.cjs](assets/build.cjs) 打包阅读器依赖、字体和许可文件，并检查公式渲染、语法高亮和 HTML 转义。

本项目为个人开发的桌面辅助工具，与 OpenAI 无隶属关系。仓库仅包含源码、测试与构建配置。
