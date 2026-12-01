# 贴吧回复工作台（氖猫优化版）

Windows 桌面工具，可按吧整理公开回复，查阅楼层回复和楼中楼，并导出 Excel。

> 本分支（`neoncat`）为 **氖猫优化版**；原版 `v1.0.0` 完整保留在 `main` 分支与 [v1.0.0 Release](https://github.com/ctxha/tieba-reply-desk/releases/tag/v1.0.0) 中。

## 氖猫优化版改进

- **同吧等级复用 + 跨吧限流并发核验**：同一账号在同一贴吧核验出有效等级后直接复用（并在「等级说明」明确区分直接核验与同吧复用），不同贴吧间支持最多 3 路平滑并发，优先探测楼层回复，显著提速并大幅减少请求量。
- **翻页节流与网络容错**：翻页间隔优化为动态 600ms，补全标准请求头，并对偶发超时、429 与 5xx 自动退避重试。
- **消除高频全量写盘**：汇总 CSV 改为后台定期落盘 + 结束保底落盘，大数据量采集更流畅。
- **Bug 修复**：修复 CSV 公式防护字符（`@ + - =`）回读未还原导致的离线补查失败问题，修复「从明细补查等级」受复选框静默影响、日期区域格式、TLS 1.3 兼容、空吧名筛选、字体句柄缓存与关闭窗口自动收尾等细节。

## 下载与使用

从 [Releases 页面](https://github.com/ctxha/tieba-reply-desk/releases) 下载 `TiebaReplyDesk-NeonCat-Windows.zip`（氖猫优化版）或 `TiebaReplyDesk-Windows.zip`（原版 `v1.0.0`），解压后双击其中的程序。建议使用安装了 .NET Framework 4.8 或更高版本的 Windows。

1. 输入贴吧网页版个人主页链接或百度用户名，点击「开始采集」，选择 CSV 保存位置。
2. 在「按吧汇总」中双击吧名即可查看发言。启用「核验作者吧等级」后，程序会从公开原帖核对回复作者及等级。等级反映核验时公开展示的值。
3. 点击「导出 Excel」生成含汇总、明细和原帖链接的工作簿。也可以通过「打开 CSV」在本机浏览已有结果。

程序按页保存。访问限制、中途停止或已删除的回复都会影响可取得的记录范围。采集会向百度贴吧请求相应的账号与帖子；CSV 和 Excel 保存在用户选择的本地路径。

## 从源码构建

在 Windows PowerShell 中运行仓库根目录的 `./build.ps1`。构建使用 .NET Framework 自带的 C# 编译器，生成 `dist/TiebaReplyDesk.exe`。工作簿模板位于 `assets/desk-template.xlsx`，包含工作表样式、表头及占位符。

公开回复接口的数据格式参考了 [aiotieba](https://github.com/lumina37/aiotieba)。项目采用 [MIT 许可证](LICENSE)。
