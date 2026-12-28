# Codex Reading Overlay

[![白发紫瞳龙娘在浅紫线稿中睁眼微笑，镜头回到原壁纸](docs/awakening.webp)](docs/awakening.mp4)

[观看完整启动动画 · 1080p / 60 fps](docs/awakening.mp4)　·　[下载 MP4](https://raw.githubusercontent.com/KeXianSe/codex-reading-overlay/main/docs/awakening.mp4)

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

## 启动动画

第一次在前台显示背景时播放一次。重新启动 Codex 后会再播放，日常切换窗口不会触发。Windows 关闭动画效果时会跳过自动播放。要手动重看，右键托盘星形图标，选择「重播启动动画」并切回 Codex。程序已运行时执行 `.\bin\Overlay.exe --startup` 也可重播。

默认背景和普通自定义壁纸使用 440 毫秒的淡入。演示中的龙娘片头约 7.8 秒，铺满当前 Codex 窗口。闭眼的浅紫线稿渐渐显色，龙娘睁开紫瞳，微笑时蝴蝶飞向左上角，最后镜头推近，回到原来的半脸壁纸。**单击画面或按 Esc 可直接跳过**。Esc 被其他应用占用时请单击画面。

演示视频由程序渲染，结尾用白底展示实际壁纸的透明效果。视频不含录屏、聊天记录和音频。仓库提供片头代码与演示，构建这套动画需自备对应的插画。完整构图和半脸壁纸分别嵌入 EXE，运行时无需读取视频或联网。

```powershell
.\build.ps1 -OverlayOnly -Portrait -Wallpaper '.\Codex-白发紫瞳.png' -Face '.\Codex-龙娘正脸.png'
```

`-Portrait` 对应 1586 × 992 的半脸壁纸。可选的 `-Face` 对应 1672 × 941 的正脸插画，省略它时用半脸构图播放片头。眼睑、唇线和耳坠坐标依赖具体构图。其他 PNG 请只传 `-Wallpaper`。

## 本机数据和恢复

- **剪贴板**　通过快捷键或托盘命令打开回答时，阅读器读取一次剪贴板文本。直接启动阅读器时只显示示例。正文在本地排版，不自动加载外部图片或打开链接。
- **主题**　「Markdown 高对比主题」默认关闭。开启时会检查 `CODEX_HOME` 下的 `config.toml`，未设置该变量时使用当前用户的 `.codex` 目录。工具在唯一的 `[desktop]` 段内用标记包围六个外观字段，检测到已有同名自定义项时会停止写入。该功能依赖客户端的配置格式，复杂的 TOML 文档建议先备份。
- **登录启动**　需手动勾选，启用后在当前用户的启动文件夹创建指向本工具的快捷方式。
- **恢复**　移动或删除程序前，选择「全部恢复并退出」，也可再次运行主程序或执行 `.\bin\Overlay.exe --restore`。恢复时移除由本工具写入且仍保持原值的字段，并检查启动快捷方式的归属。已打开的阅读窗口需要单独关闭。

## 验证

```powershell
.\test.ps1               # 只用系统 C# 编译器，测试主题、位图和动画
.\test.ps1 -WithViewer   # 完整构建后，额外启动隐藏的 WebView2 自测
```

| 测试 | 检查方式 |
| --- | --- |
| [主题设置](tests/ThemeTest.cs) | 对 LF 与 CRLF 两种文本反复应用并撤销，检查自定义设置、用户修改和标记外字段能否保留。 |
| [背景淡化](tests/ContrastTest.cs) | 用 4 组窗口尺寸与 DPI、深浅两种配色和 3 档浓度生成 24 幅内存位图，比较正文和输入区的平均透明通道值。 |
| [启动动画](tests/AnimationTest.cs) | 检查睁眼和微笑时机、横竖窗口画面、原图保护、重复刷新和窗口资源释放。 |
| [阅读器](viewer/Viewer.cs) | 用内置样本检查表格、公式、代码高亮、原文切换、字号和超长文本回退。自测不读取真实剪贴板。 |

位图测试衡量背景强度变化，无法代替真实屏幕上的可读性评估。主题测试只处理内存中的配置样本。客户端窗口类名、安装路径或布局变化都可能影响背景定位。

## 实现

- [Overlay.cs](Overlay.cs) 使用 WinForms 托盘菜单和 Win32 分层窗口。片头单独覆盖在静态壁纸上，失焦、跳过或播放完毕时会销毁临时图层，释放临时注册的 Esc。日常壁纸仍可穿透鼠标。
- [Prologue.cs](Prologue.cs) 根据实际经过的时间控制镜头、标题和转场。[Portrait.cs](Portrait.cs) 与 [Awakening.cs](Awakening.cs) 按原画坐标绘制眼睑、睫毛、嘴角和高光。[Flight.cs](Flight.cs) 绘制蝴蝶、星尘和光羽。
- [Viewer.cs](viewer/Viewer.cs) 在独立的 WebView2 窗口中提供本机静态资源，限制页面导航、外部请求、下载和权限申请。
- [reader.js](viewer/reader.js) 组合 markdown-it、KaTeX、highlight.js 和 DOMPurify。超过 60 万个 UTF-16 代码单元的文本直接显示原文，超过 6 万个代码单元的代码块跳过高亮。
- [assets/build.cjs](assets/build.cjs) 打包阅读器依赖、字体和许可文件，并检查公式渲染、语法高亮和 HTML 转义。

本项目为个人开发的桌面辅助工具，与 OpenAI 无隶属关系。
