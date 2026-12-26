我两眼一瞪发现移动窗口就可以解决这个 WSLg 高DPI下鼠标指针错位的问题

请以 High 完整性级别 运行。Windows UIPI 会阻止从 Medium 进程注入键盘/鼠标事件

匹配规则：窗口进程为 `msrdc`，父进程为 `wslhost`；不依赖安装路径和标题。

## 目录
- `WslgCursorFix.cs` — 主程序
- `WslgCursorFix.manifest` — UAC 提权 manifest
- `build.ps1` — .NET Framework 4.x构建
- `WslgCursorFix.exe` — 控制台版
  - `--once`：修复当前所有匹配的 WSLg 窗口
  - `--list`：列出匹配的窗口
- `WslgCursorFixMonitor.exe` — 无控制台版，默认 `--monitor`，后台监控新窗口和最大化恢复
- 日志：`%LOCALAPPDATA%\WslgCursorFix.log`

## 构建

需要 .NET Framework 4.x

```powershell
pwsh -File .\build.ps1
```

## 使用

修复当前窗口：

```powershell
WslgCursorFix.exe --once
```

列出窗口：

```powershell
WslgCursorFix.exe --list
```

持续运行：

```powershell
WslgCursorFixMonitor.exe
```


## 开机自启

**(1)任务计划程序图形界面：**
1. 任务计划程序 → 创建任务。
2. 常规：只在用户登录时运行；勾选“使用最高权限运行”。
3. 触发器：登录时；可自行决定延时。
4. 操作：启动 WslgCursorFixMonitor.exe，参数 `--monitor`。
5. 设置：取消“如果任务运行时间超过以下时间，则停止任务”。
**(2)PowerShell**

```powershell
$exe = '<YOURPATH>\WslgCursorFixMonitor.exe'
$user = "$env:USERDOMAIN\$env:USERNAME"
$action = New-ScheduledTaskAction -Execute $exe -Argument '--monitor'
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
Register-ScheduledTask -TaskName 'WSLg Cursor Fix' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force
```

## 测试环境

- Windows 11 (10.0.26200)
- WSL 3.1.0.0 , WSLg 1.0.79 , MSRDC 1.2.7391
- WSL:Arch Linux
