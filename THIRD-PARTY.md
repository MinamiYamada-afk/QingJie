# 轻截所用的第三方组件

- [ZXing.Net 0.16.11](https://www.nuget.org/packages/ZXing.Net/0.16.11) 用于本地识别二维码。原始 net48 程序集来自 Michael Jahn 和 ZXing 贡献者。见 [Apache 2.0](lib/Apache-2.0.txt)。
- [Microsoft.Web.WebView2 1.0.2903.40](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.2903.40) 提供 net462 管理程序集和 x64 加载器。见 [许可](lib/WebView2-LICENSE.txt) 和 [声明](lib/WebView2-NOTICE.txt)。运行时使用系统的 Microsoft Edge WebView2。
- [PaddleOCR PP-OCRv5_mobile_rec](https://huggingface.co/PaddlePaddle/PP-OCRv5_mobile_rec) 用于本机复核文字行，模型权重归 Baidu 及相应 PaddleOCR 权利人所有。ONNX 转换及随附元数据来自 RapidOCR Authors。见 [RapidOCR 声明](https://github.com/RapidAI/RapidOCR/blob/main/python/MODEL_LICENSES.md) 和 [Apache 2.0](lib/Apache-2.0.txt)。
  [原始 ONNX 文件](https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/rec/ch_PP-OCRv5_rec_mobile.onnx) 的 SHA-256 为 5825fc7ebf84ae7a412be049820b4d86d77620f204a041697b0494669b1742c5。源码保留上游文件。构建时为兼容 Windows ML，将嵌入副本的 ONNX IR 版本标记从 10 调整为 9，计算图、权重、内嵌字符表和算子集 14 保持原样。
- [Bergamot Translator 0.4.9](https://www.npmjs.com/package/@browsermt/bergamot-translator/v/0.4.9) 来自 [BrowserMT 项目](https://github.com/browsermt/bergamot-translator)。轻截修改了 [translator-worker.js](https://github.com/MinamiYamada-afk/QingJie/blob/main/lib/language/translator-worker.js) 的翻译资源释放逻辑，WebAssembly 文件保持原样。见 [MPL 2.0](lib/MPL-2.0.txt)。
- [Mozilla Firefox Translations 语言模型](https://github.com/mozilla/firefox-translations-models) 使用英语到简体中文 2.2 和简体中文到英语 2.1。原始文件来自 [Mozilla Remote Settings](https://firefox.settings.services.mozilla.com/v1/buckets/main/collections/translations-models/records)，各文件版本、附件路径和校验值见 [模型清单](lib/models.json)。见 [MPL 2.0](lib/MPL-2.0.txt)。

上游工程与源码可通过以上链接获取。各组件的原始许可和声明保留在 lib 目录，应用内帮助也提供许可文本。

## 表情素材

内置的 109 张 128 × 128 透明表情图来自腾讯桌面客户端 4.1.7.33。轻截使用其中的静态图片，未包含客户端程序。表情素材的权利归原权利人所有，本项目没有附带这些图片的再分发授权文件。
