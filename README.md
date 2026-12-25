# QzoneHeart · 空间点赞助手

[**下载 Windows 免安装版（QzoneHeart.exe）**](https://github.com/zichuanfheng-cmyk/QzoneHeart/releases/latest/download/QzoneHeart.exe)　·　[版本记录](https://github.com/zichuanfheng-cmyk/QzoneHeart/releases)

扫码登录，在左侧预览好友动态，点「开始点赞」即可。无需单独安装 Python、浏览器插件或手动复制 Cookie。

适用于 64 位 Windows，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 运行时。程序使用内置浏览器打开 [QQ 空间网页版](https://qzone.qq.com/)。本项目独立编写，与腾讯无隶属关系。

## 开始使用

1. 双击「QzoneHeart.exe」，用手机 QQ 扫右侧网页上的二维码并确认登录。若已登录，直接进入自己的「好友动态」。
2. 看左侧待赞数量与前 3 条预览。默认上限是 10 条，可选 5、10、20 或 30 条。预览只展示前三条，实际会按页面顺序处理已加载的符合条件的动态，直到处理完或达到上限。
3. 点「开始点赞」。每次确认网页显示已赞后，至少等待 5 秒才处理下一条。可随时点「停止点赞」或关闭窗口，已发出的赞不会被撤销。

默认只处理本轮开始时已加载的动态。想多加载一些，可先在右侧下滑，再开始。打开「持续检查新动态」后，处理完当前动态会每隔约 5 分钟刷新，跳过已处理的动态，累计达到本次上限就停止。这个模式需要保持窗口打开和电脑联网。休眠期间无法检查。重新打开程序时始终先预览。

> 本版本已通过离线测试并验证了公开登录页。真实账号点赞尚未验证，建议先将上限设为 5 条。自动操作可能触发平台限制。

## 没有显示待赞动态

- 请进入自己的「好友动态」，不要切到相册、个人主页或访客页。可点左下角「刷新页面」重试。
- 已赞、自己发的、能识别的广告或评论、状态或作者不明确的动态会跳过。预览中的数量只计入可识别的动态。
- 网页提示验证或限制、账号变化、点赞后未能确认时，当前任务会停止。先核对右侧网页，避免重复操作。页面上的已赞标记是程序的计数依据，最终状态以 QQ 空间为准。请遵守平台规则。
- 若网页结构发生变化，助手可能无法识别。可反馈左侧的提示文字，请勿发送登录二维码、Cookie 或好友隐私。

## 隐私

助手无需粘贴 Cookie 或把密码交给脚本。右侧直接加载腾讯网页，登录信息和网页缓存由独立 WebView2 配置保存在本机 %LOCALAPPDATA%\QzoneHeart\Browser。助手不导出 Cookie、不单独保存好友动态，不连接第三方点赞服务。使用共用电脑时，结束后点「清除登录」并确认。

## 源码和测试

运行成品无需使用这些命令。自行编译时，在解压目录用 Windows PowerShell 或 PowerShell 7 执行以下脚本。需要 .NET Framework 4.8、WebView2 运行时，网页测试另需 Edge。构建脚本从 NuGet 下载固定版本的微软 WebView2 SDK，检查首次下载文件的 SHA-256 和 DLL 签名。

    .\src\build.ps1
    .\src\test-session.ps1
    .\src\test-feed.ps1
    .\src\test-window.ps1

构建产物为 build\QzoneHeart.exe。前两个测试使用模拟数据。窗口测试会在独立测试配置中打开公开登录页，交互只在内存中的模拟网页进行。正式版不包含模拟网页和测试代码。

网页标记参考了[网页版好友动态按钮记录](https://blog.tcpsoft.app/2020/07/qzone-faster-like/)和[动态卡片结构文档](https://github.com/Gu-Heping/onebot-qzone/blob/main/doc/feeds3-parser.md)。WebView2 SDK 的许可证和第三方声明嵌在成品的「关于」中。
