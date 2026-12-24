# 轻截 1.2

Windows 10 / 11 x64 的独立截图工具，支持中英离线翻译、标注、滚动截图、桌面贴图、文字提取和二维码识别。无需登录。

[下载便携版 ZIP](https://github.com/MinamiYamada-afk/QingJie/archive/refs/tags/portable-v1.2.0.zip) · [发行说明](https://github.com/MinamiYamada-afk/QingJie/releases/latest) · [使用说明](release/使用说明.txt) · [第三方组件](THIRD-PARTY.md)

完整解压，保留同目录中的语言模型，双击轻截.exe。默认按 **Ctrl + Alt + X** 开始截图。点主窗口的「翻译」框选文字，或在普通截图中点击 T 右侧的「文 / A」。也可以按 **Ctrl + Shift + T**。点击「看原文」或按空格切换，双击译文可逐行校对。对勾复制当前图片，**Ctrl + Shift + C** 复制纯文字。

![主窗口](主窗口.png)

![截图工具栏](界面预览.png)

![英语翻译为中文的示例](翻译预览.png)

## 自定义截图快捷键

点主窗口右下角的「设置」，在「全局快捷键」框中直接按下想用的键，例如 **Ctrl + Shift + 8** 或 **F8**，点「保存」生效。按退格键或点框内的 × 可以清空，点「恢复默认」可还原 **Ctrl + Alt + X**。取消或注册失败会保留原设置。

![快捷键设置](快捷键设置.png)

## 运行环境

程序使用 .NET Framework 4.8、Windows OCR 和 Microsoft Edge WebView2 运行时。识别和翻译在本机完成，识别结果受本机语言包和图片清晰度影响。首用翻译时会在 %LOCALAPPDATA%\QingJie 下展开打包的模型与引擎。选择网页翻译或元宝时会另行提示，文本和图片需手动粘贴。

## 构建

在本目录的 Windows PowerShell 或 PowerShell 7 中运行以下命令。使用 64 位 Windows 11 自带的 .NET Framework 4.8 编译器和系统 WinMetadata。构建不依赖网络或 .NET SDK。

~~~powershell
.\build.ps1 -Test
~~~

默认将所有模型嵌入单文件程序并输出到 release。运行 .\build.ps1 -Portable 会在 build\portable 生成 GitHub 便携版，模型以相邻文件的形式分发。临时构建文件和合成图测试输出到 build。测试使用 Windows 简体中文 OCR 语言包。重复构建前请退出当前目录的轻截程序。构建会校验语言模型，测试只用合成样图和内存中的剪贴板格式，不往系统剪贴板写数据。

如需验证双向翻译，在正常的 Windows 桌面会话中运行以下测试。

~~~powershell
.\build\Tests.exe --translate
~~~

如需额外验证桌面取屏，可运行以下命令。

~~~powershell
.\build.ps1 -BuildSmoke
.\build\DesktopSmoke.exe
~~~

桌面实测会短暂显示自有色块窗口。只在确认窗口未被遮挡后采样图内的 82 × 9 像素，核对颜色和窗口区域，临时注册并释放默认热键，不保存采样画面。

## 目录

- src 包含 WinForms 界面、选区、图层、长图拼接、离线翻译、文字识别和程序清单。
- tests 包含图标构建工具、合成样图测试和可选的桌面取屏测试。
- lib 包含 ZXing.Net、WebView2 SDK 运行组件、Bergamot 引擎、双向语言模型及许可原文。
- release 包含使用说明和第三方声明。默认构建后生成单文件轻截.exe，GitHub 便携版放在 portable-v1.2.0 标签下。

ZXing.Net 作者为 Michael Jahn 和 ZXing 贡献者，程序集未经修改。原始 NuGet 包 SHA-256 为 7D39234D668E558B3D374D18116ED57021D7C0DF482801F1E1DB4F1DB9314EC3。
