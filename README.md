# KeyGuard

**[下载 KeyGuard](https://github.com/mpz-zzz/KeyGuard/releases/download/v1.0.0/KeyGuard-v1.0.0-win-x64.zip)**　Windows 64 位（x64） · v1.0.0 · ZIP · 约 65.6 MB

## 开始使用

1. 右键点击下载的压缩包，选择「全部提取」。打开解压后的 `KeyGuard` 文件夹，双击 **`KeyGuard.exe`**。运行组件已经内置。
2. 先记住 **Ctrl + Alt + F**。第一次使用时保留默认的「仅锁键盘」，点击「锁定输入」。倒计时 **3 秒** 后就可以擦键盘了，鼠标仍能正常使用。
3. 擦完后按 **Ctrl + Alt + F** 恢复输入，或用鼠标点击「立即解锁」。倒计时期间按同一组快捷键可以取消锁定。

<a href="docs/images/keyguard-light.png"><img src="docs/images/keyguard-light.png" width="480" alt="KeyGuard 浅色主界面，已选中仅锁键盘，倒计时 3 秒"></a>

## 软件介绍

KeyGuard（键盾）可以在清洁键盘、擦拭鼠标或临时离开桌面时防止误触。锁定期间，正在播放的视频和音乐会继续播放。

### 看图标确认键盘是否锁定

选中「仅锁键盘」后，点击「锁定输入」。等倒计时结束，桌面右下角时钟旁的 KeyGuard 图标会**从蓝色变成红色**。按 **Ctrl + Alt + F** 解锁后，图标恢复蓝色。

| 锁定前 · 键盘可用 | 锁定后 · 键盘已锁定 |
| :---: | :---: |
| <img src="Assets/tray_unlocked.png" width="48" alt="蓝色的 KeyGuard 托盘图标"> | <img src="Assets/tray_locked.png" width="48" alt="红色的 KeyGuard 托盘图标"> |

找不到图标时，点一下时钟旁的向上箭头 `∧`，或检查「快捷键与系统」里的「锁定时隐藏托盘图标」是否已关闭。

### 选择锁定范围

| 想做什么 | 选择 | 锁定后 |
| --- | --- | --- |
| 擦键盘，偶尔用鼠标切换视频 | 仅锁键盘 | 鼠标照常使用 |
| 擦鼠标，继续用键盘操作 | 仅锁鼠标 | 默认可以移动指针，点击和滚轮无效 |
| 一起清洁键盘和鼠标 | 键盘 + 鼠标 | 同时拦截按键、鼠标点击和滚轮 |

如果希望指针也停在原处，在「锁定与反馈」中关闭「锁定时允许移动鼠标」。锁定对整台电脑的输入生效，外接键盘也会受到影响。

### 临时遮住屏幕

按 **Ctrl + Alt + B** 或点击「立即黑屏」，所有显示器都会被黑色画面覆盖。再按一次 **Ctrl + Alt + B** 恢复显示。想要纯黑画面，可以在「快捷键与系统」里关闭「黑屏时显示底部解锁提示」。

屏幕遮挡和输入锁定可以单独使用。屏幕遮挡期间，托盘图标也会保持红色。**只遮挡屏幕时，键盘和鼠标仍能操作电脑。** 离开电脑时如需保护账户，请按 **Win + L** 锁定 Windows。

### 修改快捷键

打开「快捷键与系统」，点击右侧的快捷键，再按下新的组合键。点击旁边的圆形箭头可以恢复默认值。两项功能请使用不同的组合键。

| 默认快捷键 | 用途 |
| --- | --- |
| Ctrl + Alt + F | 锁定输入、取消倒计时或解锁 |
| Ctrl + Alt + B | 遮挡或恢复屏幕 |

第一次同时锁定键盘和鼠标前，建议先用「仅锁键盘」试一次解锁。忘记快捷键时，如果保留了默认开启的「允许 Ctrl + Alt + Del 紧急解锁」，可以尝试按 **Ctrl + Alt + Del**，再按 **Esc** 返回桌面。

<a href="docs/images/keyguard-dark.png"><img src="docs/images/keyguard-dark.png" width="480" alt="KeyGuard 深色界面，显示快捷键、黑屏提示、紧急解锁和开机自启动设置"></a>

### 调整倒计时和自动锁定

- 在「锁定与反馈」中拖动「锁定前倒计时」，可以设置 0 到 25 秒。设为 0 秒会立即锁定。
- 「空闲自动锁定」默认关闭。设置为 1 到 60 分钟后，电脑连续空闲达到指定时间就会触发锁定。
- 不需要声音或屏幕底部提示时，可以分别关闭「播放轻柔提示音」和「显示悬浮状态提示条」。

### 重新打开窗口和退出

点击窗口右上角的关闭按钮后，KeyGuard 会留在系统托盘。右键点击时钟旁的 KeyGuard 图标，选择「打开主界面」，也可以再次双击 `KeyGuard.exe`。

**默认双击托盘图标会锁定或解锁输入。** 如果只想打开窗口，可以在「快捷键与系统」里关闭「双击托盘图标锁定 / 解锁」。

要完全退出，点击主窗口右下角的「退出程序」。如果开启了「开机自启动」，移动或删除软件前请先关闭这一项。

<details>
<summary>源码构建与下载校验</summary>

在 Windows 上安装支持 .NET 9 的 .NET SDK，在仓库根目录执行以下命令。

~~~powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o .\publish
~~~

生成的程序位于 `publish\KeyGuard.exe`。发行包中的 `notices` 目录存放 .NET 运行组件的许可和第三方声明。

在下载目录中运行以下命令，可以查看 v1.0.0 压缩包的 SHA-256。

~~~powershell
Get-FileHash .\KeyGuard-v1.0.0-win-x64.zip -Algorithm SHA256
~~~

`0FA0E78B6A78BAE2FB1C6BBDD98330E8048888B96A4646B3262B67144D76087D`

</details>
