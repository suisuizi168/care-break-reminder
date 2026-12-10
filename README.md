# 提示喝水小助手(精简)

一款用于 Windows 的局域网喝水提醒工具。主机创建组并发出邀请，组内任何人都可以点「发送通知」或按快捷键提醒大家。客机首页显示在线人数和送达回执，提醒中不包含发送者姓名或自定义消息。

## 下载 v3.0.1

| 你要做什么 | 下载哪个文件 |
| --- | --- |
| 创建组、邀请成员、查看在线设备和本次运行的收发记录 | [下载主机端 CareBreak-Host.exe](https://github.com/suisuizi168/care-break-reminder/releases/download/v3.0.1/CareBreak-Host.exe) |
| 加入组、发送和接收提醒 | [下载客机端 CareBreak-Guest.exe](https://github.com/suisuizi168/care-break-reminder/releases/download/v3.0.1/CareBreak-Guest.exe) |

两个 EXE 均可独立运行，需要 .NET Framework 4.7.2 或更高版本。升级前请先从托盘退出旧程序。仓库的 [dist 目录](dist/) 提供相同文件的中文命名版本。

v3.0.1 改进了浏览器提醒：程序按网址使用 Windows 的 HTTP 或 HTTPS 默认应用；无法直接启动浏览器时，会尝试交给系统打开网址。可在「本机设置 → 本机测试」中验证。[版本说明](https://github.com/suisuizi168/care-break-reminder/releases/tag/v3.0.1)

## 第一次使用

1. 主机点「创建组」，再点「邀请加入」并复制邀请。
2. 客机点「加入组」，粘贴邀请。邀请在当前组存续期间可转发、重复使用。
3. 任意一端点「发送通知」。例如「已送达 2/2」表示发送时的两台目标设备均已回执。对方开启勿扰或静默时仍会回执。
4. 点「本机设置 → 本机测试」可单独预览这台电脑的通知效果。点窗口右上角的 ×，可以按关闭偏好收进托盘或退出。

主机按 Windows 计算机名显示成员。客机只接收在线总数、提醒信号和送达结果。主机关组或完全退出后，原邀请随组失效。建组能力随主机 EXE 提供，两端均公开下载。

## 网络与构建

主机在建组后监听 TCP 43672。双方需要网络可达，客机通过邀请中的证书指纹校验 TLS 连接。邀请含有入组凭证，请按需转发。

在 Windows 上运行 `Publish.cmd`，可将两个正式版单文件 EXE 生成到 `dist\`。本机需有 .NET Framework C# 编译器和 Windows WinMetadata 元数据。

[使用说明](使用说明.txt) · [MIT 许可证](LICENSE)
