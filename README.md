我在某一天的使用中注意到移动窗口就可以解决这个 WSLg 高DPI下鼠标指针错位的问题，尽管这并不优雅，还可能存在杀软误报和反作弊误报的问题

请以 High 完整性级别 运行。Windows UIPI 会阻止从 Medium 进程注入键盘/鼠标事件

默认匹配msrdc和wslhost

## 目录
- `WslgCursorFix.cs` — 主程序
- `WslgCursorFix.manifest` — 提权
- `build.ps1` — 构建
- `WslgCursorFix.exe` — console版
  - `--once`：仅一次修复
  - `--list`：列出匹配的窗口
- `WslgCursorFixMonitor.exe` — 后台运行，默认以 `--monitor`参数运行，间隔一定时长轮询窗口 然后执行操作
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

你可能会注意到窗口或鼠标指针闪了一下 然后它就完成修复了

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
