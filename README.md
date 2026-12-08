# 贴吧回复工作台 Android 版（氖猫优化版）

Android 原生客户端（Kotlin + Jetpack Compose + Material 3），可在手机上按吧浏览贴吧公开回复、核验作者吧等级，并导出与桌面端完全一致的 CSV 与 Excel 工作簿（`.xlsx`）。

> 本分支（`android`）包含 Android 客户端源码与自动构建脚本；Windows 原版与 Windows 氖猫优化版分别完整保留在 `main` 和 `neoncat` 分支中。

## 手机版特性

- **原生 Material 3 现代界面**：延续氖猫优化版视觉语言（靛蓝→青色渐变氖猫图标、圆角数据卡片、分段切换器、`Lv.x` 胶囊徽章、详情底部抽屉支持自由选字与一键复制）。
- **贴吧客户端 Protobuf 协议 + 贴吧 ID 查询**：内置纯 Kotlin 轻量 Protobuf 编解码，直接调用 `GetUserByTiebaUid`（`cmd=309702`）、`Profile`（`cmd=303012`）、`UserPost`（`cmd=303002`，单页 50 条）与 `PbFloor`（`cmd=302002`），支持直接通过**数字贴吧 ID**、个人主页链接、`tb.` portrait 或百度用户名查询，**免登录、免 Cookie**。
- **同吧复用 + 3 路限流并发核验**：同吧核验到等级后自动复用并标注来源，优先探测楼层回复，显著减少请求数并降低触发风控概率。
- **完整导入导出与系统分享**：仅需网络权限（通过系统 SAF 文件选择器读写），支持导出带样式/公式/超链接的 `.xlsx` 工作簿、导入桌面端或手机端导出的 CSV 离线浏览与补查等级，并可一键分享给微信/QQ/WPS。

## 安装与使用

1. 从 [Releases 页面](https://github.com/ctxha/tieba-reply-desk/releases) 下载 `TiebaReplyDesk-NeonCat-Android.apk`（支持 Android 8.0 及以上）。
2. 在手机上安装并打开，输入贴吧网页版个人主页链接、数字贴吧 ID（如 `3852603603` 或 `贴吧ID：3852603603`）、`tb.` 开头的 `portrait` 或百度用户名，点击「开始采集」。
3. 「按吧汇总」支持自由切换**按吧等级**（默认，等级由高到低）或**按发言数**排序，导出 Excel 工作簿同步按当前选择顺序排列；点击任意贴吧即可进入该吧发言明细，切回「按吧汇总」或按系统返回键将自动回到「全部贴吧」原浏览位置。点击右上角图标可打开 CSV、离线补查等级、导出或分享 Excel/CSV。

## 从源码构建

项目位于仓库的 `android/` 目录，要求 JDK 17、Gradle 8.7 与 Android SDK（API 35）：

```bash
cd android
gradle testDebugUnitTest assembleRelease
```

生成的 APK 位于 `android/app/build/outputs/apk/release/app-release.apk`。

公开回复接口的数据格式参考了 [aiotieba](https://github.com/lumina37/aiotieba)。项目采用 [MIT 许可证](LICENSE)。

## 合规与免责声明

本项目为免费开源技术学习与个人公开数据整理工具，仅读取平台公开展示的信息，不提供绕过隐私设置、破解验证或突破访问限制的功能。

请严格遵守百度贴吧服务条款及相关法律法规，在合理范围与合理频率内使用。**严禁将本项目用于人肉搜索、“开盒”、网络暴力、骚扰他人、批量数据倒卖或任何违法及商业用途。** 使用者应对自身使用行为及导出数据的保管、传播承担全部法律责任；如平台或权利方提出异议，请立即停止使用并联系移除。
