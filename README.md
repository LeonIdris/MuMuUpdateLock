# MuMu 更新锁

让 MuMu 暂时停在当前版本。免安装，关掉窗口后依然有效。

**[下载 Windows 版 · MuMuUpdateLock.exe](https://github.com/LeonIdris/MuMuUpdateLock/releases/download/v1.0.0-beta.1/MuMuUpdateLock.exe)**　v1.0.0-beta.1

双击打开，核对自动识别的 MuMu 路径，点一下开关并确认。看到 **「更新锁已开启」** 就可以退出了。想恢复更新，再点一次开关并确认。

![MuMu 更新锁开启时的界面](docs/window.png)

- **没找到 MuMu？** 点「选择目录」，选中 MuMu 安装目录或其中的 `nx_main` 文件夹。
- **准备升级或卸载？** 请先关闭更新锁。删除本工具不会解锁，重新下载即可操作。
- **提示权限不足？** 按提示以管理员身份重新打开，再确认操作。

这是一个非官方 Windows 工具，只阻止 MuMu 内置更新器从原路径启动。手动安装、修复或其他更新渠道仍可能改变版本。锁定期间也可能错过安全修复。

## 我的版本能用吗？

需要 Windows 和 .NET Framework 4.5 或更高版本。适用于安装目录中包含以下两个文件的 MuMu 版本。

- `nx_main\MuMuNxMain.exe`
- `nx_main\MuMuNxUpdater.exe`

目前在 MuMu 5.30.1.3586 上验证了安装识别和已有锁的读取。开关和中断恢复使用模拟目录测试，其他版本尚未逐一实测。界面里的 Android 版本根据实例目录名推断。

## 它改了什么？

开启时，工具把更新器改名为 `MuMuNxUpdater.exe.original`，再在原位置创建同名文件夹，里面保存原文件的 SHA-256 校验值。关闭时，工具核对备份，校验通过后才恢复原文件。

如果操作中断，且程序能确认文件状态，窗口会出现「恢复原件」。确认后将恢复到允许更新的状态。遇到文件冲突或校验失败，请保留现场，别手动删除备份或锁目录。

## 从源码构建

在项目根目录打开 PowerShell，运行 `.\build.ps1 -Test`。程序会生成在 `build\MuMuUpdateLock.exe`。测试只使用构建目录里的模拟文件，不会切换本机 MuMu 的更新锁。

## 许可证

项目原创代码采用 [MIT 许可证](LICENSE)。本项目与 MuMu 官方无关联。MuMu 名称、商标及图标中的原始标志归各自权利人所有，不在本项目的 MIT 授权范围内。
